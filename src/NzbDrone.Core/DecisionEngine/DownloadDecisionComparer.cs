using System;
using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Indexers;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Profiles.Delay;
using NzbDrone.Core.Qualities;

namespace NzbDrone.Core.DecisionEngine
{
    // Orders releases for the same platform release, best first.
    public class DownloadDecisionComparer : IComparer<DownloadDecision>
    {
        private readonly IConfigService _configService;
        private readonly IDelayProfileService _delayProfileService;

        public DownloadDecisionComparer(IConfigService configService, IDelayProfileService delayProfileService)
        {
            _configService = configService;
            _delayProfileService = delayProfileService;
        }

        public delegate int CompareDelegate(DownloadDecision x, DownloadDecision y);

        public int Compare(DownloadDecision x, DownloadDecision y)
        {
            var comparers = new List<CompareDelegate>
            {
                CompareQuality,
                CompareCustomFormatScore,
                ComparePreferredRegion,
                ComparePreferredLanguage,
                CompareProtocol,
                CompareMatchConfidence,
                CompareIndexerPriority,
                ComparePeersIfTorrent,
                CompareAgeIfUsenet
            };

            return comparers.Select(comparer => comparer(x, y)).FirstOrDefault(result => result != 0);
        }

        private static int CompareBy<TSubject, TValue>(TSubject left, TSubject right, Func<TSubject, TValue> funcValue)
            where TValue : IComparable<TValue>
        {
            return funcValue(left).CompareTo(funcValue(right));
        }

        private static int CompareByReverse<TSubject, TValue>(TSubject left, TSubject right, Func<TSubject, TValue> funcValue)
            where TValue : IComparable<TValue>
        {
            return CompareBy(left, right, funcValue) * -1;
        }

        private static int CompareAll(params int[] comparers)
        {
            return comparers.FirstOrDefault(result => result != 0);
        }

        private int CompareQuality(DownloadDecision x, DownloadDecision y)
        {
            var byQuality = CompareBy(x.RemoteGame, y.RemoteGame, remoteGame => remoteGame.PlatformRelease.QualityProfile.Value.GetIndex(remoteGame.Quality.Quality));

            if (_configService.DownloadPropersAndRepacks == ProperDownloadTypes.DoNotPrefer)
            {
                return byQuality;
            }

            return CompareAll(byQuality, CompareBy(x.RemoteGame, y.RemoteGame, remoteGame => remoteGame.Quality.Revision));
        }

        private static int CompareCustomFormatScore(DownloadDecision x, DownloadDecision y)
        {
            return CompareBy(x.RemoteGame, y.RemoteGame, remoteGame => remoteGame.CustomFormatScore);
        }

        // Earlier preferred regions win; a release covering none of them comes last.
        private static int ComparePreferredRegion(DownloadDecision x, DownloadDecision y)
        {
            return CompareByReverse(x.RemoteGame, y.RemoteGame, remoteGame =>
                Rank(remoteGame.PlatformRelease.PreferredRegions, remoteGame.ParsedRelease?.Regions));
        }

        private static int ComparePreferredLanguage(DownloadDecision x, DownloadDecision y)
        {
            return CompareByReverse(x.RemoteGame, y.RemoteGame, remoteGame =>
                Rank(remoteGame.PlatformRelease.PreferredLanguages, remoteGame.Languages));
        }

        private static int Rank<T>(List<T> preferred, List<T> values)
        {
            if (preferred == null || !preferred.Any())
            {
                return 0;
            }

            var index = preferred.FindIndex(p => values != null && values.Contains(p));

            return index < 0 ? preferred.Count : index;
        }

        private int CompareProtocol(DownloadDecision x, DownloadDecision y)
        {
            return CompareBy(x.RemoteGame, y.RemoteGame, remoteGame =>
            {
                var delayProfile = _delayProfileService.BestForTags(remoteGame.Tags);

                return remoteGame.Release.DownloadProtocol == delayProfile.PreferredProtocol;
            });
        }

        private static int CompareMatchConfidence(DownloadDecision x, DownloadDecision y)
        {
            return CompareBy(x.RemoteGame, y.RemoteGame, remoteGame => remoteGame.MatchConfidence);
        }

        private static int CompareIndexerPriority(DownloadDecision x, DownloadDecision y)
        {
            return CompareByReverse(x.RemoteGame.Release, y.RemoteGame.Release, release => release.IndexerPriority);
        }

        private static int ComparePeersIfTorrent(DownloadDecision x, DownloadDecision y)
        {
            // Different protocols are ordered by the preferred protocol, so only torrents are compared here.
            if (x.RemoteGame.Release.DownloadProtocol != DownloadProtocol.Torrent ||
                y.RemoteGame.Release.DownloadProtocol != DownloadProtocol.Torrent)
            {
                return 0;
            }

            return CompareAll(
                CompareBy(x.RemoteGame, y.RemoteGame, remoteGame =>
                {
                    var seeders = TorrentInfo.GetSeeders(remoteGame.Release);

                    return seeders.HasValue && seeders.Value > 0 ? Math.Round(Math.Log10(seeders.Value)) : 0;
                }),
                CompareBy(x.RemoteGame, y.RemoteGame, remoteGame =>
                {
                    var peers = TorrentInfo.GetPeers(remoteGame.Release);

                    return peers.HasValue && peers.Value > 0 ? Math.Round(Math.Log10(peers.Value)) : 0;
                }));
        }

        private static int CompareAgeIfUsenet(DownloadDecision x, DownloadDecision y)
        {
            if (x.RemoteGame.Release.DownloadProtocol != DownloadProtocol.Usenet ||
                y.RemoteGame.Release.DownloadProtocol != DownloadProtocol.Usenet)
            {
                return 0;
            }

            return CompareBy(x.RemoteGame, y.RemoteGame, remoteGame =>
            {
                var ageHours = remoteGame.Release.AgeHours;
                var age = remoteGame.Release.Age;

                if (ageHours < 1)
                {
                    return 1000;
                }

                if (ageHours <= 24)
                {
                    return 100;
                }

                if (age <= 7)
                {
                    return 10;
                }

                return Math.Round(Math.Log10(age)) * -1;
            });
        }
    }
}
