using System;
using System.Collections.Generic;
using System.Linq;
using NLog;
using NzbDrone.Common.Extensions;
using NzbDrone.Common.Instrumentation.Extensions;
using NzbDrone.Common.Serializer;
using NzbDrone.Core.DecisionEngine.Specifications;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.IndexerSearch.Definitions;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Platforms;

namespace NzbDrone.Core.DecisionEngine
{
    public interface IMakeDownloadDecision
    {
        List<DownloadDecision> GetRssDecision(List<ReleaseInfo> reports, bool pushedRelease = false);
        List<DownloadDecision> GetSearchDecision(List<ReleaseInfo> reports, GameSearchCriteria searchCriteria);

        // The user chose the platform release for this release: it is grabbed as that, whatever the match engine says.
        RemoteGame Override(ReleaseInfo report, PlatformRelease platformRelease, ReleaseSourceType releaseSource);
    }

    public class DownloadDecisionMaker : IMakeDownloadDecision
    {
        private readonly IEnumerable<IDownloadDecisionEngineSpecification> _specifications;
        private readonly IGameReleaseParser _releaseParser;
        private readonly IGameReleaseMatcher _matcher;
        private readonly IGameService _gameService;
        private readonly IPlatformReleaseService _platformReleaseService;
        private readonly IPlatformRegistry _platformRegistry;
        private readonly IRemoteGameBuilder _remoteGameBuilder;
        private readonly Logger _logger;

        public DownloadDecisionMaker(IEnumerable<IDownloadDecisionEngineSpecification> specifications,
                                     IGameReleaseParser releaseParser,
                                     IGameReleaseMatcher matcher,
                                     IGameService gameService,
                                     IPlatformReleaseService platformReleaseService,
                                     IPlatformRegistry platformRegistry,
                                     IRemoteGameBuilder remoteGameBuilder,
                                     Logger logger)
        {
            _specifications = specifications;
            _releaseParser = releaseParser;
            _matcher = matcher;
            _gameService = gameService;
            _platformReleaseService = platformReleaseService;
            _platformRegistry = platformRegistry;
            _remoteGameBuilder = remoteGameBuilder;
            _logger = logger;
        }

        public List<DownloadDecision> GetRssDecision(List<ReleaseInfo> reports, bool pushedRelease = false)
        {
            return GetDecisions(reports, pushedRelease).ToList();
        }

        public List<DownloadDecision> GetSearchDecision(List<ReleaseInfo> reports, GameSearchCriteria searchCriteria)
        {
            return GetDecisions(reports, false, searchCriteria).ToList();
        }

        public RemoteGame Override(ReleaseInfo report, PlatformRelease platformRelease, ReleaseSourceType releaseSource)
        {
            return _remoteGameBuilder.Build(report, platformRelease, null, releaseSource, true);
        }

        private IEnumerable<DownloadDecision> GetDecisions(List<ReleaseInfo> reports, bool pushedRelease, GameSearchCriteria searchCriteria = null)
        {
            if (reports.Any())
            {
                _logger.ProgressInfo("Processing {0} releases", reports.Count);
            }
            else
            {
                _logger.ProgressInfo("No results found");
                yield break;
            }

            // Every release is matched against the whole library, so a release for a different game the user
            // also has (or a game sharing the title on another platform) is recognised as such.
            var platformReleases = _platformReleaseService.GetAll();
            var gameIds = platformReleases.Select(r => r.GameId).ToHashSet();
            var games = _gameService.GetAllGames().Where(g => gameIds.Contains(g.Id)).ToList();
            var gamesById = games.ToDictionary(g => g.Id);

            var reportNumber = 1;

            foreach (var report in reports)
            {
                DownloadDecision decision;
                _logger.ProgressTrace("Processing release {0}/{1}", reportNumber, reports.Count);
                _logger.Debug("Processing release '{0}' from '{1}'", report.Title, report.Indexer);

                var releaseSource = GetReleaseSource(pushedRelease, searchCriteria);

                try
                {
                    decision = GetDecision(report, releaseSource, games, platformReleases, gamesById, new ReleaseDecisionInformation(pushedRelease, searchCriteria));
                }
                catch (Exception e)
                {
                    _logger.Error(e, "Couldn't process release.");

                    var remoteGame = new RemoteGame { Release = report, ReleaseSource = releaseSource };

                    decision = new DownloadDecision(remoteGame, new DownloadRejection(DownloadRejectionReason.Error, "Unexpected error processing release"));
                }

                reportNumber++;

                if (decision.Rejections.Any())
                {
                    _logger.Debug("Release '{0}' from '{1}' rejected for the following reasons: {2}", report.Title, report.Indexer, string.Join(", ", decision.Rejections));
                }
                else
                {
                    _logger.Debug("Release '{0}' from '{1}' accepted", report.Title, report.Indexer);
                }

                yield return decision;
            }
        }

