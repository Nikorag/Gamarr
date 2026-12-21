using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Linq.Expressions;
using System.Text;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Disk;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Import;
using NzbDrone.Core.Games.Import.Archives;
using NzbDrone.Core.Games.Verification;
using NzbDrone.Core.Messaging.Commands;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Test.GamesTests.Import;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.GamesTests.Verification
{
    [TestFixture]
    public class GameFileVerificationServiceFixture : CoreTest<GameFileVerificationService>
    {
        private string _basePath;
        private PlatformRelease _release;
        private List<DatFile> _dats;
        private List<DatRom> _roms;

        [SetUp]
        public void Setup()
        {
            _basePath = Path.Combine(TempFolder, "roms", "snes");
            Directory.CreateDirectory(_basePath);

            _release = new PlatformRelease { Id = 1, GameId = 10, PlatformId = "snes" };
            _dats = new List<DatFile> { new() { Id = 7, Name = "Nintendo - Super Nintendo Entertainment System", PlatformId = "snes" } };
            _roms = new List<DatRom>();

            Mocker.GetMock<IPlatformMappingRepository>().Setup(s => s.All()).Returns(new List<PlatformMapping>());
            Mocker.SetConstant<IPlatformRegistry>(Mocker.Resolve<PlatformRegistry>());
            Mocker.SetConstant<IDiskProvider>(new TestDiskProvider());
            Mocker.SetConstant<IGameArchiveService>(new GameArchiveService(TestLogger));
            Mocker.SetConstant<IFileHasher>(new FileHasher());
            Mocker.GetMock<IGamePathBuilder>().Setup(s => s.GetReleaseBasePath(It.IsAny<PlatformRelease>())).Returns(() => _basePath);

            Mocker.GetMock<IDatFileRepository>()
                  .Setup(s => s.GetByPlatform(It.IsAny<string>()))
                  .Returns<string>(p => _dats.Where(d => d.PlatformId == p).ToList());

            // Behaves like the database: only the listed DATs, only exact values.
            var roms = Mocker.GetMock<IDatRomRepository>();
            roms.Setup(s => s.FindBySha1(It.IsAny<IEnumerable<int>>(), It.IsAny<IEnumerable<string>>()))
                .Returns<IEnumerable<int>, IEnumerable<string>>((ids, values) => Find(ids, values, r => r.Sha1));
            roms.Setup(s => s.FindByMd5(It.IsAny<IEnumerable<int>>(), It.IsAny<IEnumerable<string>>()))
                .Returns<IEnumerable<int>, IEnumerable<string>>((ids, values) => Find(ids, values, r => r.Md5));
            roms.Setup(s => s.FindByCrc32(It.IsAny<IEnumerable<int>>(), It.IsAny<IEnumerable<string>>()))
                .Returns<IEnumerable<int>, IEnumerable<string>>((ids, values) => Find(ids, values, r => r.Crc32));
            roms.Setup(s => s.FindByName(It.IsAny<IEnumerable<int>>(), It.IsAny<IEnumerable<string>>()))
                .Returns<IEnumerable<int>, IEnumerable<string>>((ids, values) => Find(ids, values, r => r.Name));
        }

        private List<DatRom> Find(IEnumerable<int> ids, IEnumerable<string> values, Func<DatRom, string> field)
        {
            var idList = ids.ToList();
            var valueList = values.Where(v => v != null).ToList();

            return _roms.Where(r => idList.Contains(r.DatFileId) && valueList.Contains(field(r))).ToList();
        }

        private static FileHashes Hash(byte[] content)
        {
            using var stream = new MemoryStream(content);

            return FileHasher.Hash(stream);
        }

        private static byte[] Content(string seed) => Encoding.UTF8.GetBytes("synthetic rom data " + seed);

        private DatRom GivenDatRom(string game, string name, byte[] content, bool sha1 = true, bool md5 = true, bool crc = true, DatRomStatus status = DatRomStatus.Good)
        {
            var hashes = Hash(content);
            var rom = new DatRom
            {
                DatFileId = _dats[0].Id,
                GameName = game,
                Name = name,
                Size = content.Length,
                Sha1 = sha1 ? hashes.Sha1 : null,
                Md5 = md5 ? hashes.Md5 : null,
                Crc32 = crc ? hashes.Crc32 : null,
                Status = status
            };

            _roms.Add(rom);

            return rom;
        }

        private static GameFilePart Part(string relativePath, byte[] content, GameFilePartRole role = GameFilePartRole.Rom, bool sha1 = true, bool md5 = true, bool crc = true)
        {
            var hashes = content == null ? new FileHashes() : Hash(content);

            return new GameFilePart
            {
                RelativePath = relativePath,
                Size = content?.Length ?? 0,
                Role = role,
                Sha1 = sha1 ? hashes.Sha1 : null,
                Md5 = md5 ? hashes.Md5 : null,
                Crc32 = crc ? hashes.Crc32 : null
            };
        }

        private static GameFile File(params GameFilePart[] parts)
        {
            return new GameFile { Id = 3, PlatformReleaseId = 1, RelativePath = parts[0].RelativePath, Parts = parts.ToList() };
        }

        private GameFile Verify(GameFile file, bool hashMissing = false)
        {
            Subject.Verify(file, _release, hashMissing);

            return file;
        }

        [Test]
        public void should_be_not_checked_when_platform_has_no_dat()
        {
            _dats.Clear();

            var file = Verify(File(Part("Alpha Quest (World).sfc", Content("a"))));

            file.Verification.Should().Be(VerificationStatus.NotChecked);
            file.VerifiedAgainst.Should().Be("No DAT added for Super Nintendo Entertainment System");
            Mocker.GetMock<IGameFileRepository>().Verify(s => s.SetFields(file, It.IsAny<Expression<Func<GameFile, object>>[]>()), Times.Once());
        }

        [Test]
        public void should_not_use_dats_of_other_platforms()
        {
            _dats[0].PlatformId = "gb";
            GivenDatRom("Alpha Quest (World)", "Alpha Quest (World).sfc", Content("a"));

            Verify(File(Part("Alpha Quest (World).sfc", Content("a")))).Verification.Should().Be(VerificationStatus.NotChecked);
        }

        [Test]
        public void should_match_by_sha1()
        {
            GivenDatRom("Alpha Quest (World)", "Alpha Quest (World).sfc", Content("a"));

            var file = Verify(File(Part("renamed.sfc", Content("a"))));

            file.Verification.Should().Be(VerificationStatus.Matched);
            file.VerifiedAgainst.Should().Be("Nintendo - Super Nintendo Entertainment System: Alpha Quest (World)");
        }

        [Test]
        public void should_match_by_md5_when_dat_has_no_sha1()
        {
            GivenDatRom("Alpha Quest (World)", "Alpha Quest (World).sfc", Content("a"), sha1: false);

            Verify(File(Part("x.sfc", Content("a")))).Verification.Should().Be(VerificationStatus.Matched);
        }

        [Test]
        public void should_match_by_crc_and_size_when_dat_lists_only_crc()
        {
            GivenDatRom("Alpha Quest (World)", "Alpha Quest (World).sfc", Content("a"), sha1: false, md5: false);

            Verify(File(Part("x.sfc", Content("a")))).Verification.Should().Be(VerificationStatus.Matched);
        }

        [Test]
        public void should_not_match_by_crc_when_size_differs()
        {
            var rom = GivenDatRom("Alpha Quest (World)", "Alpha Quest (World).sfc", Content("a"), sha1: false, md5: false);
            rom.Size += 1;

            Verify(File(Part("x.sfc", Content("a")))).Verification.Should().Be(VerificationStatus.NoReference);
        }

        [Test]
        public void should_match_file_with_only_crc_against_dat_with_all_hashes()
        {
            GivenDatRom("Alpha Quest (World)", "Alpha Quest (World).sfc", Content("a"));

            Verify(File(Part("x.sfc", Content("a"), sha1: false, md5: false))).Verification.Should().Be(VerificationStatus.Matched);
        }

        [Test]
        public void should_not_match_on_crc_alone_when_both_sides_have_a_stronger_hash()
        {
            // Same CRC and size, different SHA1: a CRC collision must not count as verified.
            var rom = GivenDatRom("Alpha Quest (World)", "Other Name.sfc", Content("a"));
            rom.Sha1 = new string('f', 40);
            rom.Md5 = new string('f', 32);

            Verify(File(Part("x.sfc", Content("a")))).Verification.Should().Be(VerificationStatus.NoReference);
        }

        [Test]
        public void should_be_mismatch_when_a_same_named_dat_rom_has_a_different_hash()
        {
            GivenDatRom("Alpha Quest (World)", "Alpha Quest (World).sfc", Content("original"));

            var file = Verify(File(Part("Alpha Quest (World).sfc", Content("hacked"))));

            file.Verification.Should().Be(VerificationStatus.Mismatch);
            file.VerifiedAgainst.Should().Be("Checksum differs from Alpha Quest (World)");
        }

        [Test]
        public void should_be_no_reference_when_not_in_dat()
        {
            GivenDatRom("Alpha Quest (World)", "Alpha Quest (World).sfc", Content("a"));

            var file = Verify(File(Part("Homebrew.sfc", Content("homebrew"))));

            file.Verification.Should().Be(VerificationStatus.NoReference);
            file.VerifiedAgainst.Should().Be("Not in Nintendo - Super Nintendo Entertainment System");
        }

        [Test]
        public void should_note_bad_dumps()
        {
            GivenDatRom("Alpha Quest (World)", "Alpha Quest (World).sfc", Content("a"), status: DatRomStatus.BadDump);

            var file = Verify(File(Part("Alpha Quest (World).sfc", Content("a"))));

            file.Verification.Should().Be(VerificationStatus.Matched);
            file.VerifiedAgainst.Should().EndWith("(listed as a bad dump)");
        }

        [TestCase(".chd")]
        [TestCase(".RVZ")]
        [TestCase(".pbp")]
        public void should_be_no_reference_for_compressed_disc_images(string extension)
        {
            _release.PlatformId = "psx";
            _dats[0].PlatformId = "psx";

            var file = Verify(File(Part("Beta Racer (Europe)" + extension, Content("b"), GameFilePartRole.DiscImage)));

            file.Verification.Should().Be(VerificationStatus.NoReference);
            file.VerifiedAgainst.Should().Contain("can't be compared");
        }

        [Test]
        public void should_ignore_playlists_and_other_parts()
        {
            _release.PlatformId = "psx";
            _dats[0].PlatformId = "psx";
            GivenDatRom("Beta Racer (Europe) (Disc 1)", "Beta Racer (Europe) (Disc 1).bin", Content("d1"));
            GivenDatRom("Beta Racer (Europe) (Disc 2)", "Beta Racer (Europe) (Disc 2).bin", Content("d2"));

            var file = Verify(File(Part("Beta Racer (Europe).m3u", Content("playlist"), GameFilePartRole.Playlist),
                                   Part("Beta Racer (Europe) (Disc 1).bin", Content("d1"), GameFilePartRole.DiscImage),
                                   Part("Beta Racer (Europe) (Disc 2).bin", Content("d2"), GameFilePartRole.DiscImage),
                                   Part("readme.txt", Content("readme"), GameFilePartRole.Other)));

            file.Verification.Should().Be(VerificationStatus.Matched);
            file.VerifiedAgainst.Should().Be("Nintendo - Super Nintendo Entertainment System: Beta Racer (Europe) (Disc 1), Beta Racer (Europe) (Disc 2)");
        }

        [Test]
        public void should_need_every_required_part_to_match()
        {
            GivenDatRom("Beta Racer (Europe) (Disc 1)", "Beta Racer (Europe) (Disc 1).bin", Content("d1"));

            var file = Verify(File(Part("Beta Racer (Europe) (Disc 1).bin", Content("d1"), GameFilePartRole.DiscImage),
                                   Part("Beta Racer (Europe) (Disc 2).bin", Content("d2"), GameFilePartRole.DiscImage)));

            file.Verification.Should().Be(VerificationStatus.NoReference);
        }

        [Test]
        public void should_not_require_cue_sheet_to_match()
        {
            GivenDatRom("Beta Racer (Europe)", "Beta Racer (Europe) (Track 1).bin", Content("t1"));
            GivenDatRom("Beta Racer (Europe)", "Beta Racer (Europe).cue", Content("original cue"));

            var file = Verify(File(Part("Beta Racer (Europe).cue", Content("rewritten cue"), GameFilePartRole.CueSheet),
                                   Part("Beta Racer (Europe) (Track 1).bin", Content("t1"), GameFilePartRole.Track)));

            file.Verification.Should().Be(VerificationStatus.Matched);
        }

        [Test]
        public void should_be_not_checked_when_only_a_cue_sheet_is_left()
        {
            var file = Verify(File(Part("Beta Racer (Europe).cue", Content("cue"), GameFilePartRole.CueSheet),
                                   Part("Beta Racer (Europe).m3u", Content("m3u"), GameFilePartRole.Playlist)));

            file.Verification.Should().Be(VerificationStatus.NotChecked);
            file.VerifiedAgainst.Should().Be("No game files to check");
        }

        [Test]
        public void should_be_not_checked_when_hashes_are_missing()
        {
            GivenDatRom("Alpha Quest (World)", "Alpha Quest (World).sfc", Content("a"));

            var file = Verify(File(Part("Alpha Quest (World).sfc", null)));

            file.Verification.Should().Be(VerificationStatus.NotChecked);
            file.VerifiedAgainst.Should().Be("Checksums not calculated yet");
        }

        [Test]
        public void should_hash_files_on_disk_when_asked()
        {
            var content = Content("on disk");
            GivenDatRom("Alpha Quest (World)", "Alpha Quest (World).sfc", content);
            System.IO.File.WriteAllBytes(Path.Combine(_basePath, "Alpha Quest (World).sfc"), content);

            var part = Part("Alpha Quest (World).sfc", null);
            part.Size = content.Length;
            var file = Verify(File(part), hashMissing: true);

            file.Verification.Should().Be(VerificationStatus.Matched);
            part.Sha1.Should().Be(Hash(content).Sha1);
            part.Crc32.Should().Be(Hash(content).Crc32);
        }

        [Test]
        public void should_check_kept_archive_by_the_crc_of_its_entry()
        {
            var content = Content("zipped rom");
            GivenDatRom("Alpha Quest (World)", "Alpha Quest (World).sfc", content);

            var zipPath = Path.Combine(_basePath, "Alpha Quest (World).zip");

            using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            {
                using var entry = zip.CreateEntry("Alpha Quest (World).sfc").Open();
                entry.Write(content, 0, content.Length);
            }

            // The archive's own hashes are not in the DAT; only its entry is.
            var file = Verify(File(Part("Alpha Quest (World).zip", System.IO.File.ReadAllBytes(zipPath))));

            file.Verification.Should().Be(VerificationStatus.Matched);
            file.VerifiedAgainst.Should().Be("Nintendo - Super Nintendo Entertainment System: Alpha Quest (World)");
        }

        [Test]
        public void should_report_mismatch_for_kept_archive_with_modified_entry()
        {
            GivenDatRom("Alpha Quest (World)", "Alpha Quest (World).sfc", Content("original"));

            var zipPath = Path.Combine(_basePath, "Alpha Quest (World).zip");

            using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            {
                using var entry = zip.CreateEntry("Alpha Quest (World).sfc").Open();
                var content = Content("patched");
                entry.Write(content, 0, content.Length);
            }

            var file = Verify(File(Part("Alpha Quest (World).zip", System.IO.File.ReadAllBytes(zipPath))));

            file.Verification.Should().Be(VerificationStatus.Mismatch);
        }

        [Test]
        public void should_not_undo_import_when_check_fails()
        {
            Mocker.GetMock<IDatFileRepository>().Setup(s => s.GetByPlatform(It.IsAny<string>())).Throws(new InvalidOperationException("db gone"));

            var file = File(Part("Alpha Quest (World).sfc", Content("a")));

            Assert.DoesNotThrow(() => Subject.Handle(new GameImportedEvent { GameFile = file, PlatformRelease = _release }));

            file.Verification.Should().Be(VerificationStatus.NotChecked);
            ExceptionVerification.ExpectedWarns(1);
        }

        [Test]
        public void should_verify_imported_file()
        {
            GivenDatRom("Alpha Quest (World)", "Alpha Quest (World).sfc", Content("a"));
            var file = File(Part("Alpha Quest (World).sfc", Content("a")));

            Subject.Handle(new GameImportedEvent { GameFile = file, PlatformRelease = _release });

            file.Verification.Should().Be(VerificationStatus.Matched);
        }

        [Test]
        public void should_queue_check_of_changed_platforms()
        {
            Subject.Handle(new DatFilesChangedEvent(new[] { "snes", null, "snes", "gb" }));

            Mocker.GetMock<IManageCommandQueue>()
                  .Verify(s => s.Push(It.Is<VerifyGameFilesCommand>(c => c.PlatformIds.SequenceEqual(new[] { "snes", "gb" })), It.IsAny<CommandPriority>(), It.IsAny<CommandTrigger>()), Times.Once());
        }

        [Test]
        public void should_not_queue_check_when_no_platforms_changed()
        {
            Subject.Handle(new DatFilesChangedEvent(new string[] { null }));

            Mocker.GetMock<IManageCommandQueue>()
                  .Verify(s => s.Push(It.IsAny<VerifyGameFilesCommand>(), It.IsAny<CommandPriority>(), It.IsAny<CommandTrigger>()), Times.Never());
        }

        [Test]
        public void should_check_only_files_of_requested_platforms()
        {
            var gbRelease = new PlatformRelease { Id = 2, GameId = 11, PlatformId = "gb" };
            var snesFile = File(Part("Alpha Quest (World).sfc", Content("a")));
            var gbFile = File(Part("Gamma (World).gb", Content("g")));
            gbFile.Id = 4;

            GivenDatRom("Alpha Quest (World)", "Alpha Quest (World).sfc", Content("a"));

            Mocker.GetMock<IPlatformReleaseService>().Setup(s => s.GetAll()).Returns(new List<PlatformRelease> { _release, gbRelease });
            Mocker.GetMock<IGameFileRepository>().Setup(s => s.GetByPlatformReleaseId(1)).Returns(new List<GameFile> { snesFile });
            Mocker.GetMock<IGameFileRepository>().Setup(s => s.GetByPlatformReleaseId(2)).Returns(new List<GameFile> { gbFile });

            Subject.Execute(new VerifyGameFilesCommand { PlatformIds = new List<string> { "snes" } });

            snesFile.Verification.Should().Be(VerificationStatus.Matched);
            Mocker.GetMock<IGameFileRepository>().Verify(s => s.GetByPlatformReleaseId(2), Times.Never());
        }

        [Test]
        public void should_carry_on_when_a_file_cannot_be_read()
        {
            var first = File(Part("Alpha Quest (World).sfc", null));
            var second = File(Part("Beta (World).sfc", Content("b")));
            second.Id = 4;
            GivenDatRom("Beta (World)", "Beta (World).sfc", Content("b"));

            var hasher = new Mock<IFileHasher>();
            hasher.Setup(s => s.Hash(It.IsAny<string>())).Throws(new IOException("locked"));
            Mocker.SetConstant(hasher.Object);
            System.IO.File.WriteAllBytes(Path.Combine(_basePath, "Alpha Quest (World).sfc"), Content("a"));

            Mocker.GetMock<IPlatformReleaseService>().Setup(s => s.GetAll()).Returns(new List<PlatformRelease> { _release });
            Mocker.GetMock<IGameFileRepository>().Setup(s => s.GetByPlatformReleaseId(1)).Returns(new List<GameFile> { first, second });

            Subject.Execute(new VerifyGameFilesCommand());

            second.Verification.Should().Be(VerificationStatus.Matched);
            ExceptionVerification.ExpectedWarns(1);
        }
    }
}
