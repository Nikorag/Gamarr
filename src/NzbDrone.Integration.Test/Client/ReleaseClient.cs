using System.Collections.Generic;
using Gamarr.Api.V1.Releases;
using RestSharp;

namespace NzbDrone.Integration.Test.Client
{
    public class ReleaseClient : ClientBase<ReleaseResource>
    {
        public ReleaseClient(IRestClient restClient, string apiKey)
            : base(restClient, apiKey, "release")
        {
        }

        public List<ReleaseResource> Search(int platformReleaseId)
        {
            var request = BuildRequest();
            request.AddQueryParameter("platformReleaseId", platformReleaseId.ToString());
            return Get<List<ReleaseResource>>(request);
        }

        public void Grab(ReleaseResource release)
        {
            var request = BuildRequest();
            request.AddJsonBody(release);
            Post<object>(request, System.Net.HttpStatusCode.OK);
        }
    }
}
