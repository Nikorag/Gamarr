using System.Collections.Generic;
using System.IO;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Disk;
using NzbDrone.Core.Games;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.GamesTests
{
    [TestFixture]
    public class DeleteReleaseFilesFixture : CoreTest
    {
        private string _platformFolder;
        private PlatformRelease _release;
        private List<GameFile> _files;

        [SetUp]
        public void Setup()
        {
            _platformFolder = @"C:\roms\snes".AsOsAgnostic();
            _release = new PlatformRelease { Id = 1, PlatformId = "snes", Path = _platformFolder };
            _files = new List<GameFile>
            {
                new()
                {
                    RelativePath = "Super Mario World (USA).sfc",
                    Parts = new List<GameFilePart> { new() { RelativePath = "Super Mario World (USA).sfc" } }
                }
            };

            Mocker.GetMock<IDiskProvider>().Setup(s => s.FolderExists(_platformFolder)).Returns(true);
            Mocker.GetMock<IDiskProvider>().Setup(s => s.FileExists(It.IsAny<string>())).Returns(true);
        }

        private void GivenFolderContains(params string[] names)
        {
            var paths = new List<string>();

            foreach (var name in names)
            {
                paths.Add(Path.Combine(_platformFolder, name));
            }

            Mocker.GetMock<IDiskProvider>().Setup(s => s.GetFiles(_platformFolder, true)).Returns(paths);
        }

        private void Delete()
        {
            GameService.DeleteReleaseFiles(_release, _files, Mocker.Resolve<IRecycleBinProvider>(), Mocker.Resolve<IDiskProvider>(), TestLogger);
        }

        [Test]
        public void should_delete_only_the_release_files_from_a_shared_platform_folder()
        {
            GivenFolderContains("Super Mario World (USA).sfc", "Chrono Trigger (USA).sfc");

            Delete();

            Mocker.GetMock<IRecycleBinProvider>().Verify(s => s.DeleteFolder(It.IsAny<string>()), Times.Never());
            Mocker.GetMock<IRecycleBinProvider>().Verify(s => s.DeleteFile(Path.Combine(_platformFolder, "Super Mario World (USA).sfc"), It.IsAny<string>()), Times.Once());
            Mocker.GetMock<IRecycleBinProvider>().Verify(s => s.DeleteFile(Path.Combine(_platformFolder, "Chrono Trigger (USA).sfc"), It.IsAny<string>()), Times.Never());
        }

        [Test]
        public void should_delete_a_folder_holding_only_the_release_files()
        {
            GivenFolderContains("Super Mario World (USA).sfc");

            Delete();

            Mocker.GetMock<IRecycleBinProvider>().Verify(s => s.DeleteFolder(_platformFolder), Times.Once());
        }
    }
}
