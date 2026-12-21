using System;
using System.Collections.Generic;
using System.Linq;
using FizzWare.NBuilder;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Blocklisting;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.Blocklisting
{
    [TestFixture]
    public class BlocklistRepositoryFixture : DbTest<BlocklistRepository, Blocklist>
    {
        private Blocklist _blocklist;

        [SetUp]
        public void Setup()
        {
            _blocklist = new Blocklist
                     {
                         GameId = 12345,
                         PlatformReleaseId = 54321,
                         Quality = new QualityModel(Quality.NoIntro),
                         Languages = new List<Language> { Language.English },
                         SourceTitle = "Super Mario 64 (USA) [N64]",
                         TorrentInfoHash = "abcdef",
                         Date = DateTime.UtcNow
                     };
        }

        private List<Blocklist> GivenBlocklists()
        {
            var blocklistItems = Builder<Blocklist>.CreateListOfSize(5)
                .TheFirst(1)
                .With(c => c.GameId = 8)
                .With(c => c.PlatformReleaseId = 80)
                .TheRest()
                .With(c => c.GameId = 7)
                .With(c => c.PlatformReleaseId = 70)
                .All()
                .With(c => c.Quality = new QualityModel())
                .With(c => c.Languages = new List<Language>())
                .BuildListOfNew();

            Db.InsertMany(blocklistItems);

            return blocklistItems.ToList();
        }

        [Test]
        public void should_be_able_to_write_to_database()
        {
            Subject.Insert(_blocklist);
            Subject.All().Should().HaveCount(1);
        }

        [Test]
        public void should_persist_game_and_platform_release_ids()
        {
            Subject.Insert(_blocklist);

            var stored = Subject.All().Single();
            stored.GameId.Should().Be(_blocklist.GameId);
            stored.PlatformReleaseId.Should().Be(_blocklist.PlatformReleaseId);
            stored.Quality.Should().Be(_blocklist.Quality);
        }

        [Test]
        public void should_check_for_blocklisted_title_case_insensative()
        {
            Subject.Insert(_blocklist);

            Subject.BlocklistedByTitle(_blocklist.PlatformReleaseId, _blocklist.SourceTitle.ToUpperInvariant()).Should().HaveCount(1);
        }

        [Test]
        public void should_not_find_blocklisted_title_for_another_platform_release()
        {
            Subject.Insert(_blocklist);

            Subject.BlocklistedByTitle(1, _blocklist.SourceTitle).Should().BeEmpty();
        }

        [Test]
        public void should_find_blocklisted_torrent_info_hash()
        {
            Subject.Insert(_blocklist);

            Subject.BlocklistedByTorrentInfoHash(_blocklist.PlatformReleaseId, "abcdef").Should().HaveCount(1);
            Subject.BlocklistedByTorrentInfoHash(_blocklist.PlatformReleaseId, "other").Should().BeEmpty();
        }

        [Test]
        public void should_delete_blocklists_by_gameId()
        {
            GivenBlocklists();

            Subject.DeleteForGameIds(new List<int> { 7 });

            Subject.All().Should().OnlyContain(b => b.GameId == 8);
            Subject.All().Should().HaveCount(1);
        }

        [Test]
        public void should_delete_blocklists_by_platformReleaseId()
        {
            GivenBlocklists();

            Subject.DeleteForPlatformReleaseIds(new List<int> { 80 });

            Subject.All().Should().OnlyContain(b => b.PlatformReleaseId == 70);
            Subject.All().Should().HaveCount(4);
        }
    }
}
