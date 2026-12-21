using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using FluentValidation.Results;
using NLog;
using NzbDrone.Common.Disk;
using NzbDrone.Common.Extensions;
using NzbDrone.Common.Processes;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Games;
using NzbDrone.Core.HealthCheck;
using NzbDrone.Core.Localization;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.Tags;
using NzbDrone.Core.ThingiProvider;
using NzbDrone.Core.Validation;

namespace NzbDrone.Core.Notifications.CustomScript
{
    public class CustomScript : NotificationBase<CustomScriptSettings>
    {
        private readonly IConfigFileProvider _configFileProvider;
        private readonly IConfigService _configService;
        private readonly IDiskProvider _diskProvider;
        private readonly IProcessProvider _processProvider;
        private readonly ITagRepository _tagRepository;
        private readonly IPlatformRegistry _platformRegistry;
        private readonly ILocalizationService _localizationService;
        private readonly Logger _logger;

        public CustomScript(IConfigFileProvider configFileProvider,
            IConfigService configService,
            IDiskProvider diskProvider,
            IProcessProvider processProvider,
            ITagRepository tagRepository,
            IPlatformRegistry platformRegistry,
            ILocalizationService localizationService,
            Logger logger)
        {
            _configFileProvider = configFileProvider;
            _configService = configService;
            _diskProvider = diskProvider;
            _processProvider = processProvider;
            _tagRepository = tagRepository;
            _platformRegistry = platformRegistry;
            _localizationService = localizationService;
            _logger = logger;
        }

        public override string Name => _localizationService.GetLocalizedString("NotificationsCustomScriptSettingsName");

        public override string Link => "https://wiki.servarr.com/sonarr/settings#connections";

        public override ProviderMessage Message => new ProviderMessage(_localizationService.GetLocalizedString("NotificationsCustomScriptSettingsProviderMessage", new Dictionary<string, object> { { "eventTypeTest", "Test" } }), ProviderMessageType.Warning);

        public override void OnGrab(GrabMessage message)
        {
            var remoteGame = message.RemoteGame;
            var environmentVariables = new StringDictionary();

            environmentVariables.Add("Gamarr_EventType", "Grab");
            environmentVariables.Add("Gamarr_InstanceName", _configFileProvider.InstanceName);
            environmentVariables.Add("Gamarr_ApplicationUrl", _configService.ApplicationUrl);
            AddGame(environmentVariables, message.Game);
            AddPlatformRelease(environmentVariables, message.PlatformRelease);
            environmentVariables.Add("Gamarr_Release_Title", remoteGame.Release.Title);
            environmentVariables.Add("Gamarr_Release_Indexer", remoteGame.Release.Indexer ?? string.Empty);
            environmentVariables.Add("Gamarr_Release_Size", remoteGame.Release.Size.ToString());
            environmentVariables.Add("Gamarr_Release_Quality", remoteGame.Quality.Quality.Name);
            environmentVariables.Add("Gamarr_Release_QualityVersion", remoteGame.Quality.Revision.Version.ToString());
            environmentVariables.Add("Gamarr_Release_ReleaseGroup", remoteGame.ParsedRelease?.ReleaseGroup ?? string.Empty);
            environmentVariables.Add("Gamarr_Release_Regions", string.Join("|", remoteGame.ParsedRelease?.Regions ?? new List<Region>()));
            environmentVariables.Add("Gamarr_Release_IndexerFlags", remoteGame.Release.IndexerFlags.ToString());
            environmentVariables.Add("Gamarr_Release_MatchConfidence", remoteGame.MatchConfidence.ToString());
            environmentVariables.Add("Gamarr_Release_MatchOverridden", remoteGame.MatchOverridden.ToString());
            environmentVariables.Add("Gamarr_Release_CustomFormat", string.Join("|", remoteGame.CustomFormats));
            environmentVariables.Add("Gamarr_Release_CustomFormatScore", remoteGame.CustomFormatScore.ToString());
            environmentVariables.Add("Gamarr_Download_Client", message.DownloadClientName ?? string.Empty);
            environmentVariables.Add("Gamarr_Download_Client_Type", message.DownloadClientType ?? string.Empty);
            environmentVariables.Add("Gamarr_Download_Id", message.DownloadId ?? string.Empty);

            ExecuteScript(environmentVariables);
        }

