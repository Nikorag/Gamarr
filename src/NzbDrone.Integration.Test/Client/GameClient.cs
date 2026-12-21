using System.Collections.Generic;
using System.Net;
using Gamarr.Api.V1.Games;
using RestSharp;

namespace NzbDrone.Integration.Test.Client
{
    public class GameClient : ClientBase<GameResource>
    {
        public GameClient(IRestClient restClient, string apiKey)
            : base(restClient, apiKey, "game")
        {
        }

        public List<GameLookupResource> Lookup(string term)
        {
            var request = BuildRequest("lookup");
            request.AddQueryParameter("term", term);
            return Get<List<GameLookupResource>>(request);
        }

        public GameResource Add(AddGameResource game, HttpStatusCode statusCode = HttpStatusCode.Created)
        {
            var request = BuildRequest();
            request.AddJsonBody(game);
            return Post<GameResource>(request, statusCode);
        }
    }
}
