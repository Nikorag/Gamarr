using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Games;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.PlatformTests
{
    [TestFixture]
    public class PlatformRegistryFixture : CoreTest<PlatformRegistry>
    {
        [SetUp]
        public void Setup()
        {
            Mocker.GetMock<IPlatformMappingRepository>()
                  .Setup(s => s.All())
                  .Returns(new List<PlatformMapping>());
        }

        [Test]
        public void should_load_every_required_platform()
        {
            var ids = Subject.All().Select(p => p.Id).ToList();

            ids.Should().Contain(new[]
            {
                "nes", "snes", "n64", "gb", "gbc", "gba", "nds", "3ds", "gc", "wii", "wiiu", "switch",
                "psx", "ps2", "ps3", "psp", "psvita",
                "sms", "genesis", "segacd", "sega32x", "saturn", "dreamcast", "gamegear",
                "atari2600", "atari5200", "atari7800", "lynx", "jaguar",
                "neogeo", "arcade", "mame", "c64", "amiga", "dos", "pcengine", "pcenginecd",
                "wonderswan", "wonderswancolor", "msx", "msx2",
                "win", "mac", "linux", "xbox", "xbox360", "xboxone", "xboxseries", "ps4", "ps5", "switch2"
            });
            ids.Should().OnlyHaveUniqueItems();
        }

        [Test]
        public void every_platform_should_be_complete()
        {
            foreach (var platform in Subject.All())
            {
                platform.Name.Should().NotBeNullOrWhiteSpace(platform.Id);
                platform.RomMSlug.Should().NotBeNullOrWhiteSpace(platform.Id);

                // EmuDeck has no folder for PC and current consoles, and their games are folders of any files.
                if (!platform.FolderGames)
                {
                    platform.EmuDeckFolder.Should().NotBeNullOrWhiteSpace(platform.Id);
                    platform.FileExtensions.Should().NotBeEmpty(platform.Id);
                }

                platform.FileExtensions.Should().NotContain(e => !e.StartsWith(".") || e != e.ToLowerInvariant(), platform.Id);
                platform.ProviderIds.Should().ContainKey(ExternalIdSources.Igdb, platform.Id);
            }
        }

        [Test]
        public void platform_names_should_not_collide()
        {
            var owners = new Dictionary<string, string>();

            foreach (var platform in Subject.All())
            {
                var names = new[] { platform.Id, platform.Name, platform.ShortName }.Concat(platform.AlternativeNames)
                                                                                     .Select(GameTitleNormalizer.Clean)
                                                                                     .Distinct();

                foreach (var name in names)
                {
                    if (owners.TryGetValue(name, out var owner))
                    {
                        Assert.Fail($"'{name}' is used by both {owner} and {platform.Id}");
                    }

                    owners[name] = platform.Id;
                }
            }
        }

        [Test]
        public void platform_names_should_not_be_bare_numbers()
        {
            // "Super Mario 64" must never be read as a platform hint.
            Subject.FindByName("64").Should().BeNull();
            Subject.FindByName("2").Should().BeNull();
        }

        [TestCase("N64", "n64")]
        [TestCase("Nintendo 64", "n64")]
        [TestCase("Sega Genesis", "genesis")]
        [TestCase("mega drive", "genesis")]
        [TestCase("PSX", "psx")]
        [TestCase("PlayStation", "psx")]
        [TestCase("PS2", "ps2")]
        [TestCase("Super Famicom", "snes")]
        [TestCase("TurboGrafx-16", "pcengine")]
        [TestCase("gamecube", "gc")]
        [TestCase("GBA", "gba")]
        public void should_find_platform_by_name(string name, string expected)
        {
            Subject.FindByName(name).Id.Should().Be(expected);
        }

        [TestCase("igdb", "7", "psx")]
        [TestCase("igdb", "4", "n64")]
        [TestCase("igdb", "79", "neogeo")]
        [TestCase("igdb", "80", "neogeo")]
        [TestCase("igdb", "52", "arcade")]
        [TestCase("thegamesdb", "36", "genesis")]
        [TestCase("screenscraper", "142", "neogeo")]
        [TestCase("screenscraper", "57", "psx")]
        [TestCase("thegamesdb", "1", "win")]
        [TestCase("igdb", "6", "win")]
        [TestCase("igdb", "13", "dos")]
        [TestCase("screenscraper", "135", "dos")]
        [TestCase("igdb", "48", "ps4")]
        [TestCase("igdb", "169", "xboxseries")]
        [TestCase("thegamesdb", "5021", "switch2")]
        public void should_find_platform_by_provider_id(string source, string id, string expected)
        {
            Subject.FindByProviderId(source, id).Id.Should().Be(expected);
        }

        [Test]
        public void should_find_platforms_by_extension()
        {
            Subject.FindByExtension("z64").Select(p => p.Id).Should().BeEquivalentTo(new[] { "n64" });
            Subject.FindByExtension(".GBA").Select(p => p.Id).Should().BeEquivalentTo(new[] { "gba" });
            Subject.FindByExtension(".chd").Select(p => p.Id).Should().Contain(new[] { "psx", "ps2", "saturn", "dreamcast" });
        }

        [Test]
        public void should_check_supported_files()
        {
            Subject.IsSupportedFile("n64", "/roms/n64/Super Mario 64 (USA).z64").Should().BeTrue();
            Subject.IsSupportedFile("n64", "/roms/n64/Super Mario 64 (USA).gba").Should().BeFalse();
            Subject.IsSupportedFile("nope", "a.z64").Should().BeFalse();
        }

        [Test]
        public void should_apply_user_mappings()
        {
            Mocker.GetMock<IPlatformMappingRepository>()
                  .Setup(s => s.All())
                  .Returns(new List<PlatformMapping> { new PlatformMapping { PlatformId = "psx", RomMSlug = "ps", EmuDeckFolder = "playstation" } });

            var psx = Subject.Get("psx");

            psx.RomMSlug.Should().Be("ps");
            psx.EmuDeckFolder.Should().Be("playstation");
        }

        [Test]
        public void user_mappings_should_not_change_built_in_definitions()
        {
            Mocker.GetMock<IPlatformMappingRepository>()
                  .Setup(s => s.All())
                  .Returns(new List<PlatformMapping> { new PlatformMapping { PlatformId = "psx", RomMSlug = "ps" } });

            Subject.Get("psx");

            PlatformRegistry.LoadBuiltIn().Single(p => p.Id == "psx").RomMSlug.Should().Be("psx");
        }

        [Test]
        public void should_reload_when_mappings_change()
        {
            Subject.Get("psx").RomMSlug.Should().Be("psx");

            Mocker.GetMock<IPlatformMappingRepository>()
                  .Setup(s => s.All())
                  .Returns(new List<PlatformMapping> { new PlatformMapping { PlatformId = "psx", RomMSlug = "ps" } });

            Subject.Handle(new PlatformMappingsChangedEvent());

            Subject.Get("psx").RomMSlug.Should().Be("ps");
        }

        [Test]
        public void disc_platforms_should_use_playlists()
        {
            foreach (var id in new[] { "psx", "ps2", "segacd", "saturn", "dreamcast", "pcenginecd" })
            {
                Subject.Get(id).MultiDisc.Should().Be(MultiDiscConvention.M3uPlaylist, id);
                Subject.Get(id).FileExtensions.Should().Contain(".m3u", id);
            }
        }
    }
}
