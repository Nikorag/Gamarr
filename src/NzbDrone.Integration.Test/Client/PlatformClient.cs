using System.Net;
using Gamarr.Api.V1.Platforms;
using RestSharp;

namespace NzbDrone.Integration.Test.Client
{
    public class PlatformClient : ClientBase
    {
        public PlatformClient(IRestClient restClient, string apiKey)
            : base(restClient, apiKey, "platform")
        {
        }

        public PlatformResource Get(string id)
        {
            var request = BuildRequest(id);
            request.Method = Method.GET;
            return Execute<PlatformResource>(request, HttpStatusCode.OK);
        }
    }
}
