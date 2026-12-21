namespace NzbDrone.Common
{
    // Every user-facing link to Gamarr's project, documentation and help pages.
    // The documentation lives in the repository's docs folder.
    public static class GamarrLinks
    {
        public const string Repository = "https://github.com/Nikorag/gamarr";
        public const string Issues = Repository + "/issues";
        public const string Releases = Repository + "/releases";
        public const string Docs = Repository + "/blob/main/docs";

        public const string Settings = Docs + "/user-guide/settings.md";
        public const string Troubleshooting = Docs + "/troubleshooting.md";
        public const string HealthChecks = Docs + "/health-checks.md";
        public const string SupportedProviders = Docs + "/supported-providers.md";

        public const string CustomFormats = Settings + "#custom-formats";
        public const string Connections = Settings + "#connect";
        public const string CorruptDatabase = Troubleshooting + "#the-database-is-corrupt";

        public const string Logo = "https://raw.githubusercontent.com/Nikorag/gamarr/main/Logo/256.png";
        public const string LogoSmall = "https://raw.githubusercontent.com/Nikorag/gamarr/main/Logo/96-Outline-White.png";
    }
}
