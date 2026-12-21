using System;
using System.Collections.Generic;
using System.Linq;
using FizzWare.NBuilder;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.DecisionEngine;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.Indexers;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Profiles.Delay;
using NzbDrone.Core.Profiles.Qualities;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.DecisionEngineTests
{
    [TestFixture]
    public class PrioritizeDownloadDecisionFixture : CoreTest<DownloadDecisionPriorizationService>
    {
        private PlatformRelease _platformRelease;

        [SetUp]
        public void Setup()
        {
            GivenPreferredDownloadProtocol(DownloadProtocol.Usenet);

            _platformRelease = Builder<PlatformRelease>.CreateNew()
                .With(e => e.QualityProfile = new QualityProfile
                {
                    Items = Qualities.QualityFixture.GetDefaultQualities()
                })
                .Build();
        }

        private RemoteGame GivenRemoteGame(QualityModel quality, Language language, int age = 0, long size = 0, DownloadProtocol downloadProtocol = DownloadProtocol.Usenet, int indexerPriority = 25)
        {
            var remoteGame = new RemoteGame();
            remoteGame.ParsedRelease = new ParsedGameRelease { Title = "Super Mario 64" };
            remoteGame.Quality = quality;
            remoteGame.Languages = new List<Language> { language };

            remoteGame.Release = new ReleaseInfo();
            remoteGame.Release.PublishDate = DateTime.Now.AddDays(-age);
            remoteGame.Release.Size = size;
            remoteGame.Release.DownloadProtocol = downloadProtocol;
            remoteGame.Release.IndexerPriority = indexerPriority;

            remoteGame.PlatformRelease = _platformRelease;

            return remoteGame;
        }

        private void GivenPreferredDownloadProtocol(DownloadProtocol downloadProtocol)
        {
            Mocker.GetMock<IDelayProfileService>()
                  .Setup(s => s.BestForTags(It.IsAny<HashSet<int>>()))
                  .Returns(new DelayProfile
                  {
                      PreferredProtocol = downloadProtocol
                  });
        }

        [Test]
        public void should_put_reals_before_non_reals()
        {
            var remoteGame1 = GivenRemoteGame(new QualityModel(Quality.HDTV720p, new Revision(version: 1, real: 0)), Language.English);
            var remoteGame2 = GivenRemoteGame(new QualityModel(Quality.HDTV720p, new Revision(version: 1, real: 1)), Language.English);

            var decisions = new List<DownloadDecision>();
            decisions.Add(new DownloadDecision(remoteGame1));
            decisions.Add(new DownloadDecision(remoteGame2));

            var qualifiedReports = Subject.PrioritizeDecisions(decisions);
            qualifiedReports.First().RemoteGame.Quality.Revision.Real.Should().Be(1);
        }

        [Test]
        public void should_put_propers_before_non_propers()
        {
            var remoteGame1 = GivenRemoteGame(new QualityModel(Quality.HDTV720p, new Revision(version: 1)), Language.English);
            var remoteGame2 = GivenRemoteGame(new QualityModel(Quality.HDTV720p, new Revision(version: 2)), Language.English);

            var decisions = new List<DownloadDecision>();
            decisions.Add(new DownloadDecision(remoteGame1));
            decisions.Add(new DownloadDecision(remoteGame2));

            var qualifiedReports = Subject.PrioritizeDecisions(decisions);
            qualifiedReports.First().RemoteGame.Quality.Revision.Version.Should().Be(2);
        }

        [Test]
        public void should_put_higher_quality_before_lower()
        {
            var remoteGame1 = GivenRemoteGame(new QualityModel(Quality.SDTV), Language.English);
            var remoteGame2 = GivenRemoteGame(new QualityModel(Quality.HDTV720p), Language.English);

            var decisions = new List<DownloadDecision>();
            decisions.Add(new DownloadDecision(remoteGame1));
            decisions.Add(new DownloadDecision(remoteGame2));

            var qualifiedReports = Subject.PrioritizeDecisions(decisions);
            qualifiedReports.First().RemoteGame.Quality.Quality.Should().Be(Quality.HDTV720p);
        }

        [Test]
        public void should_order_by_youngest()
        {
            var remoteGame1 = GivenRemoteGame(new QualityModel(Quality.HDTV720p), Language.English, age: 10);
            var remoteGame2 = GivenRemoteGame(new QualityModel(Quality.HDTV720p), Language.English, age: 5);

            var decisions = new List<DownloadDecision>();
            decisions.Add(new DownloadDecision(remoteGame1));
            decisions.Add(new DownloadDecision(remoteGame2));

            var qualifiedReports = Subject.PrioritizeDecisions(decisions);
            qualifiedReports.First().RemoteGame.Should().Be(remoteGame2);
        }

        [Test]
        public void should_put_usenet_above_torrent_when_usenet_is_preferred()
        {
            GivenPreferredDownloadProtocol(DownloadProtocol.Usenet);

            var remoteGame1 = GivenRemoteGame(new QualityModel(Quality.HDTV720p), Language.English, downloadProtocol: DownloadProtocol.Torrent);
            var remoteGame2 = GivenRemoteGame(new QualityModel(Quality.HDTV720p), Language.English, downloadProtocol: DownloadProtocol.Usenet);

            var decisions = new List<DownloadDecision>();
            decisions.Add(new DownloadDecision(remoteGame1));
            decisions.Add(new DownloadDecision(remoteGame2));

            var qualifiedReports = Subject.PrioritizeDecisions(decisions);
            qualifiedReports.First().RemoteGame.Release.DownloadProtocol.Should().Be(DownloadProtocol.Usenet);
        }

        [Test]
        public void should_put_torrent_above_usenet_when_torrent_is_preferred()
        {
            GivenPreferredDownloadProtocol(DownloadProtocol.Torrent);

            var remoteGame1 = GivenRemoteGame(new QualityModel(Quality.HDTV720p), Language.English, downloadProtocol: DownloadProtocol.Torrent);
            var remoteGame2 = GivenRemoteGame(new QualityModel(Quality.HDTV720p), Language.English, downloadProtocol: DownloadProtocol.Usenet);

            var decisions = new List<DownloadDecision>();
            decisions.Add(new DownloadDecision(remoteGame1));
            decisions.Add(new DownloadDecision(remoteGame2));

            var qualifiedReports = Subject.PrioritizeDecisions(decisions);
            qualifiedReports.First().RemoteGame.Release.DownloadProtocol.Should().Be(DownloadProtocol.Torrent);
        }

        [Test]
        public void should_prefer_releases_with_more_seeders()
        {
            var remoteGame1 = GivenRemoteGame(new QualityModel(Quality.HDTV720p), Language.English);
            var remoteGame2 = GivenRemoteGame(new QualityModel(Quality.HDTV720p), Language.English);

            var torrentInfo1 = new TorrentInfo();
            torrentInfo1.PublishDate = DateTime.Now;
            torrentInfo1.Size = 0;
            torrentInfo1.DownloadProtocol = DownloadProtocol.Torrent;
            torrentInfo1.Seeders = 10;

            var torrentInfo2 = torrentInfo1.JsonClone();
            torrentInfo2.Seeders = 100;

            remoteGame1.Release = torrentInfo1;
            remoteGame2.Release = torrentInfo2;

            var decisions = new List<DownloadDecision>();
            decisions.Add(new DownloadDecision(remoteGame1));
            decisions.Add(new DownloadDecision(remoteGame2));

            var qualifiedReports = Subject.PrioritizeDecisions(decisions);
            ((TorrentInfo)qualifiedReports.First().RemoteGame.Release).Seeders.Should().Be(torrentInfo2.Seeders);
        }

        [Test]
        public void should_prefer_releases_with_more_peers_given_equal_number_of_seeds()
        {
            var remoteGame1 = GivenRemoteGame(new QualityModel(Quality.HDTV720p), Language.English);
            var remoteGame2 = GivenRemoteGame(new QualityModel(Quality.HDTV720p), Language.English);

            var torrentInfo1 = new TorrentInfo();
            torrentInfo1.PublishDate = DateTime.Now;
            torrentInfo1.Size = 0;
            torrentInfo1.DownloadProtocol = DownloadProtocol.Torrent;
            torrentInfo1.Seeders = 10;
            torrentInfo1.Peers = 10;

            var torrentInfo2 = torrentInfo1.JsonClone();
            torrentInfo2.Peers = 100;

            remoteGame1.Release = torrentInfo1;
            remoteGame2.Release = torrentInfo2;

            var decisions = new List<DownloadDecision>();
            decisions.Add(new DownloadDecision(remoteGame1));
            decisions.Add(new DownloadDecision(remoteGame2));

            var qualifiedReports = Subject.PrioritizeDecisions(decisions);
            ((TorrentInfo)qualifiedReports.First().RemoteGame.Release).Peers.Should().Be(torrentInfo2.Peers);
        }

        [Test]
        public void should_prefer_releases_with_more_peers_no_seeds()
        {
            var remoteGame1 = GivenRemoteGame(new QualityModel(Quality.HDTV720p), Language.English);
            var remoteGame2 = GivenRemoteGame(new QualityModel(Quality.HDTV720p), Language.English);

            var torrentInfo1 = new TorrentInfo();
            torrentInfo1.PublishDate = DateTime.Now;
            torrentInfo1.Size = 0;
            torrentInfo1.DownloadProtocol = DownloadProtocol.Torrent;
            torrentInfo1.Seeders = 0;
            torrentInfo1.Peers = 10;

            var torrentInfo2 = torrentInfo1.JsonClone();
            torrentInfo2.Seeders = 0;
            torrentInfo2.Peers = 100;

            remoteGame1.Release = torrentInfo1;
            remoteGame2.Release = torrentInfo2;

            var decisions = new List<DownloadDecision>();
            decisions.Add(new DownloadDecision(remoteGame1));
            decisions.Add(new DownloadDecision(remoteGame2));

            var qualifiedReports = Subject.PrioritizeDecisions(decisions);
            ((TorrentInfo)qualifiedReports.First().RemoteGame.Release).Peers.Should().Be(torrentInfo2.Peers);
        }

        [Test]
        public void should_prefer_first_release_if_peers_and_size_are_too_similar()
        {
            var remoteGame1 = GivenRemoteGame(new QualityModel(Quality.HDTV720p), Language.English);
            var remoteGame2 = GivenRemoteGame(new QualityModel(Quality.HDTV720p), Language.English);

            var torrentInfo1 = new TorrentInfo();
            torrentInfo1.PublishDate = DateTime.Now;
            torrentInfo1.DownloadProtocol = DownloadProtocol.Torrent;
            torrentInfo1.Seeders = 1000;
            torrentInfo1.Peers = 10;
            torrentInfo1.Size = 200.Megabytes();

            var torrentInfo2 = torrentInfo1.JsonClone();
            torrentInfo2.Seeders = 1100;
            torrentInfo2.Peers = 10;
            torrentInfo1.Size = 250.Megabytes();

            remoteGame1.Release = torrentInfo1;
            remoteGame2.Release = torrentInfo2;

            var decisions = new List<DownloadDecision>();
            decisions.Add(new DownloadDecision(remoteGame1));
            decisions.Add(new DownloadDecision(remoteGame2));

            var qualifiedReports = Subject.PrioritizeDecisions(decisions);
            ((TorrentInfo)qualifiedReports.First().RemoteGame.Release).Should().Be(torrentInfo1);
        }

        [Test]
        public void should_prefer_first_release_if_age_and_size_are_too_similar()
        {
            var remoteGame1 = GivenRemoteGame(new QualityModel(Quality.HDTV720p), Language.English);
            var remoteGame2 = GivenRemoteGame(new QualityModel(Quality.HDTV720p), Language.English);

            remoteGame1.Release.PublishDate = DateTime.UtcNow.AddDays(-100);
            remoteGame1.Release.Size = 200.Megabytes();

            remoteGame2.Release.PublishDate = DateTime.UtcNow.AddDays(-150);
            remoteGame2.Release.Size = 250.Megabytes();

            var decisions = new List<DownloadDecision>();
            decisions.Add(new DownloadDecision(remoteGame1));
            decisions.Add(new DownloadDecision(remoteGame2));

            var qualifiedReports = Subject.PrioritizeDecisions(decisions);
            qualifiedReports.First().RemoteGame.Release.Should().Be(remoteGame1.Release);
        }

        [Test]
        public void should_prefer_quality_over_the_number_of_peers()
        {
            var remoteGame1 = GivenRemoteGame(new QualityModel(Quality.Bluray1080p), Language.English);
            var remoteGame2 = GivenRemoteGame(new QualityModel(Quality.SDTV), Language.English);

            var torrentInfo1 = new TorrentInfo();
            torrentInfo1.PublishDate = DateTime.Now;
            torrentInfo1.DownloadProtocol = DownloadProtocol.Torrent;
            torrentInfo1.Seeders = 100;
            torrentInfo1.Peers = 10;
            torrentInfo1.Size = 200.Megabytes();

            var torrentInfo2 = torrentInfo1.JsonClone();
            torrentInfo2.Seeders = 1100;
            torrentInfo2.Peers = 10;
            torrentInfo1.Size = 250.Megabytes();

            remoteGame1.Release = torrentInfo1;
            remoteGame2.Release = torrentInfo2;

            var decisions = new List<DownloadDecision>();
            decisions.Add(new DownloadDecision(remoteGame1));
            decisions.Add(new DownloadDecision(remoteGame2));

            var qualifiedReports = Subject.PrioritizeDecisions(decisions);
            ((TorrentInfo)qualifiedReports.First().RemoteGame.Release).Should().Be(torrentInfo1);
        }

        [Test]
        public void should_put_higher_quality_before_lower_always()
        {
            var remoteGame1 = GivenRemoteGame(new QualityModel(Quality.SDTV), Language.French);
            var remoteGame2 = GivenRemoteGame(new QualityModel(Quality.HDTV720p), Language.German);

            var decisions = new List<DownloadDecision>();
            decisions.Add(new DownloadDecision(remoteGame1));
            decisions.Add(new DownloadDecision(remoteGame2));

            var qualifiedReports = Subject.PrioritizeDecisions(decisions);
            qualifiedReports.First().RemoteGame.Quality.Quality.Should().Be(Quality.HDTV720p);
        }

        [Test]
        public void should_prefer_higher_score_over_lower_score()
        {
            var remoteGame1 = GivenRemoteGame(new QualityModel(Quality.WEBDL1080p), Language.English);
            var remoteGame2 = GivenRemoteGame(new QualityModel(Quality.WEBDL1080p), Language.English);

            remoteGame1.CustomFormatScore = 10;
            remoteGame2.CustomFormatScore = 0;

            var decisions = new List<DownloadDecision>();
            decisions.Add(new DownloadDecision(remoteGame1));
            decisions.Add(new DownloadDecision(remoteGame2));

            var qualifiedReports = Subject.PrioritizeDecisions(decisions);
            qualifiedReports.First().RemoteGame.CustomFormatScore.Should().Be(10);
        }

        [Test]
        public void should_prefer_proper_over_score_when_download_propers_is_prefer_and_upgrade()
        {
            Mocker.GetMock<IConfigService>()
                  .Setup(s => s.DownloadPropersAndRepacks)
                  .Returns(ProperDownloadTypes.PreferAndUpgrade);

            var remoteGame1 = GivenRemoteGame(new QualityModel(Quality.WEBDL1080p, new Revision(1)), Language.English);
            var remoteGame2 = GivenRemoteGame(new QualityModel(Quality.WEBDL1080p, new Revision(2)), Language.English);

            remoteGame1.CustomFormatScore = 10;
            remoteGame2.CustomFormatScore = 0;

            var decisions = new List<DownloadDecision>();
            decisions.Add(new DownloadDecision(remoteGame1));
            decisions.Add(new DownloadDecision(remoteGame2));

            var qualifiedReports = Subject.PrioritizeDecisions(decisions);
            qualifiedReports.First().RemoteGame.Quality.Revision.Version.Should().Be(2);
        }

        [Test]
        public void should_prefer_proper_over_score_when_download_propers_is_do_not_upgrade()
        {
            Mocker.GetMock<IConfigService>()
                  .Setup(s => s.DownloadPropersAndRepacks)
                  .Returns(ProperDownloadTypes.DoNotUpgrade);

            var remoteGame1 = GivenRemoteGame(new QualityModel(Quality.WEBDL1080p, new Revision(1)), Language.English);
            var remoteGame2 = GivenRemoteGame(new QualityModel(Quality.WEBDL1080p, new Revision(2)), Language.English);

            remoteGame1.CustomFormatScore = 10;
            remoteGame2.CustomFormatScore = 0;

            var decisions = new List<DownloadDecision>();
            decisions.Add(new DownloadDecision(remoteGame1));
            decisions.Add(new DownloadDecision(remoteGame2));

            var qualifiedReports = Subject.PrioritizeDecisions(decisions);
            qualifiedReports.First().RemoteGame.Quality.Revision.Version.Should().Be(2);
        }

        [Test]
        public void should_prefer_score_over_proper_when_download_propers_is_do_not_prefer()
        {
            Mocker.GetMock<IConfigService>()
                  .Setup(s => s.DownloadPropersAndRepacks)
                  .Returns(ProperDownloadTypes.DoNotPrefer);

            var remoteGame1 = GivenRemoteGame(new QualityModel(Quality.WEBDL1080p, new Revision(1)), Language.English);
            var remoteGame2 = GivenRemoteGame(new QualityModel(Quality.WEBDL1080p, new Revision(2)), Language.English);

            remoteGame1.CustomFormatScore = 10;
            remoteGame2.CustomFormatScore = 0;

            var decisions = new List<DownloadDecision>();
            decisions.Add(new DownloadDecision(remoteGame1));
            decisions.Add(new DownloadDecision(remoteGame2));

            var qualifiedReports = Subject.PrioritizeDecisions(decisions);
            qualifiedReports.First().RemoteGame.Quality.Quality.Should().Be(Quality.WEBDL1080p);
            qualifiedReports.First().RemoteGame.Quality.Revision.Version.Should().Be(1);
            qualifiedReports.First().RemoteGame.CustomFormatScore.Should().Be(10);
        }

        [Test]
        public void should_prefer_score_over_real_when_download_propers_is_do_not_prefer()
        {
            Mocker.GetMock<IConfigService>()
                  .Setup(s => s.DownloadPropersAndRepacks)
                  .Returns(ProperDownloadTypes.DoNotPrefer);

            var remoteGame1 = GivenRemoteGame(new QualityModel(Quality.WEBDL1080p, new Revision(1, 0)), Language.English);
            var remoteGame2 = GivenRemoteGame(new QualityModel(Quality.WEBDL1080p, new Revision(1, 1)), Language.English);

            remoteGame1.CustomFormatScore = 10;
            remoteGame2.CustomFormatScore = 0;

            var decisions = new List<DownloadDecision>();
            decisions.Add(new DownloadDecision(remoteGame1));
            decisions.Add(new DownloadDecision(remoteGame2));

            var qualifiedReports = Subject.PrioritizeDecisions(decisions);
            qualifiedReports.First().RemoteGame.Quality.Quality.Should().Be(Quality.WEBDL1080p);
            qualifiedReports.First().RemoteGame.Quality.Revision.Version.Should().Be(1);
            qualifiedReports.First().RemoteGame.Quality.Revision.Real.Should().Be(0);
            qualifiedReports.First().RemoteGame.CustomFormatScore.Should().Be(10);
        }

        [Test]
        public void sort_download_decisions_based_on_indexer_priority()
        {
            var remoteGame1 = GivenRemoteGame(new QualityModel(Quality.WEBDL1080p, new Revision(1)), Language.English, indexerPriority: 25);
            var remoteGame2 = GivenRemoteGame(new QualityModel(Quality.WEBDL1080p, new Revision(1)), Language.English, indexerPriority: 50);
            var remoteGame3 = GivenRemoteGame(new QualityModel(Quality.WEBDL1080p, new Revision(1)), Language.English, indexerPriority: 1);

            var decisions = new List<DownloadDecision>();
            decisions.AddRange(new[] { new DownloadDecision(remoteGame1), new DownloadDecision(remoteGame2), new DownloadDecision(remoteGame3) });

            var qualifiedReports = Subject.PrioritizeDecisions(decisions);
            qualifiedReports.First().RemoteGame.Should().Be(remoteGame3);
            qualifiedReports.Skip(1).First().RemoteGame.Should().Be(remoteGame1);
            qualifiedReports.Last().RemoteGame.Should().Be(remoteGame2);
        }

        [Test]
        public void ensure_download_decisions_indexer_priority_is_not_perfered_over_quality()
        {
            var remoteGame1 = GivenRemoteGame(new QualityModel(Quality.HDTV720p, new Revision(1)), Language.English, indexerPriority: 25);
            var remoteGame2 = GivenRemoteGame(new QualityModel(Quality.WEBDL1080p, new Revision(1)), Language.English, indexerPriority: 50);
            var remoteGame3 = GivenRemoteGame(new QualityModel(Quality.SDTV, new Revision(1)), Language.English, indexerPriority: 1);
            var remoteGame4 = GivenRemoteGame(new QualityModel(Quality.WEBDL1080p, new Revision(1)), Language.English, indexerPriority: 25);

            var decisions = new List<DownloadDecision>();
            decisions.AddRange(new[] { new DownloadDecision(remoteGame1), new DownloadDecision(remoteGame2), new DownloadDecision(remoteGame3), new DownloadDecision(remoteGame4) });

            var qualifiedReports = Subject.PrioritizeDecisions(decisions);
            qualifiedReports.First().RemoteGame.Should().Be(remoteGame4);
            qualifiedReports.Skip(1).First().RemoteGame.Should().Be(remoteGame2);
            qualifiedReports.Skip(2).First().RemoteGame.Should().Be(remoteGame1);
            qualifiedReports.Last().RemoteGame.Should().Be(remoteGame3);
        }
    }
}
