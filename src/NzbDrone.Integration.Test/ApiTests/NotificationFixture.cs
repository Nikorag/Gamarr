using System;
using System.Linq;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Integration.Test.Stubs;

namespace NzbDrone.Integration.Test.ApiTests
{
    [TestFixture]
    public class NotificationFixture : IntegrationTest
    {
        [Test]
        public void should_not_have_any_default_notifications()
        {
            var notifications = Notifications.All();

            notifications.Should().BeEmpty();
        }

        [Test]
        public void should_be_able_to_get_schema()
        {
            var schema = Notifications.Schema();

            schema.Should().NotBeEmpty();
            schema.Should().Contain(c => string.IsNullOrWhiteSpace(c.Name));
        }

        [Test]
        public void should_be_able_to_add_a_new_notification()
        {
            var schema = Notifications.Schema();

            var webhook = schema.Single(s => s.Implementation.Equals("Webhook", StringComparison.InvariantCultureIgnoreCase));

            // Saving a notification tests it, so the webhook points at a local stub rather than anything real.
            using var stub = new StubHttpServer().Route("/webhook", _ => new StubResponse()).Start();

            webhook.Name = "Test Webhook";
            webhook.OnGrab = true;
            webhook.Fields.Single(f => f.Name.Equals("url")).Value = stub.BaseUrl + "/webhook";

            var result = Notifications.Post(webhook);
            result.Id.Should().NotBe(0);
            stub.Requests.Should().Contain(r => r.StartsWith("/webhook"));

            Notifications.Delete(result.Id);
        }
    }
}