        public override void OnGameAdd(GameAddMessage message)
        {
            var environmentVariables = new StringDictionary();

            environmentVariables.Add("Gamarr_EventType", "GameAdd");
            environmentVariables.Add("Gamarr_InstanceName", _configFileProvider.InstanceName);
            environmentVariables.Add("Gamarr_ApplicationUrl", _configService.ApplicationUrl);
            AddGame(environmentVariables, message.Game);

            ExecuteScript(environmentVariables);
        }

        public override void OnGameDelete(GameDeleteMessage deleteMessage)
        {
            var environmentVariables = new StringDictionary();

            environmentVariables.Add("Gamarr_EventType", "GameDelete");
            environmentVariables.Add("Gamarr_InstanceName", _configFileProvider.InstanceName);
            environmentVariables.Add("Gamarr_ApplicationUrl", _configService.ApplicationUrl);
            AddGame(environmentVariables, deleteMessage.Game);
            environmentVariables.Add("Gamarr_Game_DeletedFiles", deleteMessage.DeletedFiles.ToString());

            ExecuteScript(environmentVariables);
        }

        public override void OnHealthIssue(HealthCheck.HealthCheck healthCheck)
        {
            var environmentVariables = new StringDictionary();

            environmentVariables.Add("Gamarr_EventType", "HealthIssue");
            environmentVariables.Add("Gamarr_InstanceName", _configFileProvider.InstanceName);
            environmentVariables.Add("Gamarr_ApplicationUrl", _configService.ApplicationUrl);
            environmentVariables.Add("Gamarr_Health_Issue_Level", Enum.GetName(typeof(HealthCheckResult), healthCheck.Type));
            environmentVariables.Add("Gamarr_Health_Issue_Message", healthCheck.Message);
            environmentVariables.Add("Gamarr_Health_Issue_Type", healthCheck.Source.Name);
            environmentVariables.Add("Gamarr_Health_Issue_Wiki", healthCheck.WikiUrl.ToString() ?? string.Empty);

            ExecuteScript(environmentVariables);
        }

        public override void OnHealthRestored(HealthCheck.HealthCheck previousCheck)
        {
            var environmentVariables = new StringDictionary();

            environmentVariables.Add("Gamarr_EventType", "HealthRestored");
            environmentVariables.Add("Gamarr_InstanceName", _configFileProvider.InstanceName);
            environmentVariables.Add("Gamarr_ApplicationUrl", _configService.ApplicationUrl);
            environmentVariables.Add("Gamarr_Health_Restored_Level", Enum.GetName(typeof(HealthCheckResult), previousCheck.Type));
            environmentVariables.Add("Gamarr_Health_Restored_Message", previousCheck.Message);
            environmentVariables.Add("Gamarr_Health_Restored_Type", previousCheck.Source.Name);
            environmentVariables.Add("Gamarr_Health_Restored_Wiki", previousCheck.WikiUrl.ToString() ?? string.Empty);

            ExecuteScript(environmentVariables);
        }

        public override void OnApplicationUpdate(ApplicationUpdateMessage updateMessage)
        {
            var environmentVariables = new StringDictionary();

            environmentVariables.Add("Gamarr_EventType", "ApplicationUpdate");
            environmentVariables.Add("Gamarr_InstanceName", _configFileProvider.InstanceName);
            environmentVariables.Add("Gamarr_ApplicationUrl", _configService.ApplicationUrl);
            environmentVariables.Add("Gamarr_Update_Message", updateMessage.Message);
            environmentVariables.Add("Gamarr_Update_NewVersion", updateMessage.NewVersion.ToString());
            environmentVariables.Add("Gamarr_Update_PreviousVersion", updateMessage.PreviousVersion.ToString());

            ExecuteScript(environmentVariables);
        }

