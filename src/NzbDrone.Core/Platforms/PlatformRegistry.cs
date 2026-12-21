using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using NLog;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Games;
using NzbDrone.Core.Messaging.Events;

namespace NzbDrone.Core.Platforms
{
    public interface IPlatformRegistry
    {
        IReadOnlyList<PlatformDefinition> All();

        // The platform as shipped, without the user's folder overrides.
        PlatformDefinition FindBuiltIn(string platformId);
        PlatformDefinition Get(string platformId);
        PlatformDefinition Find(string platformId);

        // Matches id, name, short name or alternative name ("N64", "Nintendo 64", "Sega Genesis").
        PlatformDefinition FindByName(string name);
        PlatformDefinition FindByProviderId(string source, string providerPlatformId);
        List<PlatformDefinition> FindByExtension(string extension);

        // Platforms whose games an indexer files under any of these Newznab categories.
        List<string> FindByNewznabCategories(IEnumerable<int> categories);
        bool IsSupportedFile(string platformId, string path);
    }

    public class PlatformRegistry : IPlatformRegistry, IHandle<PlatformMappingsChangedEvent>
    {
        public const string ResourceName = "NzbDrone.Core.Platforms.platforms.json";

        private static readonly Lazy<List<PlatformDefinition>> BuiltIn = new(LoadBuiltIn);

        private readonly IPlatformMappingRepository _mappingRepository;
        private readonly Logger _logger;
        private readonly object _lock = new();
        private Index _index;

        public PlatformRegistry(IPlatformMappingRepository mappingRepository, Logger logger)
        {
            _mappingRepository = mappingRepository;
            _logger = logger;
        }

        public IReadOnlyList<PlatformDefinition> All()
        {
            return GetIndex().Platforms;
        }

        public PlatformDefinition FindBuiltIn(string platformId)
        {
            return BuiltIn.Value.FirstOrDefault(p => p.Id.Equals(platformId, StringComparison.OrdinalIgnoreCase));
        }

        public PlatformDefinition Get(string platformId)
        {
            return Find(platformId) ?? throw new KeyNotFoundException($"Unknown platform '{platformId}'");
        }

        public PlatformDefinition Find(string platformId)
        {
            if (platformId.IsNullOrWhiteSpace())
            {
                return null;
            }

            return GetIndex().ById.GetValueOrDefault(platformId.ToLowerInvariant());
        }

        public PlatformDefinition FindByName(string name)
        {
            if (name.IsNullOrWhiteSpace())
            {
                return null;
            }

            return GetIndex().ByName.GetValueOrDefault(GameTitleNormalizer.Clean(name));
        }

        public PlatformDefinition FindByProviderId(string source, string providerPlatformId)
        {
            if (source.IsNullOrWhiteSpace() || providerPlatformId.IsNullOrWhiteSpace())
            {
                return null;
            }

            return GetIndex().ByProviderId.GetValueOrDefault(ProviderKey(source, providerPlatformId));
        }

        public List<string> FindByNewznabCategories(IEnumerable<int> categories)
        {
            if (categories == null)
            {
                return new List<string>();
            }

            var set = categories.ToHashSet();

            return All().Where(p => p.NewznabCategories.Any(set.Contains)).Select(p => p.Id).ToList();
        }

        public List<PlatformDefinition> FindByExtension(string extension)
        {
            if (extension.IsNullOrWhiteSpace())
            {
                return new List<PlatformDefinition>();
            }

            var key = NormalizeExtension(extension);

            return GetIndex().Platforms.Where(p => p.FileExtensions.Contains(key)).ToList();
        }

        public bool IsSupportedFile(string platformId, string path)
        {
            var platform = Find(platformId);

            return platform != null && platform.FileExtensions.Contains(NormalizeExtension(Path.GetExtension(path)));
        }

        public void Handle(PlatformMappingsChangedEvent message)
        {
            lock (_lock)
            {
                _index = null;
            }
        }

