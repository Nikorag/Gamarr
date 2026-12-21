using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Games;
using NzbDrone.Core.Platforms;
using Sonarr.Http;

namespace Gamarr.Api.V1.Platforms
{
    public class PlatformResource
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string ShortName { get; set; }
        public string Manufacturer { get; set; }
        public string Category { get; set; }
        public int? ReleaseYear { get; set; }
        public List<string> AlternativeNames { get; set; }
        public string EmuDeckFolder { get; set; }
        public string RomMSlug { get; set; }

        // The built-in folder names, shown beside the user's overrides.
        public string DefaultEmuDeckFolder { get; set; }
        public string DefaultRomMSlug { get; set; }
        public List<string> FileExtensions { get; set; }
        public string MultiDisc { get; set; }
        public int GameCount { get; set; }
    }

    public class PlatformFoldersResource
    {
        public string EmuDeckFolder { get; set; }
        public string RomMSlug { get; set; }
    }

    [V1ApiController("platform")]
    public class PlatformController : Controller
    {
        private readonly IPlatformRegistry _platformRegistry;
        private readonly IPlatformReleaseService _platformReleaseService;
        private readonly IPlatformMappingService _platformMappingService;

        public PlatformController(IPlatformRegistry platformRegistry, IPlatformReleaseService platformReleaseService, IPlatformMappingService platformMappingService)
        {
            _platformRegistry = platformRegistry;
            _platformReleaseService = platformReleaseService;
            _platformMappingService = platformMappingService;
        }

        [HttpGet]
        [Produces("application/json")]
        public List<PlatformResource> GetPlatforms()
        {
            var counts = _platformReleaseService.GetAll().GroupBy(r => r.PlatformId).ToDictionary(g => g.Key, g => g.Select(r => r.GameId).Distinct().Count());

            return _platformRegistry.All().Select(p => Map(p, counts.GetValueOrDefault(p.Id))).ToList();
        }

        [HttpGet("{id}")]
        [Produces("application/json")]
        public ActionResult<PlatformResource> GetPlatform(string id)
        {
            var platform = _platformRegistry.Find(id);

            if (platform == null)
            {
                return NotFound();
            }

            return Map(platform, _platformReleaseService.GetAll().Where(r => r.PlatformId == platform.Id).Select(r => r.GameId).Distinct().Count());
        }

        // Folder names for the EmuDeck and RomM layouts. Games already in the library stay where they are.
        [HttpPut("{id}/folders")]
        [Consumes("application/json")]
        [Produces("application/json")]
        public ActionResult<PlatformResource> SetFolders(string id, [FromBody] PlatformFoldersResource resource)
        {
            var platform = _platformRegistry.Find(id);

            if (platform == null)
            {
                return NotFound();
            }

            var errors = new Dictionary<string, List<string>>
            {
                ["emuDeckFolder"] = Validate(platform, resource.EmuDeckFolder, p => p.EmuDeckFolder),
                ["romMSlug"] = Validate(platform, resource.RomMSlug, p => p.RomMSlug)
            }.Where(e => e.Value.Any()).ToDictionary(e => e.Key, e => e.Value);

            if (errors.Any())
            {
                return BadRequest(errors.SelectMany(e => e.Value.Select(m => new { propertyName = e.Key, errorMessage = m, severity = "error" })).ToList());
            }

            var updated = _platformMappingService.SetFolders(platform.Id, resource.EmuDeckFolder, resource.RomMSlug);

            return Map(updated, _platformReleaseService.GetAll().Where(r => r.PlatformId == updated.Id).Select(r => r.GameId).Distinct().Count());
        }

        private List<string> Validate(PlatformDefinition platform, string name, Func<PlatformDefinition, string> folder)
        {
            var problems = _platformMappingService.ValidateFolderName(name);

            if (name.IsNotNullOrWhiteSpace())
            {
                var other = _platformRegistry.All().FirstOrDefault(p => p.Id != platform.Id && string.Equals(folder(p), name.Trim(), StringComparison.OrdinalIgnoreCase));

                if (other != null)
                {
                    problems.Add($"{other.Name} already uses the folder '{name.Trim()}'");
                }
            }

            return problems;
        }

        private PlatformResource Map(PlatformDefinition platform, int gameCount)
        {
            var builtIn = _platformRegistry.FindBuiltIn(platform.Id) ?? platform;

            return new PlatformResource
            {
                Id = platform.Id,
                Name = platform.Name,
                ShortName = platform.ShortName,
                Manufacturer = platform.Manufacturer,
                Category = platform.Category.ToString(),
                ReleaseYear = platform.ReleaseYear,
                AlternativeNames = platform.AlternativeNames,
                EmuDeckFolder = platform.EmuDeckFolder,
                RomMSlug = platform.RomMSlug,
                DefaultEmuDeckFolder = builtIn.EmuDeckFolder,
                DefaultRomMSlug = builtIn.RomMSlug,
                FileExtensions = platform.FileExtensions,
                MultiDisc = platform.MultiDisc.ToString(),
                GameCount = gameCount
            };
        }
    }
}
