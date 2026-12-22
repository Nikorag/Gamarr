using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NzbDrone.Common.Extensions;

namespace NzbDrone.Core.Games.Releases
{
    public class GameReleaseMatch
    {
        public GameReleaseMatch()
        {
            Rejections = new List<string>();
            Candidates = new List<PlatformRelease>();
        }

        public ParsedGameRelease Release { get; set; }
        public Game Game { get; set; }
        public PlatformRelease PlatformRelease { get; set; }

        // 0-100: how sure the matcher is. Only matches at or above AutomaticConfidence are downloaded without a person.
        public int Confidence { get; set; }
        public bool IsAmbiguous { get; set; }

        // Every library entry the release could be, when it is ambiguous.
        public List<PlatformRelease> Candidates { get; set; }
        public List<string> Rejections { get; set; }

        // Set when the release is a DLC or an update of the matched game rather than the game itself.
        public GameReleaseContentType? ComponentType { get; set; }

        // A DLC's name: what follows the game's title in the release name.
        public string ComponentName { get; set; }

        public bool IsMatch => PlatformRelease != null && Rejections.Empty();
        public bool IsAutomatic => IsMatch && Confidence >= GameReleaseMatcher.AutomaticConfidence;
    }

    public interface IGameReleaseMatcher
    {
        // platformIds: platforms the release is known to be for from outside its title (the indexer
        // category, or the platform release being searched for); empty when nothing is known.
        GameReleaseMatch Match(ParsedGameRelease release, IReadOnlyCollection<Game> games, IReadOnlyCollection<PlatformRelease> platformReleases, IReadOnlyCollection<string> platformIds = null);
    }

    // Decides which library platform release, if any, a parsed release is. The rules, in order:
    //   - only games, their DLC and their updates: soundtracks, manuals, packs, BIOS files and the like are refused;
    //   - a DLC's name starts with the game's title, and the rest is the DLC's name; an update names the game
    //     and a version;
    //   - the title must equal the game's title or one of its alternative titles once normalised; a release
    //     with extra words ("Super Mario 64 DS", "Super Mario 64 - Star Road") is a different game;
    //   - the platform must agree: named in the release, given by the indexer category, or the only one the
    //     game is monitored on;
    //   - ROM hacks match only games that are themselves mods;
    //   - when more than one library entry fits, nothing is chosen.
    public class GameReleaseMatcher : IGameReleaseMatcher
    {
        public const int AutomaticConfidence = 80;

        private static readonly Regex LeadingArticleRegex = new(@"^(the|a|an)(?=[a-z0-9])", RegexOptions.Compiled);

