using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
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
        public List<string> FileExtensions { get; set; }
        public string MultiDisc { get; set; }
        public int GameCount { get; set; }
    }

    [V1ApiController("platform")]
    public class PlatformController : Controller
    {
        private readonly IPlatformRegistry _platformRegistry;
        private readonly IPlatformReleaseService _platformReleaseService;

        public PlatformController(IPlatformRegistry platformRegistry, IPlatformReleaseService platformReleaseService)
        {
            _platformRegistry = platformRegistry;
            _platformReleaseService = platformReleaseService;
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

        private static PlatformResource Map(PlatformDefinition platform, int gameCount)
        {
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
                FileExtensions = platform.FileExtensions,
                MultiDisc = platform.MultiDisc.ToString(),
                GameCount = gameCount
            };
        }
    }
}
