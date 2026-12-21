using System;
using System.Linq;
using NzbDrone.Common.Disk;
using NzbDrone.Core.Games;
using NzbDrone.Core.Localization;

namespace NzbDrone.Core.HealthCheck.Checks
{
    public class MountCheck : HealthCheckBase
    {
        private readonly IDiskProvider _diskProvider;
        private readonly IPlatformReleaseService _platformReleaseService;

        public MountCheck(IDiskProvider diskProvider, IPlatformReleaseService platformReleaseService, ILocalizationService localizationService)
            : base(localizationService)
        {
            _diskProvider = diskProvider;
            _platformReleaseService = platformReleaseService;
        }

        public override HealthCheck Check()
        {
            // Not best for optimization but due to possible symlinks and junctions, we get mounts based on game paths so internals can handle mount resolution.
            var mounts = _platformReleaseService.GetAllPaths()
                .Where(p => _diskProvider.FolderExists(p))
                .Select(p => new Tuple<IMount, string>(_diskProvider.GetMount(p), p))
                .Where(m => m.Item1 is { MountOptions.IsReadOnly: true })
                .DistinctBy(m => m.Item1.RootDirectory)
                .ToList();

            if (mounts.Any())
            {
                return new HealthCheck(GetType(),
                    HealthCheckResult.Error,
                    $"{_localizationService.GetLocalizedString("MountSeriesHealthCheckMessage")}{string.Join(", ", mounts.Select(m => $"{m.Item1.Name} ({m.Item2})"))}",
                    "#series-mount-ro");
            }

            return new HealthCheck(GetType());
        }
    }
}
