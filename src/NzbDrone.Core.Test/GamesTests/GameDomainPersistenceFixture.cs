using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Games;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.GamesTests
{
    [TestFixture]
    public class GameDomainPersistenceFixture : DbTest<GameRepository, Game>
    {
        private Game GivenGame()
        {
            var game = new Game
            {
                Title = "Final Fantasy VII",
                CleanTitle = GameTitleNormalizer.Clean("Final Fantasy VII"),
                TitleSlug = "final-fantasy-vii",
                GameType = GameType.MainGame,
                Year = 1997,
                FirstReleaseDate = new DateTime(1997, 1, 31, 0, 0, 0, DateTimeKind.Utc),
                MetadataSource = ExternalIdSources.Igdb,
                MetadataId = "427",
                Developers = new List<string> { "Square" },
                Publishers = new List<string> { "Sony Computer Entertainment" },
                AlternativeTitles = new List<GameAlternativeTitle> { new() { Title = "FF7", CleanTitle = "ff7", Region = Region.World } },
                Monitored = true,
                Added = DateTime.UtcNow
            };

            return Subject.Insert(game);
        }

        [Test]
        public void should_round_trip_game()
        {
            var game = GivenGame();

            var stored = Subject.Get(game.Id);

            stored.Title.Should().Be("Final Fantasy VII");
            stored.Developers.Should().Equal("Square");
            stored.AlternativeTitles.Single().Region.Should().Be(Region.World);
            Subject.FindByMetadataId(ExternalIdSources.Igdb, "427").Id.Should().Be(game.Id);
            Subject.FindByCleanTitle("finalfantasyvii").Should().ContainSingle();
        }

        [Test]
        public void should_round_trip_platform_release_and_multi_disc_file()
        {
            var game = GivenGame();
            var releases = Mocker.Resolve<PlatformReleaseRepository>();
            var files = Mocker.Resolve<GameFileRepository>();

            var release = releases.Insert(new PlatformRelease
            {
                GameId = game.Id,
                PlatformId = "psx",
                Monitored = true,
                VariantMonitoring = VariantMonitoring.PreferredRegions,
                PreferredRegions = new List<Region> { Region.Europe, Region.Usa },
                PreferredLanguages = new List<Language> { Language.English },
                RegionalReleases = new List<RegionalRelease> { new() { Region = Region.Japan, Serial = "SCPS-10003" } },
                QualityProfileId = 1,
                RootFolderPath = "/roms",
                Added = DateTime.UtcNow
            });

            files.Insert(new GameFile
            {
                GameId = game.Id,
                PlatformReleaseId = release.Id,
                RelativePath = "Final Fantasy VII (Europe).m3u",
                Quality = new QualityModel(Quality.Redump),
                Regions = new List<Region> { Region.Europe },
                Flags = RomReleaseFlags.Verified,
                Verification = VerificationStatus.Matched,
                DateAdded = DateTime.UtcNow,
                Parts = new List<GameFilePart>
                {
                    new() { RelativePath = "Final Fantasy VII (Europe) (Disc 1).chd", Size = 500, DiscNumber = 1, Role = GameFilePartRole.DiscImage },
                    new() { RelativePath = "Final Fantasy VII (Europe) (Disc 2).chd", Size = 400, DiscNumber = 2, Role = GameFilePartRole.DiscImage },
                    new() { RelativePath = "Final Fantasy VII (Europe) (Disc 3).chd", Size = 300, DiscNumber = 3, Role = GameFilePartRole.DiscImage },
                    new() { RelativePath = "Final Fantasy VII (Europe).m3u", Size = 10, Role = GameFilePartRole.Playlist }
                }
            });

            var storedRelease = releases.Find(game.Id, "psx", null);
            storedRelease.PreferredRegions.Should().Equal(Region.Europe, Region.Usa);
            storedRelease.PreferredLanguages.Should().Equal(Language.English);
            storedRelease.RegionalReleases.Single().Serial.Should().Be("SCPS-10003");
            storedRelease.Game.Value.Title.Should().Be("Final Fantasy VII");

            var storedFile = files.GetByPlatformReleaseId(release.Id).Single();
            storedFile.DiscCount.Should().Be(3);
            storedFile.Size.Should().Be(1210);
            storedFile.Flags.Should().Be(RomReleaseFlags.Verified);
            storedFile.Parts.Last().Role.Should().Be(GameFilePartRole.Playlist);
        }

        [Test]
        public void should_set_monitored_and_status_in_bulk()
        {
            var game = GivenGame();
            var releases = Mocker.Resolve<PlatformReleaseRepository>();

            var psx = releases.Insert(new PlatformRelease { GameId = game.Id, PlatformId = "psx", QualityProfileId = 1, Added = DateTime.UtcNow });
            var dos = releases.Insert(new PlatformRelease { GameId = game.Id, PlatformId = "dos", QualityProfileId = 1, Added = DateTime.UtcNow });

            releases.SetMonitored(new[] { psx.Id, dos.Id }, true);
            releases.SetStatus(psx.Id, GameStatus.NeedsReview);

            releases.GetMonitored().Should().HaveCount(2);
            releases.Get(psx.Id).Status.Should().Be(GameStatus.NeedsReview);
        }

        [Test]
        public void should_enforce_unique_external_ids()
        {
            var game = GivenGame();
            var ids = Mocker.Resolve<GameExternalIdRepository>();

            ids.Insert(new GameExternalId { GameId = game.Id, Source = "screenscraper", ExternalId = "3" });

            ids.Find("screenscraper", "3").GameId.Should().Be(game.Id);
            Assert.That(() => ids.Insert(new GameExternalId { GameId = game.Id, Source = "screenscraper", ExternalId = "3" }), Throws.Exception);
        }
    }
}
