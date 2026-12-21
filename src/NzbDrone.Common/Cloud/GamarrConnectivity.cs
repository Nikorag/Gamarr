namespace NzbDrone.Common.Cloud
{
    // Gamarr does not run its own cloud services and must never call Sonarr's.
    // Health checks that need "some well-known HTTPS endpoint" (proxy test, clock skew via the
    // Date header) use the primary metadata API, which Gamarr has to reach anyway.
    public static class GamarrConnectivity
    {
        public const string ReferenceUrl = "https://api.igdb.com/v4/";
    }
}
