using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using FluentAssertions;
using FluentValidation.Results;
using Moq;
using NLog;
using NUnit.Framework;
using NzbDrone.Common.Http;
using NzbDrone.Core.GameMetadata;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.ThingiProvider;
using NzbDrone.Core.Validation;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.GameMetadataTests
{
    [TestFixture]
    public class GameMetadataSourceBaseFixture : CoreTest<GameMetadataSourceBaseFixture.FakeSource>
    {
        public class FakeSettings : IProviderConfig
        {
            public NzbDroneValidationResult Validate()
            {
                return new NzbDroneValidationResult();
            }
        }

        public class FakeSource : GameMetadataSourceBase<FakeSettings>
        {
            public FakeSource(IHttpClient httpClient, IGameMetadataSourceStatusService statusService, Logger logger)
                : base(httpClient, statusService, logger)
            {
            }

            public List<TimeSpan> Sleeps { get; } = new();
            public override string Name => "Fake";
            public override string SourceKey => "fake";
            protected override TimeSpan RateLimit => TimeSpan.FromMilliseconds(250);
            protected override Action<TimeSpan> Sleep => Sleeps.Add;

            public HttpResponse Fetch()
            {
                return Execute(new HttpRequest("https://example.invalid/games"));
            }

            public override List<GameMetadataResult> Search(GameSearchRequest request) => new();
            public override GameMetadataResult GetGame(string sourceId) => null;

            protected override IEnumerable<ValidationFailure> TestConnection()
            {
                Fetch();
                return Enumerable.Empty<ValidationFailure>();
            }
        }

        private HttpRequest _lastRequest;

        [SetUp]
        public void Setup()
        {
            Subject.Definition = new GameMetadataSourceDefinition { Id = 7, Name = "Fake", Settings = new FakeSettings() };
        }

        private void GivenResponses(params Func<HttpRequest, HttpResponse>[] responses)
        {
            var queue = new Queue<Func<HttpRequest, HttpResponse>>(responses);

            Mocker.GetMock<IHttpClient>()
                  .Setup(c => c.Execute(It.IsAny<HttpRequest>()))
                  .Returns<HttpRequest>(r =>
                  {
                      _lastRequest = r;
                      return queue.Dequeue()(r);
                  });
        }

        private static HttpResponse Ok(HttpRequest r) => new(r, new HttpHeader(), "{}");

        private static Func<HttpRequest, HttpResponse> Status(HttpStatusCode code)
        {
            return r => throw new HttpException(new HttpResponse(r, new HttpHeader(), string.Empty, code));
        }

        [Test]
        public void should_apply_rate_limit_and_timeout()
        {
            GivenResponses(Ok);

            Subject.Fetch();

            _lastRequest.RateLimitKey.Should().Be("fake");
            _lastRequest.RateLimit.Should().Be(TimeSpan.FromMilliseconds(250));
            _lastRequest.RequestTimeout.Should().Be(TimeSpan.FromSeconds(20));
            Mocker.GetMock<IGameMetadataSourceStatusService>().Verify(s => s.RecordSuccess(7), Times.Once());
        }

        [Test]
        public void should_retry_server_errors_then_succeed()
        {
            GivenResponses(Status(HttpStatusCode.BadGateway), Status(HttpStatusCode.ServiceUnavailable), Ok);

            Subject.Fetch().StatusCode.Should().Be(HttpStatusCode.OK);
            Subject.Sleeps.Should().Equal(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2));
        }

        [Test]
        public void should_give_up_after_max_attempts_and_record_failure()
        {
            GivenResponses(Status(HttpStatusCode.InternalServerError), Status(HttpStatusCode.InternalServerError), Status(HttpStatusCode.InternalServerError));

            Assert.Throws<GameMetadataSourceUnavailableException>(() => Subject.Fetch());
            Mocker.GetMock<IGameMetadataSourceStatusService>().Verify(s => s.RecordFailure(7, It.IsAny<TimeSpan>()), Times.Once());
        }

        [Test]
        public void should_not_retry_authentication_failures()
        {
            GivenResponses(Status(HttpStatusCode.Unauthorized));

            Assert.Throws<GameMetadataAuthenticationException>(() => Subject.Fetch());
            Subject.Sleeps.Should().BeEmpty();
        }

        [Test]
        public void should_honour_retry_after_on_429()
        {
            GivenResponses(
                r =>
                {
                    var headers = new HttpHeader { { "Retry-After", "5" } };
                    throw new TooManyRequestsException(r, new HttpResponse(r, headers, string.Empty, HttpStatusCode.TooManyRequests));
                },
                Ok);

            Subject.Fetch();

            Subject.Sleeps.Should().Equal(TimeSpan.FromSeconds(5));
        }

        [Test]
        public void test_should_report_connection_failure()
        {
            GivenResponses(Status(HttpStatusCode.Forbidden));

            var result = Subject.Test();

            result.IsValid.Should().BeFalse();
            result.Errors.Single().ErrorMessage.Should().StartWith("Authentication failed");
            ExceptionVerification.ExpectedWarns(1);
        }
    }
}
