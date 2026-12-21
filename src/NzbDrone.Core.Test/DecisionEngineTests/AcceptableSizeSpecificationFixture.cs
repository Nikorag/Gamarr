using System.Collections.Generic;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.DecisionEngine.Specifications;
using NzbDrone.Core.Games;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Profiles.Qualities;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.DecisionEngineTests
{
    [TestFixture]
    public class AcceptableSizeSpecificationFixture : CoreTest<AcceptableSizeSpecification>
    {
        private RemoteGame _remoteGame;
        private QualityProfile _profile;

        [SetUp]
        public void Setup()
        {
            _profile = new QualityProfile
            {
                Cutoff = Quality.NoIntro.Id,
                Items = new List<QualityProfileQualityItem>
                {
                    new QualityProfileQualityItem
                    {
                        Quality = Quality.NoIntro,
                        MinSize = 2,
                        MaxSize = 10
                    },
                    new QualityProfileQualityItem
                    {
                        Quality = Quality.Scene,
                        MinSize = 2,
                        MaxSize = null
                    },
                    new QualityProfileQualityItem
                    {
                        Name = "Other",
                        Items = new List<QualityProfileQualityItem>
                        {
                            new QualityProfileQualityItem
                            {
                                Quality = Quality.Tosec,
                                MinSize = 2,
                                MaxSize = 20,
                            },
                            new QualityProfileQualityItem
                            {
                                Quality = Quality.GoodTools,
                                MinSize = 2,
                                MaxSize = 20,
                            }
                        }
                    }
                }
            };

            _remoteGame = new RemoteGame
            {
                PlatformRelease = new PlatformRelease { Id = 1, PlatformId = "n64", QualityProfile = new LazyLoaded<QualityProfile>(_profile) },
                Release = new ReleaseInfo { Title = "Super Mario 64 (USA)" },
                Quality = new QualityModel(Quality.NoIntro)
            };
        }

        [TestCase(1, false)]
        [TestCase(2, true)]
        [TestCase(5, true)]
        [TestCase(10, true)]
        [TestCase(11, false)]
        public void should_respect_min_and_max_size(int sizeInMegaBytes, bool expected)
        {
            _remoteGame.Release.Size = sizeInMegaBytes.Megabytes();

            Subject.IsSatisfiedBy(_remoteGame, new()).Accepted.Should().Be(expected);
        }

        [Test]
        public void should_accept_unknown_size()
        {
            _remoteGame.Release.Size = 0;

            Subject.IsSatisfiedBy(_remoteGame, new()).Accepted.Should().BeTrue();
        }

        [Test]
        public void should_accept_any_size_above_min_when_max_is_unlimited()
        {
            _remoteGame.Quality = new QualityModel(Quality.Scene);
            _remoteGame.Release.Size = 50000.Megabytes();

            Subject.IsSatisfiedBy(_remoteGame, new()).Accepted.Should().BeTrue();
        }

        [TestCase(1, false)]
        [TestCase(15, true)]
        [TestCase(21, false)]
        public void should_use_sizes_of_quality_inside_a_group(int sizeInMegaBytes, bool expected)
        {
            _remoteGame.Quality = new QualityModel(Quality.GoodTools);
            _remoteGame.Release.Size = sizeInMegaBytes.Megabytes();

            Subject.IsSatisfiedBy(_remoteGame, new()).Accepted.Should().Be(expected);
        }
    }
}
