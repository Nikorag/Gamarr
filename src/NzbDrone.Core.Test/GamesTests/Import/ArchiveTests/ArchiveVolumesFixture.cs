using System.Collections.Generic;
using System.IO;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Games.Import.Archives;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.GamesTests.Import.ArchiveTests
{
    [TestFixture]
    public class ArchiveVolumesFixture : CoreTest<GameArchiveService>
    {
        private string _folder;

        [SetUp]
        public void Setup()
        {
            _folder = Path.Combine(TempFolder, "volumes");
            Directory.CreateDirectory(_folder);
        }

        private string GivenFiles(params string[] names)
        {
            foreach (var name in names)
            {
                File.WriteAllBytes(Path.Combine(_folder, name), new byte[] { 1 });
            }

            return Path.Combine(_folder, names[0]);
        }

        private List<string> InFolder(params string[] names)
        {
            var result = new List<string>();

            foreach (var name in names)
            {
                result.Add(Path.Combine(_folder, name));
            }

            return result;
        }

        [TestCase("Game (USA).zip")]
        [TestCase("Game (USA).ZIP")]
        [TestCase("Game (USA).7z")]
        [TestCase("Game (USA).rar")]
        [TestCase("Game (USA).part1.rar")]
        [TestCase("Game (USA).part01.rar")]
        [TestCase("Game (USA).part001.rar")]
        [TestCase("Game (USA).PART1.RAR")]
        public void should_be_archive(string name)
        {
            Subject.IsArchive(Path.Combine(_folder, name)).Should().BeTrue();
        }

        [TestCase("Game (USA).part2.rar")]
        [TestCase("Game (USA).part02.rar")]
        [TestCase("Game (USA).part10.rar")]
        [TestCase("Game (USA).r00")]
        [TestCase("Game (USA).r01")]
        [TestCase("Game (USA).s00")]
        [TestCase("Game (USA).iso")]
        [TestCase("Game (USA).chd")]
        [TestCase("Game (USA).7z.001")]
        [TestCase("Game (USA)")]
        [TestCase("")]
        [TestCase(null)]
        public void should_not_be_archive(string name)
        {
            Subject.IsArchive(name == null ? null : Path.Combine(_folder, name)).Should().BeFalse();
        }

        [Test]
        public void should_return_single_volume()
        {
            var path = GivenFiles("Game.zip");

            Subject.GetVolumes(path).Should().Equal(path);
        }

        [Test]
        public void should_return_rar_without_old_style_volumes_as_single_volume()
        {
            var path = GivenFiles("Game.rar", "Other.r00");

            Subject.GetVolumes(path).Should().Equal(path);
        }

        [Test]
        public void should_return_part_volumes_in_order()
        {
            var path = GivenFiles("Game.part01.rar", "Game.part02.rar", "Game.part03.rar", "Game.part05.rar", "Other.part04.rar");

            Subject.GetVolumes(path).Should().Equal(InFolder("Game.part01.rar", "Game.part02.rar", "Game.part03.rar"));
        }

        [Test]
        public void should_return_all_part_volumes_when_given_a_later_volume()
        {
            GivenFiles("Game.part1.rar", "Game.part2.rar");

            Subject.GetVolumes(Path.Combine(_folder, "Game.part2.rar")).Should().Equal(InFolder("Game.part1.rar", "Game.part2.rar"));
        }

        [Test]
        public void should_return_old_style_volumes_in_order()
        {
            var path = GivenFiles("Game.rar", "Game.r00", "Game.r01", "Game.r02");

            Subject.GetVolumes(path).Should().Equal(InFolder("Game.rar", "Game.r00", "Game.r01", "Game.r02"));
        }

        [Test]
        public void should_continue_old_style_volumes_past_r99()
        {
            var names = new List<string> { "Game.rar" };

            for (var i = 0; i < 100; i++)
            {
                names.Add($"Game.r{i:00}");
            }

            names.Add("Game.s00");
            var path = GivenFiles(names.ToArray());

            Subject.GetVolumes(path).Should().Equal(InFolder(names.ToArray()));
        }

        [Test]
        public void should_return_old_style_volumes_when_given_a_later_volume()
        {
            GivenFiles("Game.rar", "Game.r00");

            Subject.GetVolumes(Path.Combine(_folder, "Game.r00")).Should().Equal(InFolder("Game.rar", "Game.r00"));
        }

        [Test]
        public void should_return_path_when_file_does_not_exist()
        {
            var path = Path.Combine(_folder, "missing", "Game.part1.rar");

            Subject.GetVolumes(path).Should().Equal(path);
        }
    }
}
