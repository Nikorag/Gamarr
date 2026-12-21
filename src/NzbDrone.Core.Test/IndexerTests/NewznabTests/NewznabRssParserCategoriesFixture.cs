using System.Collections.Generic;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Indexers.Newznab;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.IndexerTests.NewznabTests
{
    [TestFixture]
    public class NewznabRssParserCategoriesFixture : CoreTest
    {
        [Test]
        public void should_parse_numeric_categories()
        {
            NewznabRssParser.ParseCategories(new[] { "1000", "1080" }).Should().Equal(1000, 1080);
        }

        [Test]
        public void should_trim_values()
        {
            NewznabRssParser.ParseCategories(new[] { " 1010 ", "4050\n" }).Should().Equal(1010, 4050);
        }

        [Test]
        public void should_ignore_non_numeric_and_non_positive_values()
        {
            NewznabRssParser.ParseCategories(new[] { "Console > NDS", "", "0", "-5", "1010" }).Should().Equal(1010);
        }

        [Test]
        public void should_remove_duplicates_keeping_order()
        {
            NewznabRssParser.ParseCategories(new[] { "1080", "1000", "1080" }).Should().Equal(1080, 1000);
        }

        [Test]
        public void should_return_empty_for_no_values()
        {
            NewznabRssParser.ParseCategories(new List<string>()).Should().BeEmpty();
        }
    }
}
