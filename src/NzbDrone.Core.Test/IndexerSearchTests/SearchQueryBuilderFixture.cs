using System;
using System.Collections.Generic;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Games;
using NzbDrone.Core.IndexerSearch;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.IndexerSearchTests
{
    [TestFixture]
    public class SearchQueryBuilderFixture : CoreTest
    {
        private Game _game;
        private PlatformRelease _platformRelease;
        private PlatformDefinition _platform;

        [SetUp]
        public void Setup()
        {
            _game = new Game { Id = 1, Title = "Super Mario 64", Year = 1996 };
            _platformRelease = new PlatformRelease { Id = 10, GameId = 1, PlatformId = "n64" };
            _platform = new PlatformDefinition { Id = "n64", Name = "Nintendo 64", ShortName = "N64" };
        }

        private List<string> Build(string templates)
        {
            return SearchQueryBuilder.Build(templates, _game, _platformRelease, _platform);
        }

        [Test]
        public void should_use_default_templates_when_none_configured()
        {
            Build(null).Should().Equal("Super Mario 64", "Super Mario 64 N64");
            Build("  ").Should().Equal("Super Mario 64", "Super Mario 64 N64");
        }

        [Test]
        public void should_replace_all_tokens()
        {
            _platformRelease.PreferredRegions = new List<Region> { Region.Usa };

            Build("{Title} {Platform} {PlatformShort} {Region} {Year}").Should().Equal("Super Mario 64 Nintendo 64 N64 USA 1996");
        }

        [Test]
        public void should_match_tokens_case_insensitively()
        {
            Build("{title} {platformshort}").Should().Equal("Super Mario 64 N64");
        }

        [Test]
        public void should_prefer_platform_release_title_and_release_year()
        {
            _platformRelease.Title = "Super Mario 64 Shindou Edition";
            _platformRelease.ReleaseDate = new DateTime(1997, 7, 18);

            Build("{Title} {Year}").Should().Equal("Super Mario 64 Shindou Edition 1997");
        }

        [Test]
        public void should_fall_back_to_platform_name_without_short_name()
        {
            _platform.ShortName = null;

            Build("{Title} {PlatformShort}").Should().Equal("Super Mario 64 Nintendo 64");
        }

        [Test]
        public void should_skip_templates_whose_tokens_have_no_value()
        {
            _game.Year = 0;

            Build("{Title} {Region}\n{Title} {Year}\n{Title}").Should().Equal("Super Mario 64");
        }

        [Test]
        public void should_skip_region_token_for_world_and_unknown_regions()
        {
            _platformRelease.PreferredRegions = new List<Region> { Region.World, Region.Unknown, Region.Europe };

            Build("{Title} {Region}").Should().Equal("Super Mario 64 Europe");
        }

        [Test]
        public void should_use_friendly_region_names()
        {
            _platformRelease.PreferredRegions = new List<Region> { Region.UnitedKingdom };

            Build("{Title} {Region}").Should().Equal("Super Mario 64 UK");
        }

        [Test]
        public void should_skip_templates_with_unknown_tokens()
        {
            Build("{Title} {Developer}\n{Title}").Should().Equal("Super Mario 64");
        }

        [Test]
        public void should_dedupe_queries_case_insensitively()
        {
            Build("{Title}\n{title}\nSUPER MARIO 64").Should().Equal("Super Mario 64");
        }

        [Test]
        public void should_ignore_blank_lines_and_trim_templates()
        {
            Build("\r\n  {Title}  \r\n\r\n\n {Title} {PlatformShort}\n").Should().Equal("Super Mario 64", "Super Mario 64 N64");
        }

        [Test]
        public void should_remove_punctuation_and_replace_ampersand()
        {
            _game.Title = "The Legend of Zelda: Ocarina of Time & Friends!";

            Build("{Title}").Should().Equal("The Legend of Zelda Ocarina of Time and Friends");
        }

        [Test]
        public void should_keep_apostrophes_and_hyphens()
        {
            _game.Title = "Yoshi's Story: Spider-Man";

            Build("{Title}").Should().Equal("Yoshi's Story Spider-Man");
        }

        [Test]
        public void should_skip_platform_tokens_without_platform()
        {
            _platform = null;

            Build("{Title}\n{Title} {PlatformShort}").Should().Equal("Super Mario 64");
        }

        [Test]
        public void unknown_tokens_should_list_tokens_not_supported()
        {
            SearchQueryBuilder.UnknownTokens("{Title} {Developer}\n{title} {Genre} {developer}")
                .Should().BeEquivalentTo(new[] { "{Developer}", "{Genre}" });
        }

        [Test]
        public void unknown_tokens_should_be_empty_for_known_tokens()
        {
            SearchQueryBuilder.UnknownTokens(SearchQueryBuilder.DefaultTemplates + "\n{Platform} {Region} {Year}").Should().BeEmpty();
            SearchQueryBuilder.UnknownTokens(null).Should().BeEmpty();
        }
    }
}
