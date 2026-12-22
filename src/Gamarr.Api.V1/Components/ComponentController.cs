using System;
using System.Collections.Generic;
using System.Linq;
using Gamarr.Api.V1.Games;
using Microsoft.AspNetCore.Mvc;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Components;
using Sonarr.Http;
using Sonarr.Http.REST;

namespace Gamarr.Api.V1.Components
{
    public class ComponentResource : RestResource
    {
        public int GameId { get; set; }
        public int PlatformReleaseId { get; set; }
        public GameComponentType Type { get; set; }
        public string Key { get; set; }
        public string Title { get; set; }
        public bool Monitored { get; set; }
        public Dictionary<string, string> ExternalIds { get; set; }
        public DateTime Added { get; set; }
        public int FileCount { get; set; }
        public long SizeOnDisk { get; set; }
        public List<GameFileResource> Files { get; set; }
    }

    public class ComponentMonitorResource
    {
        public List<int> Ids { get; set; }
        public bool Monitored { get; set; }
    }

    // The base game, updates and DLC of a game's platform releases, with the files held of each.
    [V1ApiController("component")]
    public class ComponentController : Controller
    {
        private readonly IGameComponentService _componentService;
        private readonly IGameFileService _gameFileService;

        public ComponentController(IGameComponentService componentService, IGameFileService gameFileService)
        {
            _componentService = componentService;
            _gameFileService = gameFileService;
        }

        [HttpGet]
        [Produces("application/json")]
        public ActionResult<List<ComponentResource>> Get(int? gameId, int? platformReleaseId)
        {
            if (gameId.HasValue == platformReleaseId.HasValue)
            {
                return BadRequest("Give a gameId or a platformReleaseId");
            }

            var components = gameId.HasValue ? _componentService.GetByGameId(gameId.Value) : _componentService.GetByPlatformReleaseId(platformReleaseId.Value);
            var files = gameId.HasValue ? _gameFileService.GetByGameId(gameId.Value) : _gameFileService.GetByPlatformReleaseId(platformReleaseId.Value);

            return components
                .OrderBy(c => c.PlatformReleaseId)
                .ThenBy(c => c.Type)
                .ThenBy(c => c.Type == GameComponentType.Update ? null : c.Title, StringComparer.OrdinalIgnoreCase)
                .ThenByDescending(c => c.Type == GameComponentType.Update ? c.Key : null, Comparer<string>.Create(UpdateVersion.Compare))
                .Select(c =>
                {
                    var held = files.Where(c.Holds).ToList();

                    return new ComponentResource
                    {
                        Id = c.Id,
                        GameId = c.GameId,
                        PlatformReleaseId = c.PlatformReleaseId,
                        Type = c.Type,
                        Key = c.Key,
                        Title = c.Title,
                        Monitored = c.Monitored,
                        ExternalIds = c.ExternalIds,
                        Added = c.Added,
                        FileCount = held.Count,
                        SizeOnDisk = held.Sum(f => f.Size),
                        Files = held.Select(f => f.ToResource()).ToList()
                    };
                })
                .ToList();
        }

        // Monitoring the base game is monitoring its platform release; this is for DLC and updates.
        [HttpPut("monitor")]
        [Consumes("application/json")]
        public IActionResult SetMonitored([FromBody] ComponentMonitorResource resource)
        {
            var ids = resource.Ids ?? new List<int>();

            if (_componentService.Get(ids).Any(c => c.IsBase))
            {
                return BadRequest("Monitor the platform release to monitor its base game");
            }

            _componentService.SetMonitored(ids, resource.Monitored);

            return Accepted();
        }
    }
}
