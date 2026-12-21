using System;
using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.Messaging.Events;

namespace NzbDrone.Core.Games.Verification
{
    public enum DatSource
    {
        Other = 0,
        NoIntro = 1,
        Redump = 2,
        Tosec = 3
    }

    public enum DatRomStatus
    {
        Good = 0,
        BadDump = 1,
        NoDump = 2,
        Verified = 3
    }

    // A DAT that someone added: the checksums of known dumps for one platform.
    public class DatFile : ModelBase
    {
        public string Name { get; set; }
        public string Description { get; set; }
        public string Version { get; set; }
        public string Author { get; set; }
        public string Homepage { get; set; }
        public DatSource Source { get; set; }

        // Null until the DAT's platform is recognised or chosen; such DATs are not used for checking.
        public string PlatformId { get; set; }
        public string FileName { get; set; }

        // Set for DATs read from the DAT folder, so a changed file replaces its earlier import.
        public string SourcePath { get; set; }
        public DateTime? SourceModified { get; set; }
        public int GameCount { get; set; }
        public int RomCount { get; set; }
        public DateTime Added { get; set; }
    }

    public class DatRom : ModelBase
    {
        public int DatFileId { get; set; }
        public string GameName { get; set; }
        public string Name { get; set; }
        public long Size { get; set; }
        public string Crc32 { get; set; }
        public string Md5 { get; set; }
        public string Sha1 { get; set; }
        public DatRomStatus Status { get; set; }
    }

    public interface IDatFileRepository : IBasicRepository<DatFile>
    {
        List<DatFile> GetByPlatform(string platformId);
    }

    public class DatFileRepository : BasicRepository<DatFile>, IDatFileRepository
    {
        public DatFileRepository(IMainDatabase database, IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }

        public List<DatFile> GetByPlatform(string platformId) => Query(d => d.PlatformId == platformId);
    }

    public interface IDatRomRepository : IBasicRepository<DatRom>
    {
        List<DatRom> FindBySha1(IEnumerable<int> datFileIds, IEnumerable<string> sha1);
        List<DatRom> FindByMd5(IEnumerable<int> datFileIds, IEnumerable<string> md5);
        List<DatRom> FindByCrc32(IEnumerable<int> datFileIds, IEnumerable<string> crc32);
        List<DatRom> FindByName(IEnumerable<int> datFileIds, IEnumerable<string> names);
        void DeleteByDatFileId(int datFileId);
    }

    public class DatRomRepository : BasicRepository<DatRom>, IDatRomRepository
    {
        public DatRomRepository(IMainDatabase database, IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }

        public List<DatRom> FindBySha1(IEnumerable<int> datFileIds, IEnumerable<string> sha1)
        {
            var ids = datFileIds.ToList();
            var values = sha1.Where(v => v != null).Distinct().ToList();

            return values.Any() ? Query(r => ids.Contains(r.DatFileId) && values.Contains(r.Sha1)) : new List<DatRom>();
        }

        public List<DatRom> FindByMd5(IEnumerable<int> datFileIds, IEnumerable<string> md5)
        {
            var ids = datFileIds.ToList();
            var values = md5.Where(v => v != null).Distinct().ToList();

            return values.Any() ? Query(r => ids.Contains(r.DatFileId) && values.Contains(r.Md5)) : new List<DatRom>();
        }

        public List<DatRom> FindByCrc32(IEnumerable<int> datFileIds, IEnumerable<string> crc32)
        {
            var ids = datFileIds.ToList();
            var values = crc32.Where(v => v != null).Distinct().ToList();

            return values.Any() ? Query(r => ids.Contains(r.DatFileId) && values.Contains(r.Crc32)) : new List<DatRom>();
        }

        public List<DatRom> FindByName(IEnumerable<int> datFileIds, IEnumerable<string> names)
        {
            var ids = datFileIds.ToList();
            var values = names.Where(v => v != null).Distinct().ToList();

            return values.Any() ? Query(r => ids.Contains(r.DatFileId) && values.Contains(r.Name)) : new List<DatRom>();
        }

        public void DeleteByDatFileId(int datFileId) => Delete(r => r.DatFileId == datFileId);
    }
}
