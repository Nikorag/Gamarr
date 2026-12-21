using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Cache;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Import;
using NzbDrone.Core.Notifications;
using NzbDrone.Core.Notifications.Email;
using NzbDrone.Core.Notifications.RomM;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.NotificationTests.RomMTests
{
    [TestFixture]
    public class RomMLinkServiceFixture : CoreTest<RomMLinkService>
    {
        private PlatformRelease _release;
        private List<GameFile> _files;
        private List<NotificationDefinition> _definitions;
        private RomMSettings _settings;

        [SetUp]
        public void Setup()
        {
            _release = new PlatformRelease { Id = 1, PlatformId = "snes" };
            _files = new List<GameFile> { new() { RelativePath = "Alpha Quest (World).zip" } };
            _settings = new RomMSettings { Url = "http://romm:8080/", ApiToken = "rmm_token" };
            _definitions = new List<NotificationDefinition>
            {
                new() { Id = 5, Name = "Home RomM", Implementation = nameof(RomM), Settings = _settings }
            };

            Mocker.SetConstant<ICacheManager>(new CacheManager());
            Mocker.GetMock<IPlatformReleaseService>().Setup(s => s.Get(1)).Returns(_release);
            Mocker.GetMock<IGameFileService>().Setup(s => s.GetByPlatformReleaseId(1)).Returns(() => _files);
            Mocker.GetMock<IGamePathBuilder>().Setup(s => s.GetReleaseBasePath(_release)).Returns("/data/roms/snes");
            Mocker.GetMock<INotificationFactory>().Setup(s => s.All()).Returns(() => _definitions);

            Mocker.GetMock<IRomMProxy>()
                  .Setup(s => s.GetPlatforms(It.IsAny<RomMSettings>()))
                  .Returns(new List<RomMPlatform>
                  {
                      new() { Id = 3, Slug = "snes", FsSlug = "SNES" },
                      new() { Id = 4, Slug = "psx", FsSlug = "psx" }
                  });

            Mocker.GetMock<IRomMProxy>()
                  .Setup(s => s.SearchRoms(It.IsAny<RomMSettings>(), 3, It.IsAny<string>()))
                  .Returns(new List<RomMRom>
                  {
                      new() { Id = 41, PlatformId = 3, FsName = "Alpha Quest (Europe).zip", Name = "Alpha Quest" },
                      new() { Id = 42, PlatformId = 3, FsName = "alpha quest (world).zip", Name = "Alpha Quest" },
                      new() { Id = 43, PlatformId = 3, FsName = "Multi Disc (USA)", Name = null }
                  });
        }

        [Test]
        public void should_link_to_rom_whose_file_name_matches()
        {
            var link = Subject.GetLinks(1).Single();

            link.ServerName.Should().Be("Home RomM");
            link.Url.Should().Be("http://romm:8080/rom/42");
            link.Name.Should().Be("Alpha Quest");
        }

        [Test]
        public void should_search_by_title_without_tags_in_the_release_platform()
        {
            Subject.GetLinks(1);

            Mocker.GetMock<IRomMProxy>().Verify(s => s.SearchRoms(_settings, 3, "Alpha Quest"), Times.Once());
        }

        [Test]
        public void should_match_set_folder_by_its_first_path_segment()
        {
            _files = new List<GameFile>
            {
                new() { RelativePath = "Multi Disc (USA)/Multi Disc (USA).m3u" },
                new() { RelativePath = "Multi Disc (USA)\\Multi Disc (USA) (Disc 2).chd" }
            };

            var link = Subject.GetLinks(1).Single();

            link.Url.Should().Be("http://romm:8080/rom/43");
            link.Name.Should().Be("Multi Disc (USA)");
            Mocker.GetMock<IRomMProxy>().Verify(s => s.SearchRoms(It.IsAny<RomMSettings>(), It.IsAny<int>(), It.IsAny<string>()), Times.Once());
        }

        [Test]
        public void should_keep_dots_in_set_folder_names_when_searching()
        {
            _files = new List<GameFile> { new() { RelativePath = "Super Mario Bros. 3 (USA)/Super Mario Bros. 3 (USA).cue" } };

            Subject.GetLinks(1);

            Mocker.GetMock<IRomMProxy>().Verify(s => s.SearchRoms(_settings, 3, "Super Mario Bros. 3"), Times.Once());
        }

        [Test]
        public void should_not_link_when_romm_has_no_matching_file()
        {
            _files = new List<GameFile> { new() { RelativePath = "Beta (Japan).zip" } };

            Subject.GetLinks(1).Should().BeEmpty();
        }

        [Test]
        public void should_not_link_when_romm_has_no_platform_for_the_folder()
        {
            Mocker.GetMock<IGamePathBuilder>().Setup(s => s.GetReleaseBasePath(_release)).Returns("/data/roms/gba");

            Subject.GetLinks(1).Should().BeEmpty();

            Mocker.GetMock<IRomMProxy>().Verify(s => s.SearchRoms(It.IsAny<RomMSettings>(), It.IsAny<int>(), It.IsAny<string>()), Times.Never());
        }

        [Test]
        public void should_not_ask_romm_when_release_has_no_files()
        {
            _files = new List<GameFile>();

            Subject.GetLinks(1).Should().BeEmpty();

            Mocker.GetMock<IRomMProxy>().Verify(s => s.GetPlatforms(It.IsAny<RomMSettings>()), Times.Never());
        }

        [Test]
        public void should_ignore_other_connections()
        {
            _definitions.Add(new NotificationDefinition { Id = 6, Name = "Mail", Implementation = nameof(Email), Settings = new EmailSettings() });

            Subject.GetLinks(1).Should().ContainSingle();

            Mocker.GetMock<IRomMProxy>().Verify(s => s.GetPlatforms(It.IsAny<RomMSettings>()), Times.Once());
        }

        [Test]
        public void should_carry_on_when_a_server_fails()
        {
            var broken = new RomMSettings { Url = "http://broken:8080", ApiToken = "rmm_x" };
            _definitions.Insert(0, new NotificationDefinition { Id = 7, Name = "Broken", Implementation = nameof(RomM), Settings = broken });
            Mocker.GetMock<IRomMProxy>().Setup(s => s.GetPlatforms(broken)).Throws(new RomMException("RomM rejected the API token"));

            var links = Subject.GetLinks(1);

            links.Should().ContainSingle().Which.ServerName.Should().Be("Home RomM");
        }

        [Test]
        public void should_cache_platforms_per_server()
        {
            Subject.GetLinks(1);
            Subject.GetLinks(1);

            Mocker.GetMock<IRomMProxy>().Verify(s => s.GetPlatforms(It.IsAny<RomMSettings>()), Times.Once());
        }
    }
}
