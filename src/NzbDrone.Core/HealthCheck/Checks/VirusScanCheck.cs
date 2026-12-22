using System;
using System.Collections.Generic;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Configuration.Events;
using NzbDrone.Core.Lifecycle;
using NzbDrone.Core.Localization;
using NzbDrone.Core.VirusScanning;

namespace NzbDrone.Core.HealthCheck.Checks
{
    // With virus scanning on, imports wait for clamd: say so when it can't be reached or its definitions are old.
    [CheckOn(typeof(ApplicationStartedEvent))]
    [CheckOn(typeof(ConfigSavedEvent))]
    public class VirusScanCheck : HealthCheckBase
    {
        private readonly IConfigService _configService;
        private readonly IVirusScanService _virusScanService;

        public VirusScanCheck(IConfigService configService, IVirusScanService virusScanService, ILocalizationService localizationService)
            : base(localizationService)
        {
            _configService = configService;
            _virusScanService = virusScanService;
        }

        public override HealthCheck Check()
        {
            if (!_configService.VirusScanEnabled)
            {
                return new HealthCheck(GetType());
            }

            var result = _virusScanService.Test(new VirusScanSettings
            {
                Host = _configService.VirusScanHost,
                Port = _configService.VirusScanPort,
                Method = _configService.VirusScanMethod
            });

            if (!result.IsValid)
            {
                return new HealthCheck(GetType(),
                    HealthCheckResult.Error,
                    _localizationService.GetLocalizedString("VirusScanUnavailableHealthCheckMessage", new Dictionary<string, object> { { "message", result.Message } }),
                    "#virus-scanning");
            }

            if (result.Version.DatabaseDate < DateTime.UtcNow - VirusScanService.MaximumDatabaseAge)
            {
                return new HealthCheck(GetType(),
                    HealthCheckResult.Warning,
                    _localizationService.GetLocalizedString("VirusScanOutdatedHealthCheckMessage", new Dictionary<string, object> { { "date", result.Version.DatabaseDate.Value.ToString("yyyy-MM-dd") } }),
                    "#virus-scanning");
            }

            return new HealthCheck(GetType());
        }
    }
}
