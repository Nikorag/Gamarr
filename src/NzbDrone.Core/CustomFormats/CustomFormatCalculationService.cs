using System.Collections.Generic;
using System.IO;
using System.Linq;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Blocklisting;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.History;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Parser.Model;

namespace NzbDrone.Core.CustomFormats
{
    public interface ICustomFormatCalculationService
    {
        List<CustomFormat> ParseCustomFormat(RemoteGame remoteGame, long size);
        List<CustomFormat> ParseCustomFormat(GameFile gameFile);
        List<CustomFormat> ParseCustomFormat(Blocklist blocklist);
        List<CustomFormat> ParseCustomFormat(GameHistory history);
        List<CustomFormat> ParseCustomFormat(string releaseTitle, long size, List<Language> languages, IndexerFlags indexerFlags);
    }

    public class CustomFormatCalculationService : ICustomFormatCalculationService
    {
        private readonly ICustomFormatService _formatService;
        private readonly IGameReleaseParser _releaseParser;

        public CustomFormatCalculationService(ICustomFormatService formatService, IGameReleaseParser releaseParser)
        {
            _formatService = formatService;
            _releaseParser = releaseParser;
        }

        public List<CustomFormat> ParseCustomFormat(RemoteGame remoteGame, long size)
        {
            var input = new CustomFormatInput
            {
                ReleaseTitle = remoteGame.Release.Title,
                ReleaseGroup = remoteGame.ParsedRelease?.ReleaseGroup,
                GameRelease = remoteGame.ParsedRelease,
                Size = size,
                Languages = remoteGame.Languages,
                IndexerFlags = remoteGame.Release?.IndexerFlags ?? 0
            };

            return ParseCustomFormat(input, _formatService.All());
        }

        public List<CustomFormat> ParseCustomFormat(GameFile gameFile)
        {
            var releaseTitle = gameFile.ReleaseName;

            if (releaseTitle.IsNullOrWhiteSpace() && gameFile.OriginalFilePath.IsNotNullOrWhiteSpace())
            {
                releaseTitle = Path.GetFileName(gameFile.OriginalFilePath);
            }

            if (releaseTitle.IsNullOrWhiteSpace())
            {
                releaseTitle = Path.GetFileName(gameFile.RelativePath ?? string.Empty);
            }

            var parsed = _releaseParser.Parse(releaseTitle);

            var input = new CustomFormatInput
            {
                ReleaseTitle = releaseTitle,
                ReleaseGroup = gameFile.ReleaseGroup ?? parsed.ReleaseGroup,
                GameRelease = parsed,
                Size = gameFile.Size,
                Languages = gameFile.Languages.Any() ? gameFile.Languages : parsed.Languages,
                IndexerFlags = gameFile.IndexerFlags,
                Filename = Path.GetFileName(gameFile.RelativePath ?? string.Empty)
            };

            return ParseCustomFormat(input, _formatService.All());
        }

        public List<CustomFormat> ParseCustomFormat(Blocklist blocklist)
        {
            return ParseCustomFormat(blocklist.SourceTitle, blocklist.Size ?? 0, blocklist.Languages, blocklist.IndexerFlags);
        }

        public List<CustomFormat> ParseCustomFormat(GameHistory history)
        {
            long.TryParse(history.Data.GetValueOrDefault("size"), out var size);
            System.Enum.TryParse(history.Data.GetValueOrDefault("indexerFlags"), true, out IndexerFlags indexerFlags);

            return ParseCustomFormat(history.SourceTitle, size, history.Languages, indexerFlags);
        }

        public List<CustomFormat> ParseCustomFormat(string releaseTitle, long size, List<Language> languages, IndexerFlags indexerFlags)
        {
            var parsed = _releaseParser.Parse(releaseTitle);

            var input = new CustomFormatInput
            {
                ReleaseTitle = releaseTitle,
                ReleaseGroup = parsed.ReleaseGroup,
                GameRelease = parsed,
                Size = size,
                Languages = languages?.Any() == true ? languages : parsed.Languages,
                IndexerFlags = indexerFlags
            };

            return ParseCustomFormat(input, _formatService.All());
        }

        private static List<CustomFormat> ParseCustomFormat(CustomFormatInput input, List<CustomFormat> allCustomFormats)
        {
            var matches = new List<CustomFormat>();

            foreach (var customFormat in allCustomFormats)
            {
                var specificationMatches = customFormat.Specifications
                    .GroupBy(t => t.GetType())
                    .Select(g => new SpecificationMatchesGroup
                    {
                        Matches = g.ToDictionary(t => t, t => t.IsSatisfiedBy(input))
                    })
                    .ToList();

                if (specificationMatches.All(x => x.DidMatch))
                {
                    matches.Add(customFormat);
                }
            }

            return matches.OrderBy(x => x.Name).ToList();
        }
    }
}
