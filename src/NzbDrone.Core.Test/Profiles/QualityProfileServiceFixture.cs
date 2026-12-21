using System.Collections.Generic;
using System.Linq;
using FizzWare.NBuilder;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.CustomFormats;
using NzbDrone.Core.Games;
using NzbDrone.Core.ImportLists;
using NzbDrone.Core.Lifecycle;
using NzbDrone.Core.Profiles.Qualities;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.Test.Profiles
{
    [TestFixture]
    public class QualityProfileServiceFixture : CoreTest<QualityProfileService>
    {
        [SetUp]
        public void Setup()
        {
            Mocker.GetMock<IImportListFactory>()
                  .Setup(s => s.All())
                  .Returns(new List<ImportListDefinition>());

            Mocker.GetMock<IPlatformReleaseService>().Setup(s => s.GetAll()).Returns(new List<PlatformRelease>());
            Mocker.GetMock<ICustomFormatService>().Setup(s => s.All()).Returns(new List<CustomFormat>());
        }

        [Test]
        public void init_should_add_game_custom_formats_and_presets()
        {
            var formats = new List<CustomFormat>();

            Mocker.GetMock<ICustomFormatService>().Setup(s => s.All()).Returns(() => formats);
            Mocker.GetMock<ICustomFormatService>().Setup(s => s.Insert(It.IsAny<CustomFormat>())).Callback<CustomFormat>(f => formats.Add(f)).Returns<CustomFormat>(f => f);

            var inserted = new List<QualityProfile>();
            Mocker.GetMock<IQualityProfileRepository>().Setup(s => s.Insert(It.IsAny<QualityProfile>())).Callback<QualityProfile>(p => inserted.Add(p)).Returns<QualityProfile>(p => p);

            Subject.Handle(new ApplicationStartedEvent());

            formats.Select(f => f.Name).Should().Contain(GameProfilePresets.Hack).And.HaveCount(GameProfilePresets.DefaultCustomFormats().Count);
            inserted.Select(p => p.Name).Should().Equal("Retro Standard", "Complete Collector");

            var retro = inserted.First();
            retro.FormatItems.Single(f => f.Format.Name == GameProfilePresets.Hack).Score.Should().Be(-10000);
            retro.FormatItems.Single(f => f.Format.Name == GameProfilePresets.CompressedImage).Score.Should().Be(10);
            retro.Items.Single(i => i.Quality == Quality.Unverified).Allowed.Should().BeTrue();
            retro.Items.Single(i => i.Quality == Quality.BadDump).Allowed.Should().BeFalse();

            var collector = inserted.Last();
            collector.Items.Single(i => i.Quality == Quality.Unverified).Allowed.Should().BeFalse();
            collector.Items.Single(i => i.Name == "Verified Dump").Allowed.Should().BeTrue();
            collector.Cutoff.Should().Be(collector.Items.Single(i => i.Name == "Verified Dump").Id);
        }

        [Test]

        // Presets are added only on a new install. We don't want to keep adding them back if a user deleted them on purpose.
        public void init_should_skip_if_a_profile_already_allows_rom_qualities()
        {
            var profile = Subject.GetDefaultProfile("Mine", Quality.NoIntro, Quality.NoIntro);

            Mocker.GetMock<IQualityProfileRepository>().Setup(s => s.All()).Returns(new List<QualityProfile> { profile });

            Subject.Handle(new ApplicationStartedEvent());

            Mocker.GetMock<IQualityProfileRepository>().Verify(v => v.Insert(It.IsAny<QualityProfile>()), Times.Never());
            Mocker.GetMock<IQualityProfileRepository>().Verify(v => v.Update(It.IsAny<QualityProfile>()), Times.Never());
        }

        [Test]
        public void init_should_convert_tv_profiles_to_rom_qualities_keeping_their_id()
        {
            Mocker.GetMock<ICustomFormatService>().Setup(s => s.All()).Returns(new List<CustomFormat>());

            var legacy = Subject.GetDefaultProfile("Any", Quality.HDTV720p, Quality.HDTV720p);
            legacy.Id = 1;

            var unused = Subject.GetDefaultProfile("HD-1080p", Quality.HDTV1080p, Quality.HDTV1080p);
            unused.Id = 2;

            Mocker.GetMock<IQualityProfileRepository>().Setup(s => s.All()).Returns(new List<QualityProfile> { legacy, unused });
            Mocker.GetMock<IPlatformReleaseService>().Setup(s => s.GetAll()).Returns(new List<PlatformRelease> { new() { Id = 1, QualityProfileId = 1 } });

            Subject.Handle(new ApplicationStartedEvent());

            Mocker.GetMock<IQualityProfileRepository>().Verify(v => v.Delete(2), Times.Once());
            Mocker.GetMock<IQualityProfileRepository>().Verify(v => v.Delete(1), Times.Never());

            Mocker.GetMock<IQualityProfileRepository>().Verify(v => v.Update(It.Is<QualityProfile>(p => IsConvertedAny(p))), Times.Once());
        }

        private static bool IsConvertedAny(QualityProfile profile)
        {
            return profile.Id == 1 && profile.Name == "Any" &&
                   profile.Items.Single(i => i.Quality == Quality.Unverified).Allowed &&
                   !profile.Items.Single(i => i.Quality == Quality.HDTV720p).Allowed;
        }

        [Test]
        public void should_not_be_able_to_delete_profile_if_assigned_to_a_platform_release()
        {
            var profile = Builder<QualityProfile>.CreateNew().With(p => p.Id = 2).Build();

            Mocker.GetMock<IQualityProfileRepository>().Setup(s => s.Get(2)).Returns(profile);
            Mocker.GetMock<ISeriesService>().Setup(s => s.GetAllSeries()).Returns(new List<Series>());
            Mocker.GetMock<IPlatformReleaseService>().Setup(s => s.GetAll()).Returns(new List<PlatformRelease> { new() { Id = 1, QualityProfileId = 2 } });

            Assert.Throws<QualityProfileInUseException>(() => Subject.Delete(2));

            Mocker.GetMock<IQualityProfileRepository>().Verify(c => c.Delete(It.IsAny<int>()), Times.Never());
        }

        [Test]
        public void should_not_be_able_to_delete_profile_if_assigned_to_series()
        {
            var profile = Builder<QualityProfile>.CreateNew()
                                          .With(p => p.Id = 2)
                                          .Build();

            var seriesList = Builder<Series>.CreateListOfSize(3)
                                            .Random(1)
                                            .With(c => c.QualityProfileId = profile.Id)
                                            .Build().ToList();

            Mocker.GetMock<ISeriesService>().Setup(c => c.GetAllSeries()).Returns(seriesList);
            Mocker.GetMock<IQualityProfileRepository>().Setup(c => c.Get(profile.Id)).Returns(profile);

            Assert.Throws<QualityProfileInUseException>(() => Subject.Delete(profile.Id));

            Mocker.GetMock<IQualityProfileRepository>().Verify(c => c.Delete(It.IsAny<int>()), Times.Never());
        }

        [Test]
        public void should_delete_profile_if_not_assigned_to_series()
        {
            var seriesList = Builder<Series>.CreateListOfSize(3)
                                            .All()
                                            .With(c => c.QualityProfileId = 2)
                                            .Build().ToList();

            Mocker.GetMock<ISeriesService>().Setup(c => c.GetAllSeries()).Returns(seriesList);

            Subject.Delete(1);

            Mocker.GetMock<IQualityProfileRepository>().Verify(c => c.Delete(1), Times.Once());
        }

        [Test]
        public void should_not_be_able_to_delete_profile_if_assigned_to_import_list()
        {
            var profile = Builder<QualityProfile>.CreateNew()
                                                 .With(p => p.Id = 1)
                                                 .Build();

            var seriesList = Builder<Series>.CreateListOfSize(3)
                                            .All()
                                            .With(c => c.QualityProfileId = 2)
                                            .Build().ToList();

            var importLists = Builder<ImportListDefinition>.CreateListOfSize(3)
                                                           .Random(1)
                                                           .Build().ToList();

            Mocker.GetMock<IQualityProfileRepository>().Setup(c => c.Get(profile.Id)).Returns(profile);
            Mocker.GetMock<ISeriesService>().Setup(c => c.GetAllSeries()).Returns(seriesList);

            Mocker.GetMock<IImportListFactory>()
                  .Setup(s => s.All())
                  .Returns(importLists);

            Assert.Throws<QualityProfileInUseException>(() => Subject.Delete(1));

            Mocker.GetMock<IQualityProfileRepository>().Verify(c => c.Delete(It.IsAny<int>()), Times.Never());
        }
    }
}
