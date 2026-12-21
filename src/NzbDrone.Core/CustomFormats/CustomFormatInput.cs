using System.Collections.Generic;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Parser.Model;

namespace NzbDrone.Core.CustomFormats
{
    public class CustomFormatInput
    {
        public CustomFormatInput()
        {
            Languages = new List<Language>();
        }

        public string ReleaseTitle { get; set; }
        public string ReleaseGroup { get; set; }

        // The game release being scored; the game conditions (region, ROM flag, format, revision) read it.
        public ParsedGameRelease GameRelease { get; set; }
        public long Size { get; set; }
        public IndexerFlags IndexerFlags { get; set; }
        public List<Language> Languages { get; set; }
        public string Filename { get; set; }
    }
}
