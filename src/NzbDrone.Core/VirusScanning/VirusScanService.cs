using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NLog;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Configuration;

namespace NzbDrone.Core.VirusScanning
{
    public class VirusScanFinding
    {
        public string Path { get; set; }

        // The signature when infected, why the scan failed otherwise.
        public string Detail { get; set; }
    }

    public class VirusScanReport
    {
        public VirusScanReport()
        {
            Infected = new List<VirusScanFinding>();
            Failed = new List<VirusScanFinding>();
        }

        public List<VirusScanFinding> Infected { get; set; }
        public List<VirusScanFinding> Failed { get; set; }
        public bool IsClean => Infected.Empty() && Failed.Empty();
    }

    public class VirusScanTestResult
    {
        public bool IsValid { get; set; }
        public string Message { get; set; }
        public ClamdVersion Version { get; set; }
    }

    public interface IVirusScanService
    {
        bool Enabled { get; }
        VirusScanFailureAction FailureAction { get; }
        VirusScanReport Scan(IEnumerable<string> paths);
        VirusScanTestResult Test(VirusScanSettings settings);
    }

    public class VirusScanService : IVirusScanService
    {
        // Signatures older than this are out of date: freshclam normally updates them several times a day.
        public static readonly TimeSpan MaximumDatabaseAge = TimeSpan.FromDays(3);

        private readonly IClamdClient _clamdClient;
        private readonly IConfigService _configService;
        private readonly Logger _logger;

        public VirusScanService(IClamdClient clamdClient, IConfigService configService, Logger logger)
        {
            _clamdClient = clamdClient;
            _configService = configService;
            _logger = logger;
        }

        public bool Enabled => _configService.VirusScanEnabled;
        public VirusScanFailureAction FailureAction => _configService.VirusScanFailureAction;

        public VirusScanReport Scan(IEnumerable<string> paths)
        {
            var settings = CurrentSettings();
            var report = new VirusScanReport();

            foreach (var path in paths.Distinct(StringComparer.Ordinal))
            {
                try
                {
                    var result = _clamdClient.Scan(settings, path);

                    switch (result.Verdict)
                    {
                        case ClamdVerdict.Infected:
                            _logger.Warn("Virus scan found {0} in {1}", result.Detail, path);
                            report.Infected.Add(new VirusScanFinding { Path = path, Detail = result.Detail });
                            break;
                        case ClamdVerdict.Error:
                            _logger.Warn("Virus scan of {0} failed: {1}", path, result.Detail);
                            report.Failed.Add(new VirusScanFinding { Path = path, Detail = result.Detail });
                            break;
                        default:
                            _logger.Debug("Virus scan of {0}: clean", path);
                            break;
                    }
                }
                catch (Exception ex) when (ex is ClamdException or IOException or UnauthorizedAccessException)
                {
                    _logger.Warn(ex, "Virus scan of {0} failed", path);
                    report.Failed.Add(new VirusScanFinding { Path = path, Detail = ex.Message });

                    // clamd being unreachable fails every file the same way.
                    if (ex is ClamdException)
                    {
                        break;
                    }
                }
            }

            return report;
        }

        public VirusScanTestResult Test(VirusScanSettings settings)
        {
            if (settings.Host.IsNullOrWhiteSpace())
            {
                return new VirusScanTestResult { Message = "Enter the host clamd runs on" };
            }

            try
            {
                var version = _clamdClient.Version(settings);

                if (version.DatabaseDate == null)
                {
                    return new VirusScanTestResult { Version = version, Message = $"{version.Version} answered, but has no virus definitions loaded" };
                }

                var stale = DateTime.UtcNow - version.DatabaseDate.Value > MaximumDatabaseAge;

                return new VirusScanTestResult
                {
                    IsValid = true,
                    Version = version,
                    Message = stale
                        ? $"{version.Version} is reachable, but its virus definitions are from {version.DatabaseDate:yyyy-MM-dd}. Check that freshclam is running"
                        : $"{version.Version}, definitions {version.DatabaseVersion} from {version.DatabaseDate:yyyy-MM-dd}"
                };
            }
            catch (ClamdException ex)
            {
                return new VirusScanTestResult { Message = ex.Message };
            }
        }

        private VirusScanSettings CurrentSettings()
        {
            return new VirusScanSettings
            {
                Host = _configService.VirusScanHost,
                Port = _configService.VirusScanPort,
                Method = _configService.VirusScanMethod
            };
        }
    }
}