        public GameReleaseMatch Match(ParsedGameRelease release, IReadOnlyCollection<Game> games, IReadOnlyCollection<PlatformRelease> platformReleases, IReadOnlyCollection<string> platformIds = null)
        {
            var result = new GameReleaseMatch { Release = release };
            var gamesById = games.ToDictionary(g => g.Id);
            var knownPlatforms = platformIds?.Where(p => p.IsNotNullOrWhiteSpace()).ToHashSet() ?? new HashSet<string>();

            if (release.CleanTitle.IsNullOrWhiteSpace())
            {
                result.Rejections.Add("The release has no title to match");
                return result;
            }

            if (release.PlatformId != null && knownPlatforms.Any() && !knownPlatforms.Contains(release.PlatformId) && release.TitleWithPlatformWord == null)
            {
                result.Rejections.Add($"The release is for {release.PlatformId}, not {string.Join(" or ", knownPlatforms)}");
                return result;
            }

            var found = new List<(PlatformRelease Release, Game Game, int Confidence, bool IsComponent, string ComponentName)>();

            foreach (var (title, platformId, platformHint, penalty, isComponent) in Interpretations(release))
            {
                var cleanTitle = GameTitleNormalizer.Clean(title);

                foreach (var game in games)
                {
                    var (titlePenalty, componentName) = isComponent && release.ContentType == GameReleaseContentType.Dlc
                        ? DlcTitlePenalty(game, title)
                        : (TitlePenalty(game, cleanTitle), null);

                    if (titlePenalty < 0)
                    {
                        continue;
                    }

                    var gameReleases = platformReleases.Where(r => r.GameId == game.Id).ToList();
                    var candidates = gameReleases.Where(r => PlatformAgrees(r.PlatformId, platformId, knownPlatforms)).ToList();

                    foreach (var candidate in candidates)
                    {
                        var confidence = 100 - penalty - titlePenalty;

                        // The platform came from neither the title nor the indexer: only safe when the game is on one platform.
                        if (platformId == null && !knownPlatforms.Any() && candidate.PlatformId != platformHint)
                        {
                            confidence -= 15;
                        }

                        found.Add((candidate, game, confidence, isComponent, componentName));
                    }
                }
            }

            // A game whose own title holds the DLC or update words is read as that game.
            var distinct = found.GroupBy(f => f.Release.Id).Select(g => g.OrderByDescending(f => f.Confidence).ThenBy(f => f.IsComponent).First()).ToList();

            if (distinct.Empty())
            {
                result.Rejections.Add($"No game in the library is called '{release.Title}'{(release.PlatformId != null ? $" on {release.PlatformId}" : string.Empty)}");
                return result;
            }

            distinct = ByEdition(distinct, release);

            if (distinct.Count > 1)
            {
                result.IsAmbiguous = true;
                result.Candidates = distinct.Select(d => d.Release).ToList();
                result.Rejections.Add(distinct.Select(d => d.Game.Id).Distinct().Count() > 1
                    ? $"'{release.Title}' could be any of {distinct.Count} games in the library"
                    : $"'{release.Title}' does not say which platform it is for, and {distinct[0].Game.Title} is in the library on {string.Join(", ", distinct.Select(d => d.Release.PlatformId))}");

                return result;
            }

            var (platformRelease, matchedGame, matchConfidence, matchedComponent, matchedComponentName) = distinct.Single();

            result.Game = matchedGame;
            result.PlatformRelease = platformRelease;
            result.Confidence = Math.Clamp(matchConfidence, 0, 100);

            if (matchedComponent)
            {
                result.ComponentType = release.ContentType;
                result.ComponentName = matchedComponentName;

                if (release.ContentType == GameReleaseContentType.Dlc && matchedComponentName.IsNullOrWhiteSpace())
                {
                    result.Rejections.Add($"The release is DLC of {matchedGame.Title} but does not say which");
                }

                if (release.ContentType == GameReleaseContentType.Update && release.UpdateVersion.IsNullOrWhiteSpace())
                {
                    result.Rejections.Add($"The release is an update of {matchedGame.Title} but does not say which version");
                }
            }
            else if (!release.IsGame && !TitleContainsMarker(matchedGame, release.ContentMarker))
            {
                result.Rejections.Add($"The release is a {release.ContentType.ToString().ToLowerInvariant()}, not the game");
            }

            if (release.Flags.HasFlag(RomReleaseFlags.Hack) && matchedGame.GameType != GameType.Mod)
            {
                result.Rejections.Add("The release is a ROM hack of the game, not the game");
            }

            return result;
        }

        // The ways the release title can be read, with the confidence each costs.
        // PlatformId, when set, must agree; PlatformHint only spares the unknown-platform penalty when it does.
        private static IEnumerable<(string Title, string PlatformId, string PlatformHint, int Penalty, bool IsComponent)> Interpretations(ParsedGameRelease release)
        {
            if (release.IsComponent && release.ComponentTitle.IsNotNullOrWhiteSpace())
            {
                yield return (release.ComponentTitle, release.PlatformId, null, 0, true);
            }

            if (release.TitleWithPlatformWord == null)
            {
                yield return (release.Title, release.PlatformId, null, 0, false);
                yield break;
            }

            // "Super Mario 64 DS": either Super Mario 64 on the DS, or a game called Super Mario 64 DS (probably on the DS).
            yield return (release.Title, release.PlatformId, null, 10, false);
            yield return (release.TitleWithPlatformWord, null, release.PlatformId, 10, false);
        }

