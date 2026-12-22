using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using NzbDrone.Common.EnvironmentInfo;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Validation;
using NzbDrone.Core.Validation.Paths;
using NzbDrone.Core.VirusScanning;
using Sonarr.Http;

namespace Sonarr.Api.V3.Config
{
    [V3ApiController("config/mediamanagement")]
    public class MediaManagementConfigController : ConfigController<MediaManagementConfigResource>
    {
        private readonly IVirusScanService _virusScanService;

        public MediaManagementConfigController(IConfigService configService,
                                           PathExistsValidator pathExistsValidator,
                                           FolderChmodValidator folderChmodValidator,
                                           FolderWritableValidator folderWritableValidator,
                                           StartupFolderValidator startupFolderValidator,
                                           SystemFolderValidator systemFolderValidator,
                                           RootFolderAncestorValidator rootFolderAncestorValidator,
                                           RootFolderValidator rootFolderValidator,
                                           IVirusScanService virusScanService)
            : base(configService)
        {
            _virusScanService = virusScanService;

            SharedValidator.RuleFor(c => c.VirusScanHost).NotEmpty().When(c => c.VirusScanEnabled);
            SharedValidator.RuleFor(c => c.VirusScanPort).InclusiveBetween(1, 65535);

            SharedValidator.RuleFor(c => c.RecycleBinCleanupDays).GreaterThanOrEqualTo(0);
            SharedValidator.RuleFor(c => c.ChmodFolder).SetValidator(folderChmodValidator).When(c => !string.IsNullOrEmpty(c.ChmodFolder) && (OsInfo.IsLinux || OsInfo.IsOsx));

            SharedValidator.RuleFor(c => c.RecycleBin).IsValidPath()
                                                      .SetValidator(folderWritableValidator)
                                                      .SetValidator(rootFolderValidator)
                                                      .SetValidator(pathExistsValidator)
                                                      .SetValidator(rootFolderAncestorValidator)
                                                      .SetValidator(startupFolderValidator)
                                                      .SetValidator(systemFolderValidator)
                                                      .When(c => !string.IsNullOrWhiteSpace(c.RecycleBin));

            SharedValidator.RuleFor(c => c.ScriptImportPath).IsValidPath().When(c => c.UseScriptImport);

            SharedValidator.RuleFor(c => c.MinimumFreeSpaceWhenImporting).GreaterThanOrEqualTo(100);
        }

        // Settings > Media Management > Virus Scanning > Test: checks the values in the form, saved or not.
        [HttpPost("virusscan/test")]
        [Consumes("application/json")]
        [Produces("application/json")]
        public ActionResult<VirusScanTestResource> TestVirusScan([FromBody] VirusScanTestRequest resource)
        {
            var result = _virusScanService.Test(new VirusScanSettings
            {
                Host = resource.VirusScanHost,
                Port = resource.VirusScanPort,
                Method = resource.VirusScanMethod
            });

            var response = new VirusScanTestResource { IsValid = result.IsValid, Message = result.Message };

            return result.IsValid ? response : BadRequest(response);
        }

        protected override MediaManagementConfigResource ToResource(IConfigService model)
        {
            return MediaManagementConfigResourceMapper.ToResource(model);
        }
    }
}
