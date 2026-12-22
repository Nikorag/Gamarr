using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentValidation.Results;
using NLog;
using NzbDrone.Common.Cache;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Import;

namespace NzbDrone.Core.Notifications.RomM
{
    // Tells RomM to scan when games are imported, upgraded or deleted, so its library follows Gamarr's.
    public class RomM : NotificationBase<RomMSettings>
    {
        // RomM added POST /api/tasks/scan in 5.4.0.
        private static readonly Version MinimumVersion = new(5, 4, 0);

        private readonly IRomMProxy _proxy;
        private readonly IGamePathBuilder _pathBuilder;
        private readonly ICached<PendingScan> _pending;
        private readonly Logger _logger;

        public RomM(IRomMProxy proxy, IGamePathBuilder pathBuilder, ICacheManager cacheManager, Logger logger)
        {
            _proxy = proxy;
            _pathBuilder = pathBuilder;
            _pending = cacheManager.GetCache<PendingScan>(GetType(), "pendingScans");
            _logger = logger;
        }

        public override string Name => "RomM";
        public override string Link => "https://romm.app/";

        public override void OnImport(ImportMessage message)
        {
            Queue(PlatformFolder(_pathBuilder, message.PlatformRelease));
        }

        public override void OnGameDelete(GameDeleteMessage deleteMessage)
        {
            if (deleteMessage.DeletedFiles)
            {
                // The deleted game's platforms aren't in the message; a quick scan of everything reconciles them.
                Queue(null);
            }
        }

        // Scans are sent once per download-processing cycle, not once per file.
        public override void ProcessQueue()
        {
            var key = Key();
            var pending = _pending.Find(key);

            if (pending == null)
            {
                return;
            }

            _pending.Remove(key);

            var folders = Settings.ScanChangedPlatformsOnly && !pending.All ? pending.Folders.ToList() : new List<string>();
            var result = _proxy.Scan(Settings, folders);

            if (result == RomMScanResult.AlreadyRunning)
            {
                _logger.Info("RomM is already scanning; it will pick up the changes in that or its next scan");
            }
            else
            {
                _logger.Debug("Asked RomM to scan {0}", folders.Any() ? string.Join(", ", folders) : "the whole library");
            }
        }

        public override ValidationResult Test()
        {
            var failures = new List<ValidationFailure>();

            try
            {
                var version = _proxy.GetVersion(Settings);

                if (version.IsNullOrWhiteSpace())
                {
                    failures.Add(new ValidationFailure("Url", "This doesn't look like RomM: it didn't report a version"));
                    return new ValidationResult(failures);
                }

                if (Version.TryParse(version.Split('-', '+')[0], out var parsed) && parsed < MinimumVersion)
                {
                    failures.Add(new ValidationFailure("Url", $"RomM {version} is too old; Gamarr needs RomM {MinimumVersion} or later"));
                    return new ValidationResult(failures);
                }

                _proxy.CheckToken(Settings);
                _proxy.CheckCanScan(Settings);
                _proxy.GetPlatforms(Settings);
            }
            catch (RomMException ex)
            {
                failures.Add(new ValidationFailure(ex.Message.Contains("token") || ex.Message.Contains("scope") ? "ApiToken" : "Url", ex.Message));
            }

            return new ValidationResult(failures);
        }

        // RomM names a platform by its folder: the last part of the release's library path (roms/<platform>), or the
        // one above it in RomM's <platform>/roms layout.
        public static string PlatformFolder(IGamePathBuilder pathBuilder, PlatformRelease release)
        {
            var basePath = release == null ? null : pathBuilder.GetReleaseBasePath(release);

            if (basePath.IsNullOrWhiteSpace())
            {
                return null;
            }

            var path = basePath.TrimEnd('/', '\\');
            var folder = Path.GetFileName(path);

            return folder.Equals("roms", StringComparison.OrdinalIgnoreCase) ? Path.GetFileName(Path.GetDirectoryName(path)) : folder;
        }

        private void Queue(string folder)
        {
            var key = Key();
            var pending = _pending.Find(key) ?? new PendingScan();

            if (folder == null)
            {
                pending.All = true;
            }
            else
            {
                pending.Folders.Add(folder);
            }

            _pending.Set(key, pending, TimeSpan.FromHours(1));
        }

        private string Key() => $"{Definition.Id}:{Settings.Url}";

        public class PendingScan
        {
            public HashSet<string> Folders { get; } = new(StringComparer.OrdinalIgnoreCase);
            public bool All { get; set; }
        }
    }
}