        private Index GetIndex()
        {
            lock (_lock)
            {
                return _index ??= BuildIndex();
            }
        }

        private Index BuildIndex()
        {
            var mappings = _mappingRepository.All().ToDictionary(m => m.PlatformId, StringComparer.OrdinalIgnoreCase);
            var platforms = BuiltIn.Value.Select(p => ApplyMapping(Clone(p), mappings.GetValueOrDefault(p.Id))).ToList();

            return new Index(platforms, _logger);
        }

        private static PlatformDefinition ApplyMapping(PlatformDefinition platform, PlatformMapping mapping)
        {
            if (mapping == null)
            {
                return platform;
            }

            if (mapping.EmuDeckFolder.IsNotNullOrWhiteSpace())
            {
                platform.EmuDeckFolder = mapping.EmuDeckFolder;
            }

            if (mapping.RomMSlug.IsNotNullOrWhiteSpace())
            {
                platform.RomMSlug = mapping.RomMSlug;
            }

            return platform;
        }

        private static PlatformDefinition Clone(PlatformDefinition platform)
        {
            return JsonSerializer.Deserialize<PlatformDefinition>(JsonSerializer.Serialize(platform, JsonOptions), JsonOptions);
        }

        internal static string NormalizeExtension(string extension)
        {
            var trimmed = extension.Trim().ToLowerInvariant();

            return trimmed.StartsWith('.') ? trimmed : "." + trimmed;
        }

        private static string ProviderKey(string source, string id)
        {
            return $"{source.ToLowerInvariant()}:{id.Trim()}";
        }

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
        };

        internal static List<PlatformDefinition> LoadBuiltIn()
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName)
                ?? throw new InvalidOperationException($"Embedded resource {ResourceName} is missing");

            var platforms = JsonSerializer.Deserialize<List<PlatformDefinition>>(stream, JsonOptions);

            foreach (var platform in platforms)
            {
                platform.Id = platform.Id.ToLowerInvariant();
                platform.FileExtensions = platform.FileExtensions.Select(NormalizeExtension).ToList();
                platform.ArchiveExtensions = platform.ArchiveExtensions.Select(NormalizeExtension).ToList();
            }

            return platforms;
        }

        private sealed class Index
        {
            public Index(List<PlatformDefinition> platforms, Logger logger)
            {
                Platforms = platforms.OrderBy(p => p.Manufacturer).ThenBy(p => p.ReleaseYear).ThenBy(p => p.Name).ToList();
                ById = platforms.ToDictionary(p => p.Id);
                ByName = new Dictionary<string, PlatformDefinition>();
                ByProviderId = new Dictionary<string, PlatformDefinition>();

                foreach (var platform in platforms)
                {
                    var names = new[] { platform.Id, platform.Name, platform.ShortName }.Concat(platform.AlternativeNames);

                    foreach (var name in names.Where(n => n.IsNotNullOrWhiteSpace()).Select(GameTitleNormalizer.Clean).Distinct())
                    {
                        if (!ByName.TryAdd(name, platform) && ByName[name] != platform)
                        {
                            logger.Warn("Platform name '{0}' is used by both {1} and {2}", name, ByName[name].Id, platform.Id);
                        }
                    }

                    foreach (var (source, ids) in platform.ProviderIds)
                    {
                        foreach (var id in ids)
                        {
                            // Several Gamarr platforms may share one provider platform (e.g. Arcade and MAME);
                            // the first defined wins as the canonical mapping.
                            ByProviderId.TryAdd(ProviderKey(source, id), platform);
                        }
                    }
                }
            }

            public List<PlatformDefinition> Platforms { get; }
            public Dictionary<string, PlatformDefinition> ById { get; }
            public Dictionary<string, PlatformDefinition> ByName { get; }
            public Dictionary<string, PlatformDefinition> ByProviderId { get; }
        }
    }

    public class PlatformMappingsChangedEvent : NzbDrone.Common.Messaging.IEvent
    {
    }
}
