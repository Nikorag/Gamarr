using System.Collections.Generic;
using System.IO;
using System.Linq;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Messaging.Events;

namespace NzbDrone.Core.Platforms
{
    public interface IPlatformMappingService
    {
        PlatformMapping Find(string platformId);

        // Sets the platform's folder names; a blank name returns that folder to the built-in one.
        PlatformDefinition SetFolders(string platformId, string emuDeckFolder, string romMSlug);

        // Problems with a folder name; empty when it can be used.
        List<string> ValidateFolderName(string name);
    }

    public class PlatformMappingService : IPlatformMappingService
    {
        private static readonly char[] InvalidChars = Path.GetInvalidFileNameChars().Concat(new[] { '<', '>', ':', '"', '/', '\\', '|', '?', '*' }).Distinct().ToArray();

        private readonly IPlatformMappingRepository _repository;
        private readonly IPlatformRegistry _platformRegistry;
        private readonly IEventAggregator _eventAggregator;

        public PlatformMappingService(IPlatformMappingRepository repository, IPlatformRegistry platformRegistry, IEventAggregator eventAggregator)
        {
            _repository = repository;
            _platformRegistry = platformRegistry;
            _eventAggregator = eventAggregator;
        }

        public PlatformMapping Find(string platformId)
        {
            return _repository.FindByPlatformId(platformId);
        }

        public PlatformDefinition SetFolders(string platformId, string emuDeckFolder, string romMSlug)
        {
            var builtIn = _platformRegistry.FindBuiltIn(platformId) ?? throw new KeyNotFoundException($"Unknown platform '{platformId}'");

            // A name equal to the built-in one is not an override.
            emuDeckFolder = Normalize(emuDeckFolder, builtIn.EmuDeckFolder);
            romMSlug = Normalize(romMSlug, builtIn.RomMSlug);

            var mapping = _repository.FindByPlatformId(builtIn.Id);

            if (emuDeckFolder == null && romMSlug == null)
            {
                if (mapping != null)
                {
                    _repository.Delete(mapping);
                }
            }
            else
            {
                mapping ??= new PlatformMapping { PlatformId = builtIn.Id };
                mapping.EmuDeckFolder = emuDeckFolder;
                mapping.RomMSlug = romMSlug;
                _repository.Upsert(mapping);
            }

            _eventAggregator.PublishEvent(new PlatformMappingsChangedEvent());

            return _platformRegistry.Get(builtIn.Id);
        }

        public List<string> ValidateFolderName(string name)
        {
            var problems = new List<string>();

            if (name.IsNullOrWhiteSpace())
            {
                return problems;
            }

            var trimmed = name.Trim();

            if (trimmed.IndexOfAny(InvalidChars) >= 0)
            {
                problems.Add($"'{trimmed}' is a folder name, not a path: it can't contain / \\ : * ? \" < > |");
            }

            if (trimmed == "." || trimmed == ".." || trimmed.StartsWith('.'))
            {
                problems.Add($"'{trimmed}' can't start with a dot");
            }

            return problems;
        }

        private static string Normalize(string name, string builtIn)
        {
            if (name.IsNullOrWhiteSpace())
            {
                return null;
            }

            var trimmed = name.Trim();

            return trimmed == builtIn ? null : trimmed;
        }
    }
}
