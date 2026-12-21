using System.Collections.Generic;
using Microsoft.AspNetCore.Mvc;
using NzbDrone.Core.Notifications.RomM;
using Sonarr.Http;

namespace Gamarr.Api.V1.RomM
{
    [V1ApiController("romm")]
    public class RomMController : Controller
    {
        private readonly IRomMLinkService _linkService;

        public RomMController(IRomMLinkService linkService)
        {
            _linkService = linkService;
        }

        // Where a platform release's games are in each RomM server; empty when none is set up or RomM hasn't scanned them yet.
        [HttpGet("links")]
        [Produces("application/json")]
        public List<RomMLink> GetLinks([FromQuery] int platformReleaseId)
        {
            return _linkService.GetLinks(platformReleaseId);
        }
    }
}
