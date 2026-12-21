using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.Games;

namespace NzbDrone.Core.Notifications.Webhook
{
    public class WebhookGameFile
    {
        public WebhookGameFile()
        {
        }

        public WebhookGameFile(GameFile gameFile, string basePath)
        {
            Id = gameFile.Id;
            RelativePath = gameFile.RelativePath;
            Path = basePath == null ? null : System.IO.Path.Combine(basePath, gameFile.RelativePath);
            Quality = gameFile.Quality?.Quality?.Name;
            QualityVersion = gameFile.Quality?.Revision?.Version ?? 1;
            ReleaseGroup = gameFile.ReleaseGroup;
            SceneName = gameFile.ReleaseName;
            Size = gameFile.Size;
            Regions = gameFile.Regions?.Select(r => r.ToString()).ToList() ?? new List<string>();
            Files = gameFile.Parts.Select(p => new WebhookGameFilePart
            {
                RelativePath = p.RelativePath,
                Size = p.Size,
                Role = p.Role.ToString(),
                DiscNumber = p.DiscNumber,
                Crc32 = p.Crc32,
                Md5 = p.Md5,
                Sha1 = p.Sha1
            }).ToList();
            DateAdded = gameFile.DateAdded;
        }

        public int Id { get; set; }
        public string RelativePath { get; set; }
        public string Path { get; set; }
        public string Quality { get; set; }
        public int QualityVersion { get; set; }
        public string ReleaseGroup { get; set; }
        public string SceneName { get; set; }
        public long Size { get; set; }
        public List<string> Regions { get; set; }
        public List<WebhookGameFilePart> Files { get; set; }
        public System.DateTime DateAdded { get; set; }
    }

    public class WebhookGameFilePart
    {
        public string RelativePath { get; set; }
        public long Size { get; set; }
        public string Role { get; set; }
        public int DiscNumber { get; set; }
        public string Crc32 { get; set; }
        public string Md5 { get; set; }
        public string Sha1 { get; set; }
    }
}
