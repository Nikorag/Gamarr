using System;
using System.Collections.Generic;
using System.Net.Http;
using NLog;
using NzbDrone.Common.Disk;
using NzbDrone.Common.EnvironmentInfo;
using NzbDrone.Common.Messaging;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Datastore.Events;
using NzbDrone.Core.Download;
using NzbDrone.Core.Download.Clients;
using NzbDrone.Core.Localization;
using NzbDrone.Core.RemotePathMappings;
using NzbDrone.Core.ThingiProvider.Events;

namespace NzbDrone.Core.HealthCheck.Checks
{
    [CheckOn(typeof(ProviderUpdatedEvent<IDownloadClient>))]
    [CheckOn(typeof(ProviderDeletedEvent<IDownloadClient>))]
    [CheckOn(typeof(ModelEvent<RemotePathMapping>))]
    public class RemotePathMappingCheck : HealthCheckBase, IProvideHealthCheck
    {
        private readonly IDiskProvider _diskProvider;
        private readonly IProvideDownloadClient _downloadClientProvider;
        private readonly IConfigService _configService;
        private readonly Logger _logger;
        private readonly IOsInfo _osInfo;

        public RemotePathMappingCheck(IDiskProvider diskProvider,
                                      IProvideDownloadClient downloadClientProvider,
                                      IConfigService configService,
                                      IOsInfo osInfo,
                                      Logger logger,
                                      ILocalizationService localizationService)
            : base(localizationService)
        {
            _diskProvider = diskProvider;
            _downloadClientProvider = downloadClientProvider;
            _configService = configService;
            _logger = logger;
            _osInfo = osInfo;
        }

        public override HealthCheck Check()
        {
            // We don't care about client folders if we are not handling completed files
            if (!_configService.EnableCompletedDownloadHandling)
            {
                return new HealthCheck(GetType());
            }

            // Only check clients not in failure status, those get another message
            var clients = _downloadClientProvider.GetDownloadClients(true);

            foreach (var client in clients)
            {
                try
                {
                    var status = client.GetStatus();
                    var folders = status.OutputRootFolders;

                    foreach (var folder in folders)
                    {
                        if (!folder.IsValid)
                        {
                            if (!status.IsLocalhost)
                            {
                                return new HealthCheck(
                                    GetType(),
                                    HealthCheckResult.Error,
                                    _localizationService.GetLocalizedString(
                                        "RemotePathMappingWrongOSPathHealthCheckMessage", new Dictionary<string, object>
                                        {
                                            { "downloadClientName", client.Definition.Name },
                                            { "path", folder.FullPath },
                                            { "osName", _osInfo.Name }
                                        }),
                                    "#bad-remote-path-mapping");
                            }

                            if (_osInfo.IsDocker)
                            {
                                return new HealthCheck(
                                    GetType(),
                                    HealthCheckResult.Error,
                                    _localizationService.GetLocalizedString(
                                        "RemotePathMappingBadDockerPathHealthCheckMessage",
                                        new Dictionary<string, object>
                                        {
                                            { "downloadClientName", client.Definition.Name },
                                            { "path", folder.FullPath },
                                            { "osName", _osInfo.Name }
                                        }),
                                    "#docker-bad-remote-path-mapping");
                            }

                            return new HealthCheck(
                                GetType(),
                                HealthCheckResult.Error,
                                _localizationService.GetLocalizedString(
                                    "RemotePathMappingLocalWrongOSPathHealthCheckMessage",
                                    new Dictionary<string, object>
                                    {
                                        { "downloadClientName", client.Definition.Name },
                                        { "path", folder.FullPath },
                                        { "osName", _osInfo.Name }
                                    }),
                                "#bad-download-client-settings");
                        }

                        if (!_diskProvider.FolderExists(folder.FullPath))
                        {
                            if (_osInfo.IsDocker)
                            {
                                return new HealthCheck(
                                    GetType(),
                                    HealthCheckResult.Error,
                                    _localizationService.GetLocalizedString(
                                        "RemotePathMappingDockerFolderMissingHealthCheckMessage",
                                        new Dictionary<string, object>
                                        {
                                            { "downloadClientName", client.Definition.Name },
                                            { "path", folder.FullPath }
                                        }),
                                    "#docker-bad-remote-path-mapping");
                            }

                            if (!status.IsLocalhost)
                            {
                                return new HealthCheck(
                                    GetType(),
                                    HealthCheckResult.Error,
                                    _localizationService.GetLocalizedString(
                                        "RemotePathMappingLocalFolderMissingHealthCheckMessage",
                                        new Dictionary<string, object>
                                        {
                                            { "downloadClientName", client.Definition.Name },
                                            { "path", folder.FullPath }
                                        }),
                                    "#bad-remote-path-mapping");
                            }

                            return new HealthCheck(
                                GetType(),
                                HealthCheckResult.Error,
                                _localizationService.GetLocalizedString(
                                    "RemotePathMappingGenericPermissionsHealthCheckMessage",
                                    new Dictionary<string, object>
                                    {
                                        { "downloadClientName", client.Definition.Name },
                                        { "path", folder.FullPath }
                                    }),
                                "#permissions-error");
                        }
                    }
                }
                catch (DownloadClientException ex)
                {
                    _logger.Debug(ex, "Unable to communicate with {0}", client.Definition.Name);
                }
                catch (HttpRequestException ex)
                {
                    _logger.Debug(ex, "Unable to communicate with {0}", client.Definition.Name);
                }
                catch (Exception ex)
                {
                    _logger.Error(ex, "Unknown error occurred in RemotePathMapping HealthCheck");
                }
            }

            return new HealthCheck(GetType());
        }

        // Import failures (milestone 1D) will re-run this check with the failed import's paths; until then the
        // event-driven check is the same as the scheduled one.
        public HealthCheck Check(IEvent message)
        {
            return Check();
        }
    }
}