        public override void OnManualInteractionRequired(ManualInteractionRequiredMessage message)
        {
            var environmentVariables = new StringDictionary();

            environmentVariables.Add("Gamarr_EventType", "ManualInteractionRequired");
            environmentVariables.Add("Gamarr_InstanceName", _configFileProvider.InstanceName);
            environmentVariables.Add("Gamarr_ApplicationUrl", _configService.ApplicationUrl);
            AddGame(environmentVariables, message.Game);
            AddPlatformRelease(environmentVariables, message.PlatformRelease);
            environmentVariables.Add("Gamarr_Download_Client", message.DownloadClientInfo?.Name ?? string.Empty);
            environmentVariables.Add("Gamarr_Download_Client_Type", message.DownloadClientInfo?.Type ?? string.Empty);
            environmentVariables.Add("Gamarr_Download_Id", message.DownloadId ?? string.Empty);
            environmentVariables.Add("Gamarr_Download_Size", message.TrackedDownload.DownloadItem.TotalSize.ToString());
            environmentVariables.Add("Gamarr_Download_Title", message.TrackedDownload.DownloadItem.Title);

            ExecuteScript(environmentVariables);
        }

        public override ValidationResult Test()
        {
            var failures = new List<ValidationFailure>();

            if (!_diskProvider.FileExists(Settings.Path))
            {
                failures.Add(new NzbDroneValidationFailure("Path", _localizationService.GetLocalizedString("NotificationsCustomScriptValidationFileDoesNotExist")));
            }

            if (failures.Empty())
            {
                try
                {
                    var environmentVariables = new StringDictionary();
                    environmentVariables.Add("Gamarr_EventType", "Test");
                    environmentVariables.Add("Gamarr_InstanceName", _configFileProvider.InstanceName);
                    environmentVariables.Add("Gamarr_ApplicationUrl", _configService.ApplicationUrl);

                    var processOutput = ExecuteScript(environmentVariables);

                    if (processOutput.ExitCode != 0)
                    {
                        failures.Add(new NzbDroneValidationFailure(string.Empty, $"Script exited with code: {processOutput.ExitCode}"));
                    }
                }
                catch (Exception ex)
                {
                    _logger.Error(ex);
                    failures.Add(new NzbDroneValidationFailure(string.Empty, ex.Message));
                }
            }

            return new ValidationResult(failures);
        }

        private ProcessOutput ExecuteScript(StringDictionary environmentVariables)
        {
            _logger.Debug("Executing external script: {0}", Settings.Path);

            var processOutput = _processProvider.StartAndCapture(Settings.Path, Settings.Arguments, environmentVariables);

            _logger.Debug("Executed external script: {0} - Status: {1}", Settings.Path, processOutput.ExitCode);
            _logger.Debug("Script Output: \r\n{0}", string.Join("\r\n", processOutput.Lines));

            return processOutput;
        }

        private bool ValidatePathParent(string possibleParent, string path)
        {
            return possibleParent.IsParentPath(path);
        }

