using NzbDrone.Core.Datastore;

namespace NzbDrone.Core.Platforms
{
    // A user override of a built-in platform's folder names, e.g. a RomM install that uses "psx" where Gamarr
    // would use "ps". CustomFolder is not used: the Custom layout builds folders from its template.
    public class PlatformMapping : ModelBase
    {
        public string PlatformId { get; set; }
        public string EmuDeckFolder { get; set; }
        public string RomMSlug { get; set; }
        public string CustomFolder { get; set; }
    }
}