        private DownloadDecision GetDecision(ReleaseInfo report,
                                             ReleaseSourceType releaseSource,
                                             List<Game> games,
                                             List<PlatformRelease> platformReleases,
                                             Dictionary<int, Game> gamesById,
                                             ReleaseDecisionInformation information)
        {
            var parsed = _releaseParser.Parse(report.Title);

            var remoteGame = new RemoteGame
            {
                Release = report,
                ParsedRelease = parsed,
                Languages = parsed.Languages,
                Quality = RomQualityParser.Parse(parsed, parsed.PlatformId),
                ReleaseSource = releaseSource
            };

            if (parsed.Title.IsNullOrWhiteSpace())
            {
                return new DownloadDecision(remoteGame, new DownloadRejection(DownloadRejectionReason.UnableToParse, "Unable to parse release"));
            }

            var match = _matcher.Match(parsed, games, platformReleases, KnownPlatforms(report, information.SearchCriteria));
            remoteGame.Match = match;

            if (!match.IsMatch)
            {
                return new DownloadDecision(remoteGame, MatchRejection(match));
            }

            remoteGame.PlatformRelease = match.PlatformRelease;
            remoteGame.Game = gamesById.GetValueOrDefault(match.PlatformRelease.GameId) ?? match.Game;
            remoteGame.GameRequested = information.SearchCriteria?.PlatformRelease?.Id == match.PlatformRelease.Id;
            remoteGame.DownloadAllowed = true;

            _remoteGameBuilder.Augment(remoteGame);

            _logger.Trace("Custom Format Score of '{0}' [{1}] calculated for '{2}'", remoteGame.CustomFormatScore, remoteGame.CustomFormats?.ConcatToString(), report.Title);

            return GetDecisionForReport(remoteGame, information);
        }

        private List<string> KnownPlatforms(ReleaseInfo report, GameSearchCriteria searchCriteria)
        {
            var platforms = _platformRegistry.FindByNewznabCategories(report.Categories);

            // A search for one platform release only finds releases for its platform when the indexer was asked
            // for that platform's own category.
            if (!platforms.Any() && searchCriteria?.Categories.Any() == true && report.Categories.Any(searchCriteria.Categories.Contains))
            {
                platforms.Add(searchCriteria.PlatformRelease.PlatformId);
            }

            return platforms;
        }

        private static DownloadRejection MatchRejection(GameReleaseMatch match)
        {
            var message = match.Rejections.FirstOrDefault() ?? "Unknown game";

            if (match.IsAmbiguous)
            {
                return new DownloadRejection(DownloadRejectionReason.AmbiguousMatch, message);
            }

            if (match.PlatformRelease != null)
            {
                // Matched a game, but the release is not the game itself (soundtrack, manual, hack...).
                return new DownloadRejection(DownloadRejectionReason.NotGameContent, message);
            }

            return new DownloadRejection(DownloadRejectionReason.UnknownGame, message);
        }

        private DownloadDecision GetDecisionForReport(RemoteGame remoteGame, ReleaseDecisionInformation information)
        {
            var reasons = Array.Empty<DownloadRejection>();

            foreach (var specifications in _specifications.GroupBy(v => v.Priority).OrderBy(v => v.Key))
            {
                reasons = specifications.Select(c => EvaluateSpec(c, remoteGame, information))
                                        .Where(c => c != null)
                                        .ToArray();

                if (reasons.Any())
                {
                    break;
                }
            }

            return new DownloadDecision(remoteGame, reasons.ToArray());
        }

        private DownloadRejection EvaluateSpec(IDownloadDecisionEngineSpecification spec, RemoteGame remoteGame, ReleaseDecisionInformation information)
        {
            try
            {
                var result = spec.IsSatisfiedBy(remoteGame, information);

                if (!result.Accepted)
                {
                    return new DownloadRejection(result.Reason, result.Message, spec.Type);
                }
            }
            catch (Exception e)
            {
                e.Data.Add("report", remoteGame.Release.ToJson());
                e.Data.Add("parsed", remoteGame.ParsedRelease.ToJson());
                _logger.Error(e, "Couldn't evaluate decision on {0}", remoteGame.Release.Title);
                return new DownloadRejection(DownloadRejectionReason.DecisionError, $"{spec.GetType().Name}: {e.Message}");
            }

            return null;
        }

        private static ReleaseSourceType GetReleaseSource(bool pushedRelease, GameSearchCriteria searchCriteria)
        {
            if (searchCriteria == null)
            {
                return pushedRelease ? ReleaseSourceType.ReleasePush : ReleaseSourceType.Rss;
            }

            if (searchCriteria.InteractiveSearch)
            {
                return ReleaseSourceType.InteractiveSearch;
            }

            return searchCriteria.UserInvokedSearch ? ReleaseSourceType.UserInvokedSearch : ReleaseSourceType.Search;
        }
    }
}
