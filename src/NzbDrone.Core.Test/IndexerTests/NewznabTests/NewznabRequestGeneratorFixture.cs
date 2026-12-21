using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.Indexers;
using NzbDrone.Core.Indexers.Newznab;
using NzbDrone.Core.IndexerSearch.Definitions;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.IndexerTests.NewznabTests
{
    public class NewznabRequestGeneratorFixture : CoreTest<NewznabRequestGenerator>
    {
        private GameSearchCriteria _searchCriteria;
        private NewznabCapabilities _capabilities;

        [SetUp]
        public void SetUp()
        {
            Subject.Definition = new IndexerDefinition
            {
                Name = "Newznab"
            };

            Subject.Settings = new NewznabSettings()
            {
                BaseUrl = "http://127.0.0.1:1234/",
                Categories = new[] { 1000, 4050 },
                ApiKey = "abcd",
            };

            _searchCriteria = new GameSearchCriteria
            {
                Queries = new List<string> { "Super Mario 64", "Super Mario 64 N64" },
                Categories = new List<int> { 1080 }
            };

            _capabilities = new NewznabCapabilities();

            Mocker.GetMock<INewznabCapabilitiesProvider>()
                .Setup(v => v.GetCapabilities(It.IsAny<NewznabSettings>()))
                .Returns(_capabilities);
        }

        private void GivenOfferedCategories(params int[] subcategories)
        {
            _capabilities.Categories = new List<NewznabCategory>
            {
                new NewznabCategory
                {
                    Id = 1000,
                    Name = "Console",
                    Subcategories = subcategories.Select(c => new NewznabCategory { Id = c, Name = c.ToString() }).ToList()
                },
                new NewznabCategory { Id = 4000, Name = "PC", Subcategories = new List<NewznabCategory> { new NewznabCategory { Id = 4050, Name = "Games" } } }
            };
        }

        private static string CategoriesOf(IndexerRequest request)
        {
            return request.Url.Query.Split('&').Single(p => p.StartsWith("cat=") || p.StartsWith("?cat=")).Split('=')[1];
        }

        [Test]
        public void should_use_all_configured_categories_for_rss()
        {
            var results = Subject.GetRecentRequests();

            results.GetAllTiers().Should().HaveCount(1);

            var page = results.GetAllTiers().First().First();

            page.Url.Query.Should().Contain("t=search");
            page.Url.Query.Should().Contain("cat=1000,4050");
            page.Url.Query.Should().NotContain("&q=");
        }

        [Test]
        public void should_return_subsequent_pages()
        {
            var results = Subject.GetSearchRequests(_searchCriteria);

            var pages = results.GetAllTiers().First().Take(3).ToList();

            pages[0].Url.FullUri.Should().Contain("&offset=0&");
            pages[1].Url.FullUri.Should().Contain("&offset=100&");
            pages[2].Url.FullUri.Should().Contain("&offset=200&");
        }

        [Test]
        public void should_not_get_unlimited_pages()
        {
            var results = Subject.GetSearchRequests(_searchCriteria);

            var pages = results.GetAllTiers().First().Take(500).ToList();

            pages.Count.Should().BeLessThan(500);
        }

        [Test]
        public void should_make_one_request_chain_per_query_with_q_parameter()
        {
            var results = Subject.GetSearchRequests(_searchCriteria);

            var chains = results.GetAllTiers().ToList();
            chains.Should().HaveCount(2);

            chains[0].First().Url.Query.Should().Contain("&q=Super%20Mario%2064");
            chains[0].First().Url.Query.Should().NotContain("N64");
            chains[1].First().Url.Query.Should().Contain("&q=Super%20Mario%2064%20N64");
        }

        [Test]
        public void should_replace_plus_with_space_in_query()
        {
            _searchCriteria.Queries = new List<string> { "Mario+Luigi" };

            var results = Subject.GetSearchRequests(_searchCriteria);

            results.GetAllTiers().Single().First().Url.Query.Should().Contain("&q=Mario%20Luigi");
        }

        [Test]
        public void should_not_search_if_indexer_does_not_support_q()
        {
            _capabilities.SupportedSearchParameters = new[] { "rid" };

            var results = Subject.GetSearchRequests(_searchCriteria);

            results.Tiers.Should().Be(1);
            results.GetAllTiers().Should().BeEmpty();
        }

        [Test]
        public void should_narrow_to_platform_category_offered_by_indexer_and_within_configured_parent()
        {
            GivenOfferedCategories(1010, 1080);

            var results = Subject.GetSearchRequests(_searchCriteria);

            CategoriesOf(results.GetAllTiers().First().First()).Should().Be("1080");
        }

        [Test]
        public void should_narrow_to_platform_category_when_indexer_does_not_report_categories()
        {
            _capabilities.Categories = new List<NewznabCategory>();

            Subject.SearchCategories(new[] { 1080 }).Should().BeEquivalentTo(new[] { 1080 });
        }

        [Test]
        public void should_fall_back_to_configured_categories_when_indexer_does_not_offer_platform_category()
        {
            GivenOfferedCategories(1010);

            var results = Subject.GetSearchRequests(_searchCriteria);

            CategoriesOf(results.GetAllTiers().First().First()).Should().Be("1000,4050");
        }

        [Test]
        public void should_fall_back_to_configured_categories_when_platform_category_is_not_configured()
        {
            Subject.Settings.Categories = new[] { 4050 };
            GivenOfferedCategories(1080);

            Subject.SearchCategories(new[] { 1080 }).Should().BeEquivalentTo(new[] { 4050 });
        }

        [Test]
        public void should_keep_platform_category_configured_directly()
        {
            Subject.Settings.Categories = new[] { 1080 };
            GivenOfferedCategories(1080);

            Subject.SearchCategories(new[] { 1080, 1010 }).Should().BeEquivalentTo(new[] { 1080 });
        }

        [Test]
        public void should_use_configured_categories_when_platform_has_no_categories()
        {
            GivenOfferedCategories(1080);

            Subject.SearchCategories(new List<int>()).Should().BeEquivalentTo(new[] { 1000, 4050 });
            Subject.SearchCategories(null).Should().BeEquivalentTo(new[] { 1000, 4050 });
        }

        [Test]
        public void should_not_make_requests_when_no_categories_configured()
        {
            Subject.Settings.Categories = new int[0];

            var results = Subject.GetSearchRequests(_searchCriteria);

            results.GetAllTiers().SelectMany(r => r).Should().BeEmpty();
        }

        [Test]
        public void should_include_api_key()
        {
            var results = Subject.GetSearchRequests(_searchCriteria);

            results.GetAllTiers().First().First().Url.Query.Should().Contain("apikey=abcd");
        }
    }
}
