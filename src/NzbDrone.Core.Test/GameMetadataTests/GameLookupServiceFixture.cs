using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Cache;
using NzbDrone.Core.GameMetadata;
using NzbDrone.Core.Games;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.GameMetadataTests
{
    [TestFixture]
    public class GameLookupServiceFixture : CoreTest<GameLookupService>
    {
        private Mock<IGameMetadataSource> _primary;
        private Mock<IGameMetadataSource> _secondary;

        [SetUp]
        public void Setup()
        {
            Mocker.GetMock<IPlatformMappingRepository>().Setup(s => s.All()).Returns(new List<PlatformMapping>());
            Mocker.SetConstant<IPlatformRegistry>(Mocker.Resolve<PlatformRegistry>());
            Mocker.SetConstant<ICacheManager>(new CacheManager());

            _primary = GivenSource(1, "igdb");
            _secondary = GivenSource(2, "thegamesdb");

            Mocker.GetMock<IGameMetadataSourceFactory>()
                  .Setup(s => s.SearchEnabled())
                  .Returns(new List<IGameMetadataSource> { _primary.Object, _secondary.Object });
        }

        private static Mock<IGameMetadataSource> GivenSource(int id, string key)
        {
            var source = new Mock<IGameMetadataSource>();
            source.SetupGet(s => s.SourceKey).Returns(key);
            source.SetupGet(s => s.Definition).Returns(new GameMetadataSourceDefinition { Id = id, Name = key });

            return source;
        }

        private static GameMetadataResult Result(string id, string title, params string[] sourcePlatformIds)
        {
            return new GameMetadataResult
            {
                SourceId = id,
                Title = title,
                Platforms = sourcePlatformIds.Select(p => new GameMetadataPlatform { SourcePlatformId = p }).ToList()
            };
        }

        [Test]
        public void should_map_source_platforms_to_gamarr_platforms()
        {
            _primary.Setup(s => s.Search(It.IsAny<GameSearchRequest>()))
                    .Returns(new List<GameMetadataResult> { Result("1074", "Super Mario 64", "4", "9999") });

            var result = Subject.Search("Super Mario 64").Single();

            result.Source.Should().Be("igdb");
            result.Platforms.Select(p => p.PlatformId).Should().Equal("n64", null);
        }

        [Test]
        public void should_fail_over_to_next_source_when_unavailable()
        {
            _primary.Setup(s => s.Search(It.IsAny<GameSearchRequest>()))
                    .Throws(new GameMetadataSourceUnavailableException("igdb", "HTTP 503"));
            _secondary.Setup(s => s.Search(It.IsAny<GameSearchRequest>()))
                      .Returns(new List<GameMetadataResult> { Result("1", "Super Mario 64", "3") });

            var result = Subject.Search("Super Mario 64").Single();

            result.Source.Should().Be("thegamesdb");
            result.Platforms.Single().PlatformId.Should().Be("n64");
            ExceptionVerification.ExpectedWarns(1);
        }

        [Test]
        public void should_throw_when_every_source_fails()
        {
            _primary.Setup(s => s.Search(It.IsAny<GameSearchRequest>())).Throws(new GameMetadataSourceUnavailableException("igdb", "down"));
            _secondary.Setup(s => s.Search(It.IsAny<GameSearchRequest>())).Throws(new GameMetadataSourceUnavailableException("thegamesdb", "down"));

            Assert.Throws<GameMetadataException>(() => Subject.Search("Super Mario 64"));
            ExceptionVerification.ExpectedWarns(2);
        }

        [Test]
        public void should_throw_when_no_source_is_configured()
        {
            Mocker.GetMock<IGameMetadataSourceFactory>().Setup(s => s.SearchEnabled()).Returns(new List<IGameMetadataSource>());

            Assert.Throws<GameMetadataException>(() => Subject.Search("Super Mario 64"));
        }

        [Test]
        public void should_also_search_without_platform_hint_and_filter_by_platform()
        {
            _primary.Setup(s => s.Search(It.Is<GameSearchRequest>(r => r.Term == "mario kart n64")))
                    .Returns(new List<GameMetadataResult>());
            _primary.Setup(s => s.Search(It.Is<GameSearchRequest>(r => r.Term == "mario kart" && r.PlatformId == "n64")))
                    .Returns(new List<GameMetadataResult>
                    {
                        Result("2", "Mario Kart 8", "130"),
                        Result("3", "Mario Kart 64", "4")
                    });

            var results = Subject.Search("mario kart n64");

            results.Select(r => r.Title).Should().Equal("Mario Kart 64");
        }

        [Test]
        public void should_rank_exact_title_match_first()
        {
            _primary.Setup(s => s.Search(It.IsAny<GameSearchRequest>()))
                    .Returns(new List<GameMetadataResult>
                    {
                        Result("1", "Super Mario 64 DS", "20"),
                        Result("2", "Super Mario 64", "4")
                    });

            Subject.Search("super mario 64").First().Title.Should().Be("Super Mario 64");
        }

        [Test]
        public void should_rank_alternative_title_match()
        {
            var result = Result("2", "Final Fantasy III", "19");
            result.AlternativeTitles.Add(new GameAlternativeTitle { Title = "Final Fantasy VI" });

            _primary.Setup(s => s.Search(It.IsAny<GameSearchRequest>()))
                    .Returns(new List<GameMetadataResult> { Result("1", "Final Fantasy VI Advance", "24"), result });

            Subject.Search("Final Fantasy VI").First().SourceId.Should().Be("2");
        }

        [Test]
        public void should_cache_search_results()
        {
            _primary.Setup(s => s.Search(It.IsAny<GameSearchRequest>()))
                    .Returns(new List<GameMetadataResult> { Result("1074", "Super Mario 64", "4") });

            Subject.Search("Super Mario 64");
            Subject.Search("super mario 64");

            _primary.Verify(s => s.Search(It.IsAny<GameSearchRequest>()), Times.Once());
        }

        [Test]
        public void should_look_up_by_id()
        {
            Mocker.GetMock<IGameMetadataSourceFactory>().Setup(s => s.RefreshEnabled()).Returns(new List<IGameMetadataSource> { _primary.Object });
            _primary.Setup(s => s.GetGame("1074")).Returns(Result("1074", "Super Mario 64", "4"));

            Subject.Search("igdb:1074").Single().Title.Should().Be("Super Mario 64");
            _primary.Verify(s => s.Search(It.IsAny<GameSearchRequest>()), Times.Never());
        }
    }
}
