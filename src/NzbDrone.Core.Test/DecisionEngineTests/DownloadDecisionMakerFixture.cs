using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.CustomFormats;
using NzbDrone.Core.DecisionEngine;
using NzbDrone.Core.DecisionEngine.Specifications;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.IndexerSearch.Definitions;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Test.GamesTests.Components;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.DecisionEngineTests
{
    [TestFixture]
    public class DownloadDecisionMakerFixture : CoreTest<DownloadDecisionMaker>
    {
        private List<Game> _games;
        private List<PlatformRelease> _platformReleases;

        private Mock<IDownloadDecisionEngineSpecification> _pass1;
        private Mock<IDownloadDecisionEngineSpecification> _pass2;
        private Mock<IDownloadDecisionEngineSpecification> _fail1;
        private Mock<IDownloadDecisionEngineSpecification> _fail2;
        private Mock<IDownloadDecisionEngineSpecification> _failDelayed1;

        [SetUp]
        public void Setup()
        {
            Mocker.UseInMemoryComponents();
            Mocker.GetMock<IPlatformMappingRepository>().Setup(s => s.All()).Returns(new List<PlatformMapping>());

            var registry = Mocker.Resolve<PlatformRegistry>();
            Mocker.SetConstant<IPlatformRegistry>(registry);
            Mocker.SetConstant<IGameReleaseParser>(new GameReleaseParser(registry));
            Mocker.SetConstant<IGameReleaseMatcher>(new GameReleaseMatcher());

            Mocker.GetMock<ICustomFormatCalculationService>()
                  .Setup(s => s.ParseCustomFormat(It.IsAny<RemoteGame>(), It.IsAny<long>()))
                  .Returns(new List<CustomFormat>());

            Mocker.SetConstant<IRemoteGameBuilder>(Mocker.Resolve<RemoteGameBuilder>());

            _games = new List<Game>();
            _platformReleases = new List<PlatformRelease>();

            GivenGame(1, "Super Mario 64", "n64");
            GivenGame(2, "Final Fantasy VII", "psx", "pc");
            GivenGame(3, "Mario Paint", "snes");

            Mocker.GetMock<IGameService>()
                  .Setup(s => s.GetAllGames())
                  .Returns(_games);

            Mocker.GetMock<IGameService>()
                  .Setup(s => s.GetGame(It.IsAny<int>()))
                  .Returns<int>(id => _games.Single(g => g.Id == id));

            Mocker.GetMock<IPlatformReleaseService>()
                  .Setup(s => s.GetAll())
                  .Returns(_platformReleases);

            _pass1 = GivenSpec(DownloadSpecDecision.Accept());
            _pass2 = GivenSpec(DownloadSpecDecision.Accept());
            _fail1 = GivenSpec(DownloadSpecDecision.Reject(DownloadRejectionReason.Unknown, "fail1"));
            _fail2 = GivenSpec(DownloadSpecDecision.Reject(DownloadRejectionReason.Unknown, "fail2"));
            _failDelayed1 = GivenSpec(DownloadSpecDecision.Reject(DownloadRejectionReason.MinimumAgeDelay, "failDelayed1"));
            _failDelayed1.SetupGet(c => c.Priority).Returns(SpecificationPriority.Disk);
            _failDelayed1.SetupGet(c => c.Type).Returns(RejectionType.Temporary);

            GivenSpecifications(_pass1);
        }

        private void GivenGame(int id, string title, params string[] platforms)
        {
            _games.Add(new Game { Id = id, Title = title, CleanTitle = GameTitleNormalizer.Clean(title), GameType = GameType.MainGame });

            foreach (var platform in platforms)
            {
                _platformReleases.Add(new PlatformRelease
                {
                    Id = (id * 10) + _platformReleases.Count(r => r.GameId == id),
                    GameId = id,
                    PlatformId = platform
                });
            }
        }

        private static Mock<IDownloadDecisionEngineSpecification> GivenSpec(DownloadSpecDecision decision)
        {
            var mock = new Mock<IDownloadDecisionEngineSpecification>();
            mock.Setup(c => c.IsSatisfiedBy(It.IsAny<RemoteGame>(), It.IsAny<ReleaseDecisionInformation>())).Returns(decision);

            return mock;
        }

        private void GivenSpecifications(params Mock<IDownloadDecisionEngineSpecification>[] mocks)
        {
            Mocker.SetConstant<IEnumerable<IDownloadDecisionEngineSpecification>>(mocks.Select(c => c.Object));
        }

        private static List<ReleaseInfo> Reports(params string[] titles)
        {
            return titles.Select(t => new ReleaseInfo { Title = t, Indexer = "Test" }).ToList();
        }

        [Test]
        public void should_accept_and_map_a_matching_release()
        {
            var result = Subject.GetRssDecision(Reports("Super Mario 64 (USA) [N64]")).Single();

            result.Approved.Should().BeTrue();
            result.RemoteGame.Game.Id.Should().Be(1);
            result.RemoteGame.PlatformRelease.PlatformId.Should().Be("n64");
            result.RemoteGame.MatchOverridden.Should().BeFalse();
            result.RemoteGame.GameRequested.Should().BeFalse();
            result.RemoteGame.ReleaseSource.Should().Be(ReleaseSourceType.Rss);
        }

        [Test]
        public void should_call_all_specifications_of_the_same_priority()
        {
            GivenSpecifications(_pass1, _pass2, _fail1, _fail2);

            var result = Subject.GetRssDecision(Reports("Super Mario 64 (USA) [N64]")).Single();

            result.Rejections.Should().HaveCount(2);
            _pass1.Verify(c => c.IsSatisfiedBy(It.IsAny<RemoteGame>(), It.IsAny<ReleaseDecisionInformation>()), Times.Once());
            _pass2.Verify(c => c.IsSatisfiedBy(It.IsAny<RemoteGame>(), It.IsAny<ReleaseDecisionInformation>()), Times.Once());
            _fail1.Verify(c => c.IsSatisfiedBy(It.IsAny<RemoteGame>(), It.IsAny<ReleaseDecisionInformation>()), Times.Once());
            _fail2.Verify(c => c.IsSatisfiedBy(It.IsAny<RemoteGame>(), It.IsAny<ReleaseDecisionInformation>()), Times.Once());
        }

        [Test]
        public void should_not_call_lower_priority_specifications_if_higher_priority_failed()
        {
            GivenSpecifications(_fail1, _failDelayed1);

            Subject.GetRssDecision(Reports("Super Mario 64 (USA) [N64]")).Single().Approved.Should().BeFalse();

            _failDelayed1.Verify(c => c.IsSatisfiedBy(It.IsAny<RemoteGame>(), It.IsAny<ReleaseDecisionInformation>()), Times.Never());
        }

        [Test]
        public void should_call_lower_priority_specifications_if_higher_priority_passed()
        {
            GivenSpecifications(_pass1, _failDelayed1);

            var result = Subject.GetRssDecision(Reports("Super Mario 64 (USA) [N64]")).Single();

            result.TemporarilyRejected.Should().BeTrue();
            _failDelayed1.Verify(c => c.IsSatisfiedBy(It.IsAny<RemoteGame>(), It.IsAny<ReleaseDecisionInformation>()), Times.Once());
        }

        [Test]
        public void should_reject_an_ambiguous_match_without_evaluating_specifications()
        {
            var result = Subject.GetRssDecision(Reports("Final Fantasy VII (USA)")).Single();

            result.Approved.Should().BeFalse();
            result.Rejections.Single().Reason.Should().Be(DownloadRejectionReason.AmbiguousMatch);
            result.RemoteGame.PlatformRelease.Should().BeNull();

            _pass1.Verify(c => c.IsSatisfiedBy(It.IsAny<RemoteGame>(), It.IsAny<ReleaseDecisionInformation>()), Times.Never());
        }

        [Test]
        public void should_reject_an_unknown_game()
        {
            var result = Subject.GetRssDecision(Reports("Banjo-Kazooie (USA) [N64]")).Single();

            result.Approved.Should().BeFalse();
            result.Rejections.Single().Reason.Should().Be(DownloadRejectionReason.UnknownGame);
        }

        [Test]
        public void should_reject_a_soundtrack_titled_after_a_library_game()
        {
            // "Super Mario 64 OST" is not the title of a library game, so nothing is matched.
            var result = Subject.GetRssDecision(Reports("Super Mario 64 OST (N64) FLAC")).Single();

            result.Approved.Should().BeFalse();
            result.RemoteGame.PlatformRelease.Should().BeNull();
            result.RemoteGame.ParsedRelease.ContentType.Should().Be(GameReleaseContentType.Soundtrack);
            result.Rejections.Single().Reason.Should().Be(DownloadRejectionReason.UnknownGame);
        }

        [TestCase("Super Mario 64 (USA) (Soundtrack) [N64]")]
        [TestCase("Super Mario 64 (USA) (Manual) [Scans]")]
        public void should_reject_non_game_content_matching_a_library_game_as_not_game_content(string title)
        {
            var result = Subject.GetRssDecision(Reports(title)).Single();

            result.Approved.Should().BeFalse();
            result.Rejections.Single().Reason.Should().Be(DownloadRejectionReason.NotGameContent);
        }

        [Test]
        public void should_mark_release_found_by_search_for_the_platform_release_as_requested()
        {
            var criteria = new GameSearchCriteria
            {
                Game = _games[0],
                PlatformRelease = _platformReleases.Single(r => r.GameId == 1)
            };

            var result = Subject.GetSearchDecision(Reports("Super Mario 64 (USA) [N64]"), criteria).Single();

            result.Approved.Should().BeTrue();
            result.RemoteGame.GameRequested.Should().BeTrue();
            result.RemoteGame.ReleaseSource.Should().Be(ReleaseSourceType.Search);
        }

        [Test]
        public void should_use_searched_platform_when_indexer_category_matches_search_category()
        {
            var psx = _platformReleases.Single(r => r.GameId == 2 && r.PlatformId == "psx");

            var criteria = new GameSearchCriteria
            {
                Game = _games[1],
                PlatformRelease = psx,
                Categories = new List<int> { 99999 },
                InteractiveSearch = true
            };

            var report = new ReleaseInfo { Title = "Final Fantasy VII (USA)", Indexer = "Test", Categories = new List<int> { 99999 } };

            var result = Subject.GetSearchDecision(new List<ReleaseInfo> { report }, criteria).Single();

            result.Approved.Should().BeTrue();
            result.RemoteGame.PlatformRelease.Should().Be(psx);
            result.RemoteGame.ReleaseSource.Should().Be(ReleaseSourceType.InteractiveSearch);
        }

        [Test]
        public void should_reject_release_that_cannot_be_parsed()
        {
            var result = Subject.GetRssDecision(Reports("(USA)")).Single();

            result.Approved.Should().BeFalse();
        }

        [Test]
        public void should_return_an_error_decision_if_a_specification_throws()
        {
            var throwing = new Mock<IDownloadDecisionEngineSpecification>();
            throwing.Setup(c => c.IsSatisfiedBy(It.IsAny<RemoteGame>(), It.IsAny<ReleaseDecisionInformation>())).Throws(new System.InvalidOperationException("boom"));

            GivenSpecifications(throwing);

            var result = Subject.GetRssDecision(Reports("Super Mario 64 (USA) [N64]")).Single();

            result.Approved.Should().BeFalse();
            result.Rejections.Single().Reason.Should().Be(DownloadRejectionReason.DecisionError);

            ExceptionVerification.ExpectedErrors(1);
        }

        [Test]
        public void should_return_no_decisions_for_no_reports()
        {
            Subject.GetRssDecision(new List<ReleaseInfo>()).Should().BeEmpty();
        }

        [Test]
        public void should_mark_pushed_releases_as_release_push()
        {
            var result = Subject.GetRssDecision(Reports("Super Mario 64 (USA) [N64]"), true).Single();

            result.RemoteGame.ReleaseSource.Should().Be(ReleaseSourceType.ReleasePush);
        }

        [Test]
        public void override_should_build_remote_game_for_given_platform_release()
        {
            var pc = _platformReleases.Single(r => r.GameId == 2 && r.PlatformId == "pc");
            var report = new ReleaseInfo { Title = "FF7 Something Weird", Indexer = "Test" };

            var remoteGame = Subject.Override(report, pc, ReleaseSourceType.InteractiveSearch);

            remoteGame.PlatformRelease.Should().Be(pc);
            remoteGame.Game.Id.Should().Be(2);
            remoteGame.MatchOverridden.Should().BeTrue();
            remoteGame.MatchConfidence.Should().Be(100);
            remoteGame.DownloadAllowed.Should().BeTrue();
            remoteGame.ReleaseSource.Should().Be(ReleaseSourceType.InteractiveSearch);
            remoteGame.Release.Should().Be(report);
            remoteGame.Quality.Should().NotBeNull();
        }
    }
}
