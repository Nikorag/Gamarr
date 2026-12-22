using System;
using System.Linq;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Datastore.Migration;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.Datastore.Migration
{
    [TestFixture]
    public class game_componentsFixture : MigrationTest<game_components>
    {
        [Test]
        public void should_give_every_release_a_base_component_holding_its_files()
        {
            var db = WithMigrationTestDb(c =>
            {
                c.Insert.IntoTable("PlatformReleases").Row(new { GameId = 1, PlatformId = "snes", Monitored = true, QualityProfileId = 1, Added = DateTime.UtcNow });
                c.Insert.IntoTable("PlatformReleases").Row(new { GameId = 2, PlatformId = "n64", Monitored = false, QualityProfileId = 1, Added = DateTime.UtcNow });
                c.Insert.IntoTable("GameFiles").Row(new { GameId = 1, PlatformReleaseId = 1, RelativePath = "a.sfc", Parts = "[]", DateAdded = DateTime.UtcNow });
                c.Insert.IntoTable("GameFiles").Row(new { GameId = 1, PlatformReleaseId = 1, RelativePath = "b.sfc", Parts = "[]", DateAdded = DateTime.UtcNow });
            });

            var components = db.Query<ComponentRow>("SELECT * FROM \"GameComponents\"").ToList();

            components.Should().HaveCount(2);
            components.Should().OnlyContain(c => c.Type == 1 && c.Key == "base");
            components.Single(c => c.PlatformReleaseId == 1).Monitored.Should().BeTrue();
            components.Single(c => c.PlatformReleaseId == 2).Monitored.Should().BeFalse();

            var baseId = components.Single(c => c.PlatformReleaseId == 1).Id;

            db.Query<FileRow>("SELECT \"ComponentId\" FROM \"GameFiles\"").Should().OnlyContain(f => f.ComponentId == baseId);
            db.Query<ReleaseRow>("SELECT \"MonitorUpdates\" FROM \"PlatformReleases\"").Should().OnlyContain(r => !r.MonitorUpdates);
        }

        public class FileRow
        {
            public int? ComponentId { get; set; }
        }

        public class ReleaseRow
        {
            public bool MonitorUpdates { get; set; }
        }

        public class ComponentRow
        {
            public int Id { get; set; }
            public int GameId { get; set; }
            public int PlatformReleaseId { get; set; }
            public int Type { get; set; }
            public string Key { get; set; }
            public string Title { get; set; }
            public bool Monitored { get; set; }
            public string ExternalIds { get; set; }
            public int? QualityProfileId { get; set; }
            public DateTime Added { get; set; }
        }
    }
}
