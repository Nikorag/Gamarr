using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Games;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.GamesTests
{
    // A refresh loads a game, fetches its metadata, then saves. Adding a game queues a refresh at once, so the user can
    // change the game while that fetch runs. The refresh must write only metadata, or it puts back the old settings.
    [TestFixture]
    public class RefreshKeepsUserChangesFixture : DbTest<GameRepository, Game>
    {
        private PlatformReleaseRepository _releases;

        [SetUp]
        public void SetUp()
        {
            _releases = Mocker.Resolve<PlatformReleaseRepository>();
            Mocker.SetConstant<IGameRepository>(Subject);
            Mocker.SetConstant<IPlatformReleaseRepository>(_releases);
        }

        private Game GivenGame()
        {
            return Subject.Insert(new Game
            {
                Title = "Old Title",
                CleanTitle = "oldtitle",
                TitleSlug = "old-title",
                MetadataSource = "igdb",
                MetadataId = "1",
                Monitored = false,
                Tags = new HashSet<int>(),
                Added = DateTime.UtcNow
            });
        }

        [Test]
        public void game_metadata_update_should_keep_settings_changed_meanwhile()
        {
            var stale = Subject.Get(GivenGame().Id);

            var current = Subject.Get(stale.Id);
            current.Monitored = true;
            current.Tags = new HashSet<int> { 3 };
            Subject.Update(current);

            stale.Title = "New Title";
            stale.Overview = "Refreshed overview";
            stale.LastInfoSync = DateTime.UtcNow;

            var result = Mocker.Resolve<GameService>().UpdateGameMetadata(stale);

            var stored = Subject.Get(stale.Id);
            stored.Title.Should().Be("New Title");
            stored.Overview.Should().Be("Refreshed overview");
            stored.Monitored.Should().BeTrue();
            stored.Tags.Should().Equal(3);
            result.Monitored.Should().BeTrue();
        }

        [Test]
        public void release_date_update_should_keep_settings_changed_meanwhile()
        {
            var game = GivenGame();
            var inserted = _releases.Insert(new PlatformRelease
            {
                GameId = game.Id,
                PlatformId = "sms",
                Monitored = false,
                QualityProfileId = 1,
                RootFolderPath = "/roms",
                Status = GameStatus.Missing,
                Tags = new HashSet<int>(),
                RegionalReleases = new List<RegionalRelease>(),
                Added = DateTime.UtcNow
            });

            var stale = _releases.Get(inserted.Id);

            var current = _releases.Get(inserted.Id);
            current.Monitored = true;
            current.QualityProfileId = 2;
            _releases.Update(current);

            var date = new DateTime(1991, 6, 23, 0, 0, 0, DateTimeKind.Utc);
            stale.ReleaseDate = date;

            Mocker.Resolve<PlatformReleaseService>().UpdateReleaseDates(new List<PlatformRelease> { stale });

            var stored = _releases.Get(inserted.Id);
            stored.ReleaseDate.Should().Be(date);
            stored.Monitored.Should().BeTrue();
            stored.QualityProfileId.Should().Be(2);
        }

        [Test]
        public void metadata_fields_should_not_include_user_settings()
        {
            var names = GameMetadataApplier.Fields.Select(f => f.Body is System.Linq.Expressions.UnaryExpression u ? ((System.Linq.Expressions.MemberExpression)u.Operand).Member.Name : ((System.Linq.Expressions.MemberExpression)f.Body).Member.Name).ToList();

            names.Should().NotContain(new[] { nameof(Game.Monitored), nameof(Game.Tags), nameof(Game.TitleSlug), nameof(Game.Added) });
        }
    }
}
