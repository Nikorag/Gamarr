using System;
using System.Collections.Generic;
using System.IO;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Import;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.RootFolders;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.GamesTests.Import
{
    [TestFixture]
    public class GamePathBuilderFixture : CoreTest<GamePathBuilder>
    {
        private PlatformDefinition _platform;
        private string _root;

        [SetUp]
        public void Setup()
        {
            _root = @"C:\Emulation\roms".AsOsAgnostic();

            _platform = new PlatformDefinition
            {
                Id = "md",
                Name = "Sega Mega Drive",
                ShortName = "MD",
                Manufacturer = "Sega",
                EmuDeckFolder = "megadrive",
                RomMSlug = "genesis"
            };

            Mocker.GetMock<IPlatformRegistry>().Setup(s => s.Find("md")).Returns(_platform);
            Mocker.GetMock<IRootFolderService>().Setup(s => s.All()).Returns(new List<RootFolder>());
        }

        private void GivenRootFolder(LibraryLayout layout, string template = null)
        {
            Mocker.GetMock<IRootFolderService>().Setup(s => s.All()).Returns(new List<RootFolder>
            {
                new() { Id = 1, Path = _root, Layout = layout, CustomPlatformFolder = template }
            });
        }

        [Test]
        public void emudeck_layout_should_use_emudeck_folder()
        {
            GamePathBuilder.GetRelativePlatformFolder(LibraryLayout.EmuDeck, null, _platform).Should().Be("megadrive");
        }

        [Test]
        public void romm_layout_should_use_roms_and_romm_slug()
        {
            GamePathBuilder.GetRelativePlatformFolder(LibraryLayout.RomM, null, _platform).Should().Be(Path.Combine("roms", "genesis"));
        }

        [Test]
        public void combined_layout_should_use_roms_and_emudeck_folder()
        {
            GamePathBuilder.GetRelativePlatformFolder(LibraryLayout.Combined, null, _platform).Should().Be(Path.Combine("roms", "megadrive"));
        }

        [TestCase(LibraryLayout.EmuDeck, "md")]
        [TestCase(LibraryLayout.RomM, "roms/md")]
        [TestCase(LibraryLayout.Combined, "roms/md")]
        public void should_fall_back_to_platform_id_when_folders_are_not_set(LibraryLayout layout, string expected)
        {
            _platform.EmuDeckFolder = null;
            _platform.RomMSlug = " ";

            GamePathBuilder.GetRelativePlatformFolder(layout, null, _platform).Should().Be(expected.Replace('/', Path.DirectorySeparatorChar));
        }

        [Test]
        public void custom_layout_should_replace_every_token()
        {
            var folder = GamePathBuilder.GetRelativePlatformFolder(LibraryLayout.Custom, "Games/{Manufacturer}/{PlatformName} ({PlatformShortName})/{PlatformId}-{EmuDeckFolder}-{RomMSlug}", _platform);

            folder.Should().Be(Path.Combine("Games", "Sega", "Sega Mega Drive (MD)", "md-megadrive-genesis"));
        }

        [Test]
        public void custom_layout_tokens_should_be_case_insensitive()
        {
            GamePathBuilder.GetRelativePlatformFolder(LibraryLayout.Custom, "{platformid}", _platform).Should().Be("md");
        }

        [Test]
        public void custom_layout_should_clean_token_values_so_they_cannot_add_folders()
        {
            _platform.Name = "Sega: Mega/Drive?";

            GamePathBuilder.GetRelativePlatformFolder(LibraryLayout.Custom, "{PlatformName}", _platform).Should().Be("Sega Mega Drive");
        }

        [Test]
        public void custom_layout_should_use_name_when_short_name_is_missing()
        {
            _platform.ShortName = null;

            GamePathBuilder.GetRelativePlatformFolder(LibraryLayout.Custom, "{PlatformShortName}", _platform).Should().Be("Sega Mega Drive");
        }

        [Test]
        public void custom_layout_should_drop_segments_that_end_up_empty()
        {
            _platform.Manufacturer = null;

            GamePathBuilder.GetRelativePlatformFolder(LibraryLayout.Custom, "{Manufacturer}/{PlatformId}", _platform).Should().Be("md");
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("games")]
        [TestCase("{Unknown}")]
        [TestCase("../{PlatformId}")]
        [TestCase("/abs/{PlatformId}")]
        public void invalid_custom_template_should_fall_back_to_emudeck_folder(string template)
        {
            GamePathBuilder.GetRelativePlatformFolder(LibraryLayout.Custom, template, _platform).Should().Be("megadrive");
        }

        [Test]
        public void valid_template_should_have_no_problems()
        {
            GamePathBuilder.ValidateCustomTemplate("roms/{Manufacturer}/{PlatformId}").Should().BeEmpty();
        }

        [TestCase(null, "needs a platform folder template")]
        [TestCase(" ", "needs a platform folder template")]
        [TestCase("games", "must contain a platform token")]
        [TestCase("{PlatformId}/{Nope}", "Unknown token(s): {Nope}")]
        [TestCase("/games/{PlatformId}", "must be a folder inside the root folder")]
        [TestCase("\\games\\{PlatformId}", "must be a folder inside the root folder")]
        [TestCase("games/../{PlatformId}", "must be a folder inside the root folder")]
        [TestCase("./{PlatformId}", "must be a folder inside the root folder")]
        public void invalid_template_should_report_problem(string template, string problem)
        {
            GamePathBuilder.ValidateCustomTemplate(template).Should().Contain(p => p.Contains(problem));
        }

        [Test]
        public void unknown_tokens_should_be_listed_once()
        {
            var problems = GamePathBuilder.ValidateCustomTemplate("{Foo}/{foo}/{Bar}");

            problems.Should().Contain("Unknown token(s): {Foo}, {Bar}");
        }

        [TestCase("Super Mario World (USA)", "Super Mario World (USA)")]
        [TestCase("Game: The \"Sequel\"?", "Game The Sequel")]
        [TestCase("a/b\\c|d*e<f>g", "a b c d e f g")]
        [TestCase("Trailing dots...", "Trailing dots")]
        [TestCase("  spaced   out  ", "spaced out")]
        [TestCase("tab\there", "tab here")]
        [TestCase("..", "")]
        [TestCase(".", "")]
        [TestCase("", "")]
        [TestCase(null, "")]
        public void clean_file_name(string name, string expected)
        {
            GamePathBuilder.CleanFileName(name).Should().Be(expected);
        }

        [Test]
        public void set_folder_name_should_be_cleaned()
        {
            Subject.GetSetFolderName("Game: Part 1/2").Should().Be("Game Part 1 2");
        }

        [Test]
        public void release_base_path_should_use_existing_release_path()
        {
            var path = @"C:\somewhere\else".AsOsAgnostic();

            Subject.GetReleaseBasePath(new PlatformRelease { PlatformId = "md", RootFolderPath = _root, Path = path }).Should().Be(path);
        }

        [Test]
        public void release_base_path_should_use_root_folder_layout()
        {
            GivenRootFolder(LibraryLayout.RomM);

            Subject.GetReleaseBasePath(new PlatformRelease { PlatformId = "md", RootFolderPath = _root })
                   .Should().Be(Path.Combine(_root, "roms", "genesis"));
        }

        [Test]
        public void release_base_path_should_use_custom_template_of_root_folder()
        {
            GivenRootFolder(LibraryLayout.Custom, "{Manufacturer}/{PlatformShortName}");

            Subject.GetReleaseBasePath(new PlatformRelease { PlatformId = "md", RootFolderPath = _root })
                   .Should().Be(Path.Combine(_root, "Sega", "MD"));
        }

        [Test]
        public void release_base_path_should_use_emudeck_layout_when_root_folder_is_missing()
        {
            GivenRootFolder(LibraryLayout.RomM);

            var otherRoot = @"C:\removed\roms".AsOsAgnostic();

            Subject.GetReleaseBasePath(new PlatformRelease { PlatformId = "md", RootFolderPath = otherRoot })
                   .Should().Be(Path.Combine(otherRoot, "megadrive"));
        }

        [Test]
        public void release_base_path_should_throw_for_unknown_platform()
        {
            Assert.Throws<InvalidOperationException>(() => Subject.GetReleaseBasePath(new PlatformRelease { PlatformId = "nope", RootFolderPath = _root }));
        }
    }
}
