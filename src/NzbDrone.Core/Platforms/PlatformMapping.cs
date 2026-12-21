using NzbDrone.Core.Datastore;

namespace NzbDrone.Core.Platforms
{
    // A user override of a built-in platform's folder names, e.g. a RomM install that uses "psx"
    // where Gamarr would use "ps", or a custom folder for the Custom organisation preset.
    public class PlatformMapping : ModelBase
    {
        public string PlatformId { get; set; }
        public string EmuDeckFolder { get; set; }
        public string RomMSlug { get; set; }
        public string CustomFolder { get; set; }
    }
}
