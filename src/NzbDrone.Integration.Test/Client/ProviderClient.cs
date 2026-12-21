using System.Collections.Generic;
using RestSharp;
using Sonarr.Http.REST;

namespace NzbDrone.Integration.Test.Client
{
    public class ProviderClient<TResource> : ClientBase<TResource>
        where TResource : RestResource, new()
    {
        public ProviderClient(IRestClient restClient, string apiKey, string resource)
            : base(restClient, apiKey, resource)
        {
        }

        public List<TResource> Schema()
        {
            var request = BuildRequest("/schema");
            return Get<List<TResource>>(request);
        }
    }
}
