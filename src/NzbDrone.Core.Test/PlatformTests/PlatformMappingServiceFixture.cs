using System.Collections.Generic;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.PlatformTests
{
    [TestFixture]
    public class PlatformMappingServiceFixture : DbTest<PlatformMappingService, PlatformMapping>
    {
        [SetUp]
        public void Setup()
        {
            Mocker.SetConstant<IPlatformMappingRepository>(Mocker.Resolve<PlatformMappingRepository>());
            Mocker.SetConstant<IPlatformRegistry>(Mocker.Resolve<PlatformRegistry>());
        }

        private void PublishChangesToRegistry()
        {
            // The real registry rebuilds when told the mappings changed.
            Mocker.GetMock<NzbDrone.Core.Messaging.Events.IEventAggregator>()
                  .Setup(s => s.PublishEvent(It.IsAny<PlatformMappingsChangedEvent>()))
                  .Callback<PlatformMappingsChangedEvent>(e => Mocker.Resolve<IPlatformRegistry>().As<PlatformRegistry>().Handle(e));
        }

        [Test]
        public void should_use_an_override_for_the_emudeck_folder()
        {
            PublishChangesToRegistry();

            var platform = Subject.SetFolders("psx", "ps1", null);

            platform.EmuDeckFolder.Should().Be("ps1");
            Mocker.Resolve<IPlatformRegistry>().Get("psx").EmuDeckFolder.Should().Be("ps1");
            Mocker.Resolve<IPlatformRegistry>().FindBuiltIn("psx").EmuDeckFolder.Should().Be("psx");
            Subject.Find("psx").EmuDeckFolder.Should().Be("ps1");
        }

        [Test]
        public void should_remove_the_override_when_both_folders_are_blank_or_built_in()
        {
            PublishChangesToRegistry();
            var builtIn = Mocker.Resolve<IPlatformRegistry>().FindBuiltIn("psx");

            Subject.SetFolders("psx", "ps1", "playstation1");
            Subject.SetFolders("psx", " ", builtIn.RomMSlug);

            Subject.Find("psx").Should().BeNull();
            Mocker.Resolve<IPlatformRegistry>().Get("psx").EmuDeckFolder.Should().Be(builtIn.EmuDeckFolder);
        }

        [TestCase("roms/psx")]
        [TestCase("..")]
        [TestCase(".hidden")]
        [TestCase("a:b")]
        public void should_refuse_a_folder_name_that_is_not_a_plain_name(string name)
        {
            Subject.ValidateFolderName(name).Should().NotBeEmpty();
        }

        [TestCase("ps1")]
        [TestCase("Sony PlayStation")]
        [TestCase("")]
        public void should_accept_a_plain_folder_name(string name)
        {
            Subject.ValidateFolderName(name).Should().BeEmpty();
        }

        [Test]
        public void should_refuse_an_unknown_platform()
        {
            Assert.Throws<KeyNotFoundException>(() => Subject.SetFolders("nope", "x", null));
        }
    }
}
