using NUnit.Framework;

namespace NzbDrone.Test.Common.Categories
{
    // Tests that call third-party sites (badssl.com, httpbin). Releases skip them so an outage there cannot block
    // a release; they still run on pushes and pull requests.
    public class NetworkTestAttribute : CategoryAttribute
    {
        public NetworkTestAttribute()
            : base("NetworkTest")
        {
        }
    }
}
