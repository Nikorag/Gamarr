using System.Collections.Generic;
using System.Linq;
using NLog;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.CustomFormats;
using NzbDrone.Core.CustomFormats.Events;
using NzbDrone.Core.Games;
using NzbDrone.Core.Lifecycle;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.Qualities;

namespace NzbDrone.Core.Profiles.Qualities
{
    public interface IQualityProfileService
    {
        QualityProfile Add(QualityProfile profile);
        void Update(QualityProfile profile);
        void Delete(int id);
        List<QualityProfile> All();
        QualityProfile Get(int id);
        bool Exists(int id);
        QualityProfile GetDefaultProfile(string name, Quality cutoff = null, params Quality[] allowed);
        QualityProfile BuildPreset(GameProfilePreset preset);
        void UpdateALlSizeLimits(params QualityProfileSizeLimit[] sizeLimits);
    }

    public class QualityProfileService : IQualityProfileService,
                                         IHandle<ApplicationStartedEvent>,
                                         IHandle<CustomFormatAddedEvent>,
                                         IHandle<CustomFormatDeletedEvent>
    {
        private static readonly HashSet<string> SonarrDefaultProfileNames = new() { "Any", "SD", "HD-720p", "HD-1080p", "Ultra-HD", "HD - 720p/1080p" };

        private readonly IQualityProfileRepository _qualityProfileRepository;
        private readonly ICustomFormatService _formatService;
        private readonly IPlatformReleaseService _platformReleaseService;
        private readonly Logger _logger;

        public QualityProfileService(IQualityProfileRepository qualityProfileRepository,
                                     ICustomFormatService formatService,
                                     IPlatformReleaseService platformReleaseService,
                                     Logger logger)
        {
            _platformReleaseService = platformReleaseService;
            _qualityProfileRepository = qualityProfileRepository;
            _formatService = formatService;
            _logger = logger;
        }

        public QualityProfile Add(QualityProfile profile)
        {
            return _qualityProfileRepository.Insert(profile);
        }

        public void Update(QualityProfile profile)
        {
            _qualityProfileRepository.Update(profile);
        }

        public void Delete(int id)
        {
            if (_platformReleaseService.GetAll().Any(r => r.QualityProfileId == id))
            {
                var profile = _qualityProfileRepository.Get(id);
                throw new QualityProfileInUseException(profile.Name);
            }

            _qualityProfileRepository.Delete(id);
        }

        public List<QualityProfile> All()
        {
            return _qualityProfileRepository.All().ToList();
        }

        public QualityProfile Get(int id)
        {
            return _qualityProfileRepository.Get(id);
        }

        public bool Exists(int id)
        {
            return _qualityProfileRepository.Exists(id);
        }

        public void Handle(ApplicationStartedEvent message)
        {
            var profiles = All();

            if (!profiles.Any() || !profiles.Any(AllowsRomQuality))
            {
                SetUpGameProfiles();
                AddMissingQualities();
                return;
            }

            // Profiles saved before PC support don't list PC qualities at all. That happens once: after this
            // they do, so a PC Standard profile the user deletes stays deleted.
            var pcIds = Quality.PcQualities.Select(q => q.Id).ToHashSet();
            var beforePc = !profiles.Any(p => p.Items.SelectMany(i => i.GetQualities()).Any(q => pcIds.Contains(q.Id)));

            AddMissingQualities();

            if (beforePc && profiles.All(p => p.Name != GameProfilePresets.PcStandard.Name))
            {
                _logger.Info("Adding the {0} quality profile for PC games", GameProfilePresets.PcStandard.Name);
                Add(BuildPreset(GameProfilePresets.PcStandard));
            }
        }

        // Qualities added since a profile was saved are added to it, not allowed, so the profile can rank them.
        private void AddMissingQualities()
        {
            foreach (var profile in All())
            {
                var present = profile.Items.SelectMany(i => i.GetQualities()).Select(q => q.Id).ToHashSet();
                var missing = Quality.DefaultQualityDefinitions.OrderBy(d => d.Weight).Where(d => !present.Contains(d.Quality.Id)).ToList();

                if (missing.Empty())
                {
                    continue;
                }

                profile.Items.AddRange(missing.Select(d => new QualityProfileQualityItem
                {
                    Quality = d.Quality,
                    Allowed = false,
                    MinSize = d.MinSize,
                    MaxSize = d.MaxSize,
                    PreferredSize = d.PreferredSize
                }));

                _logger.Info("Added {0} to quality profile {1}", string.Join(", ", missing.Select(d => d.Quality.Name)), profile.Name);
                Update(profile);
            }
        }

        private void SetUpGameProfiles()
        {
            _logger.Info("Setting up the Gamarr quality profiles and custom formats");

            var existingFormats = _formatService.All().Select(f => f.Name).ToHashSet();

            foreach (var format in GameProfilePresets.DefaultCustomFormats().Where(f => !existingFormats.Contains(f.Name)))
            {
                _formatService.Insert(format);
            }

            // Profiles from before ROM qualities existed allow nothing a game release can be. Sonarr's own TV
            // defaults that nothing uses are removed; the rest get the Retro Standard qualities, keeping their id
            // so the releases using them keep working.
            var inUse = _platformReleaseService.GetAll().Select(r => r.QualityProfileId).ToHashSet();

            foreach (var legacy in All())
            {
                if (SonarrDefaultProfileNames.Contains(legacy.Name) && !inUse.Contains(legacy.Id))
                {
                    _logger.Info("Removing unused TV quality profile {0}", legacy.Name);
                    _qualityProfileRepository.Delete(legacy.Id);
                    continue;
                }

                var preset = BuildPreset(GameProfilePresets.RetroStandard);

                legacy.Items = preset.Items;
                legacy.Cutoff = preset.Cutoff;
                legacy.FormatItems = preset.FormatItems;
                legacy.MinFormatScore = preset.MinFormatScore;
                legacy.CutoffFormatScore = preset.CutoffFormatScore;
                legacy.MinUpgradeFormatScore = preset.MinUpgradeFormatScore;
                legacy.UpgradeAllowed = true;

                _logger.Info("Quality profile {0} now uses ROM qualities", legacy.Name);
                Update(legacy);
            }

            var names = All().Select(p => p.Name).ToHashSet();

            foreach (var preset in GameProfilePresets.All.Where(p => !names.Contains(p.Name)))
            {
                Add(BuildPreset(preset));
            }
        }

        public QualityProfile BuildPreset(GameProfilePreset preset)
        {
            var profile = GetDefaultProfile(preset.Name, preset.Cutoff, preset.Allowed);

            profile.UpgradeAllowed = true;
            profile.MinFormatScore = preset.MinFormatScore;
            profile.CutoffFormatScore = 0;
            profile.MinUpgradeFormatScore = 1;

            foreach (var item in profile.FormatItems)
            {
                item.Score = preset.FormatScores.GetValueOrDefault(item.Format.Name);
            }

            return profile;
        }

        private static bool AllowsRomQuality(QualityProfile profile)
        {
            var romIds = Quality.RomQualities.Select(q => q.Id).ToHashSet();

            return profile.Items.Any(i => i.Allowed && (romIds.Contains(i.Quality?.Id ?? -1) || i.Items.Any(g => romIds.Contains(g.Quality.Id))));
        }

        public void Handle(CustomFormatAddedEvent message)
        {
            var all = All();

            foreach (var profile in all)
            {
                profile.FormatItems.Insert(0, new ProfileFormatItem
                {
                    Score = 0,
                    Format = message.CustomFormat
                });

                Update(profile);
            }
        }

        public void Handle(CustomFormatDeletedEvent message)
        {
            var all = All();
            foreach (var profile in all)
            {
                profile.FormatItems = profile.FormatItems.Where(c => c.Format.Id != message.CustomFormat.Id).ToList();

                if (profile.FormatItems.Empty())
                {
                    profile.MinFormatScore = 0;
                    profile.CutoffFormatScore = 0;
                    profile.MinUpgradeFormatScore = 1;
                }

                Update(profile);
            }
        }

        public QualityProfile GetDefaultProfile(string name, Quality cutoff = null, params Quality[] allowed)
        {
            var groupedQualites = Quality.DefaultQualityDefinitions.GroupBy(q => q.Weight);
            var items = new List<QualityProfileQualityItem>();
            var groupId = 1000;
            var profileCutoff = cutoff == null ? Quality.Unknown.Id : cutoff.Id;

            foreach (var group in groupedQualites)
            {
                if (group.Count() == 1)
                {
                    var quality = group.First().Quality;

                    items.Add(new QualityProfileQualityItem
                    {
                        Quality = group.First().Quality,
                        Allowed = allowed.Contains(quality),
                        MinSize = group.First().MinSize,
                        MaxSize = group.First().MaxSize,
                        PreferredSize = group.First().PreferredSize
                    });
                    continue;
                }

                var groupAllowed = group.Any(g => allowed.Contains(g.Quality));

                items.Add(new QualityProfileQualityItem
                {
                    Id = groupId,
                    Name = group.First().GroupName,
                    Items = group.Select(g => new QualityProfileQualityItem
                    {
                        Quality = g.Quality,
                        Allowed = groupAllowed,
                        MinSize = g.MinSize,
                        MaxSize = g.MaxSize,
                        PreferredSize = g.PreferredSize
                    }).ToList(),
                    Allowed = groupAllowed
                });

                if (group.Any(g => g.Quality.Id == profileCutoff))
                {
                    profileCutoff = groupId;
                }

                groupId++;
            }

            var formatItems = _formatService.All().Select(format => new ProfileFormatItem
            {
                Score = 0,
                Format = format
            }).ToList();

            var qualityProfile = new QualityProfile
                                 {
                                     Name = name,
                                     Cutoff = profileCutoff,
                                     Items = items,
                                     MinFormatScore = 0,
                                     CutoffFormatScore = 0,
                                     MinUpgradeFormatScore = 1,
                                     FormatItems = formatItems
                                 };

            return qualityProfile;
        }

        public void UpdateALlSizeLimits(params QualityProfileSizeLimit[] sizeLimits)
        {
            var all = All();

            foreach (var qualityProfile in all)
            {
                foreach (var sizeLimit in sizeLimits)
                {
                        var qualityIndex = qualityProfile.GetIndex(sizeLimit.Quality, true);
                        var qualityOrGroup = qualityProfile.Items[qualityIndex.Index];
                        var item = qualityOrGroup.Quality == null ? qualityOrGroup.Items[qualityIndex.GroupIndex] : qualityOrGroup;

                        item.MinSize = sizeLimit.MinSize;
                        item.MaxSize = sizeLimit.MaxSize;
                        item.PreferredSize = sizeLimit.PreferredSize;
                }
            }

            _qualityProfileRepository.UpdateMany(all);
        }

        private QualityProfile AddDefaultProfile(string name, Quality cutoff, params Quality[] allowed)
        {
            var profile = GetDefaultProfile(name, cutoff, allowed);

            return Add(profile);
        }
    }
}