        // A DLC release is "<game title> <DLC name>": the longest run of leading words that is the game's title
        // (or an alternative title) is the game, and the rest is the DLC. A DLC release may also shorten the game's
        // title ("The Witcher 3 Hearts of Stone" for The Witcher 3: Wild Hunt), which is less sure.
        // The DLC's name in a DLC release's title, once the game's title is taken off; null when the title does not
        // start with the game's.
        public static string DlcName(Game game, string title)
        {
            return game == null || title.IsNullOrWhiteSpace() ? null : DlcTitlePenalty(game, title).ComponentName;
        }

        private static (int Penalty, string ComponentName) DlcTitlePenalty(Game game, string title)
        {
            var words = title.Split(' ', StringSplitOptions.RemoveEmptyEntries);

            for (var count = words.Length; count >= 1; count--)
            {
                var penalty = TitlePenalty(game, GameTitleNormalizer.Clean(string.Join(" ", words.Take(count))));

                if (penalty >= 0)
                {
                    return (penalty, string.Join(" ", words.Skip(count)));
                }
            }

            for (var count = words.Length - 1; count >= 2; count--)
            {
                var prefix = GameTitleNormalizer.Clean(string.Join(" ", words.Take(count)));

                if (prefix.Length >= 4 && game.CleanTitle.StartsWith(prefix))
                {
                    return (25, string.Join(" ", words.Skip(count)));
                }
            }

            return (-1, null);
        }

        // -1 when the titles differ; otherwise what the way they matched costs in confidence.
        private static int TitlePenalty(Game game, string cleanTitle)
        {
            if (game.CleanTitle == cleanTitle)
            {
                return 0;
            }

            if (game.AlternativeTitles.Any(t => t.CleanTitle == cleanTitle))
            {
                return 10;
            }

            // "Legend of Zelda, The" names drop or move the article.
            var withoutArticle = LeadingArticleRegex.Replace(cleanTitle, string.Empty);

            if (withoutArticle.Length > 0 &&
                (LeadingArticleRegex.Replace(game.CleanTitle, string.Empty) == withoutArticle ||
                 game.AlternativeTitles.Any(t => LeadingArticleRegex.Replace(t.CleanTitle ?? string.Empty, string.Empty) == withoutArticle)))
            {
                return 5;
            }

            return -1;
        }

        private static bool PlatformAgrees(string releasePlatformId, string titlePlatformId, HashSet<string> knownPlatforms)
        {
            if (titlePlatformId != null && releasePlatformId != titlePlatformId)
            {
                return false;
            }

            return knownPlatforms.Empty() || knownPlatforms.Contains(releasePlatformId);
        }

        // Several releases of one game on one platform differ only by edition: pick by the edition the release names.
        private static List<(PlatformRelease Release, Game Game, int Confidence, bool IsComponent, string ComponentName)> ByEdition(List<(PlatformRelease Release, Game Game, int Confidence, bool IsComponent, string ComponentName)> found, ParsedGameRelease release)
        {
            if (found.Count < 2 || found.Select(f => (f.Game.Id, f.Release.PlatformId)).Distinct().Count() > 1)
            {
                return found;
            }

            var edition = GameTitleNormalizer.Clean(release.Edition);
            var byEdition = found.Where(f => GameTitleNormalizer.Clean(f.Release.Edition) == edition).ToList();

            return byEdition.Count == 1 ? byEdition : found;
        }

        private static bool TitleContainsMarker(Game game, string marker)
        {
            var cleanMarker = GameTitleNormalizer.Clean(marker);

            return cleanMarker.IsNotNullOrWhiteSpace() && game.CleanTitle.Contains(cleanMarker);
        }
    }
}
