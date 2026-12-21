using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Games.Verification;
using NzbDrone.Core.Messaging.Commands;
using NzbDrone.Core.Platforms;
using Sonarr.Http;
using Sonarr.Http.REST;

namespace Gamarr.Api.V1.Dats
{
    public class DatResource : RestResource
    {
        public string Name { get; set; }
        public string Description { get; set; }
        public string Version { get; set; }
        public string Author { get; set; }
        public string Homepage { get; set; }
        public DatSource Source { get; set; }
        public string PlatformId { get; set; }
        public string PlatformName { get; set; }
        public string FileName { get; set; }
        public bool FromFolder { get; set; }
        public int GameCount { get; set; }
        public int RomCount { get; set; }
        public DateTime Added { get; set; }
    }

    public class DatConfigResource
    {
        public string DatFolder { get; set; }
    }

    // DAT files people add to check their ROMs against known good dumps. Gamarr ships and downloads no DATs.
    [V1ApiController("dat")]
    public class DatController : Controller
    {
        // A zip of every No-Intro DAT is well under this.
        private const long MaxUploadBytes = 512L * 1024 * 1024;

        private readonly IDatService _datService;
        private readonly IPlatformRegistry _platformRegistry;
        private readonly IConfigService _configService;
        private readonly IManageCommandQueue _commandQueueManager;

        public DatController(IDatService datService, IPlatformRegistry platformRegistry, IConfigService configService, IManageCommandQueue commandQueueManager)
        {
            _datService = datService;
            _platformRegistry = platformRegistry;
            _configService = configService;
            _commandQueueManager = commandQueueManager;
        }

        [HttpGet]
        [Produces("application/json")]
        public List<DatResource> GetAll()
        {
            return _datService.All().Select(ToResource).ToList();
        }

        [HttpPost]
        [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
        [RequestSizeLimit(MaxUploadBytes)]
        public ActionResult<List<DatResource>> Upload()
        {
            var files = Request.Form.Files;

            if (files.Count == 0)
            {
                throw new BadRequestException("Choose a .dat, .xml or .zip file");
            }

            var added = new List<DatFile>();

            foreach (var file in files)
            {
                using var stream = file.OpenReadStream();

                try
                {
                    added.AddRange(_datService.Add(stream, file.FileName));
                }
                catch (DatFormatException ex)
                {
                    throw new BadRequestException($"{file.FileName}: {ex.Message}");
                }
            }

            return Ok(added.Select(ToResource).ToList());
        }

        // Only the platform can change; it decides which files the DAT checks.
        [HttpPut("{id:int}")]
        [Consumes("application/json")]
        public ActionResult<DatResource> Update([FromRoute] int id, [FromBody] DatResource resource)
        {
            try
            {
                return Ok(ToResource(_datService.SetPlatform(id, resource.PlatformId)));
            }
            catch (ArgumentException ex)
            {
                throw new BadRequestException(ex.Message);
            }
        }

        [HttpDelete("{id:int}")]
        public object Delete([FromRoute] int id)
        {
            _datService.Delete(id);

            return new { };
        }

        [HttpGet("config")]
        public DatConfigResource GetConfig()
        {
            return new DatConfigResource { DatFolder = _configService.DatFolder };
        }

        [HttpPut("config")]
        [Consumes("application/json")]
        public DatConfigResource SaveConfig([FromBody] DatConfigResource resource)
        {
            var folder = resource.DatFolder?.Trim() ?? string.Empty;

            if (folder.IsNotNullOrWhiteSpace() && !folder.IsPathValid(NzbDrone.Common.Disk.PathValidationType.CurrentOs))
            {
                throw new BadRequestException("Enter a full folder path");
            }

            _configService.DatFolder = folder;

            if (folder.IsNotNullOrWhiteSpace())
            {
                _commandQueueManager.Push(new RefreshDatFolderCommand());
            }

            return GetConfig();
        }

        private DatResource ToResource(DatFile dat)
        {
            return new DatResource
            {
                Id = dat.Id,
                Name = dat.Name,
                Description = dat.Description,
                Version = dat.Version,
                Author = dat.Author,
                Homepage = dat.Homepage,
                Source = dat.Source,
                PlatformId = dat.PlatformId,
                PlatformName = dat.PlatformId == null ? null : _platformRegistry.Find(dat.PlatformId)?.Name ?? dat.PlatformId,
                FileName = dat.FileName,
                FromFolder = dat.SourcePath.IsNotNullOrWhiteSpace(),
                GameCount = dat.GameCount,
                RomCount = dat.RomCount,
                Added = dat.Added
            };
        }
    }
}