        public override void OnImport(ImportMessage message)
        {
            var environmentVariables = new StringDictionary();
            var basePath = message.PlatformRelease?.Path ?? string.Empty;
            var file = message.GameFile;

            environmentVariables.Add("Gamarr_EventType", "Import");
            environmentVariables.Add("Gamarr_InstanceName", _configFileProvider.InstanceName);
            environmentVariables.Add("Gamarr_ApplicationUrl", _configService.ApplicationUrl);
            AddGame(environmentVariables, message.Game);
            AddPlatformRelease(environmentVariables, message.PlatformRelease);
            environmentVariables.Add("Gamarr_IsUpgrade", message.IsUpgrade.ToString());
            environmentVariables.Add("Gamarr_GameFile_Id", file.Id.ToString());
            environmentVariables.Add("Gamarr_GameFile_RelativePath", file.RelativePath);
            environmentVariables.Add("Gamarr_GameFile_Path", System.IO.Path.Combine(basePath, file.RelativePath));
            environmentVariables.Add("Gamarr_GameFile_Paths", string.Join("|", file.Parts.Select(p => System.IO.Path.Combine(basePath, p.RelativePath))));
            environmentVariables.Add("Gamarr_GameFile_Quality", file.Quality?.Quality?.Name ?? string.Empty);
            environmentVariables.Add("Gamarr_GameFile_ReleaseGroup", file.ReleaseGroup ?? string.Empty);
            environmentVariables.Add("Gamarr_GameFile_SceneName", file.ReleaseName ?? string.Empty);
            environmentVariables.Add("Gamarr_GameFile_SourcePath", message.SourcePath ?? string.Empty);
            environmentVariables.Add("Gamarr_GameFile_Sha1", string.Join("|", file.Parts.Select(p => p.Sha1 ?? string.Empty)));
            environmentVariables.Add("Gamarr_DeletedPaths", string.Join("|", message.ReplacedFiles.SelectMany(f => f.Parts).Select(p => System.IO.Path.Combine(basePath, p.RelativePath))));
            environmentVariables.Add("Gamarr_Download_Client", message.DownloadClientInfo?.Name ?? string.Empty);
            environmentVariables.Add("Gamarr_Download_Client_Type", message.DownloadClientInfo?.Type ?? string.Empty);
            environmentVariables.Add("Gamarr_Download_Id", message.DownloadId ?? string.Empty);

            ExecuteScript(environmentVariables);
        }

        private void AddGame(StringDictionary environmentVariables, Game game)
        {
            environmentVariables.Add("Gamarr_Game_Id", game?.Id.ToString() ?? string.Empty);
            environmentVariables.Add("Gamarr_Game_Title", game?.Title ?? string.Empty);
            environmentVariables.Add("Gamarr_Game_TitleSlug", game?.TitleSlug ?? string.Empty);
            environmentVariables.Add("Gamarr_Game_Year", game?.Year.ToString() ?? string.Empty);
            environmentVariables.Add("Gamarr_Game_MetadataSource", game?.MetadataSource ?? string.Empty);
            environmentVariables.Add("Gamarr_Game_MetadataId", game?.MetadataId ?? string.Empty);
            environmentVariables.Add("Gamarr_Game_Genres", string.Join("|", game?.Genres ?? new List<string>()));
            environmentVariables.Add("Gamarr_Game_Tags", string.Join("|", GetTagLabels(game?.Tags)));
        }

        private void AddPlatformRelease(StringDictionary environmentVariables, PlatformRelease platformRelease)
        {
            environmentVariables.Add("Gamarr_PlatformRelease_Id", platformRelease?.Id.ToString() ?? string.Empty);
            environmentVariables.Add("Gamarr_PlatformRelease_Platform", platformRelease?.PlatformId ?? string.Empty);
            environmentVariables.Add("Gamarr_PlatformRelease_PlatformName", platformRelease == null ? string.Empty : _platformRegistry.Find(platformRelease.PlatformId)?.Name ?? platformRelease.PlatformId);
            environmentVariables.Add("Gamarr_PlatformRelease_Edition", platformRelease?.Edition ?? string.Empty);
            environmentVariables.Add("Gamarr_PlatformRelease_Path", platformRelease?.Path ?? string.Empty);
            environmentVariables.Add("Gamarr_PlatformRelease_Tags", string.Join("|", GetTagLabels(platformRelease?.Tags)));
        }

        private List<string> GetTagLabels(IEnumerable<int> tags)
        {
            if (tags == null)
            {
                return new List<string>();
            }

            return _tagRepository.GetTags(tags.ToHashSet())
                .Select(s => s.Label)
                .Where(l => l.IsNotNullOrWhiteSpace())
                .OrderBy(l => l)
                .ToList();
        }
    }
}
