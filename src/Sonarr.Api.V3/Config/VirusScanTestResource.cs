using NzbDrone.Core.VirusScanning;

namespace Sonarr.Api.V3.Config
{
    // The connection fields from the settings form, unsaved; not a settings resource, so it isn't validated as one.
    public class VirusScanTestRequest
    {
        public string VirusScanHost { get; set; }
        public int VirusScanPort { get; set; }
        public VirusScanMethod VirusScanMethod { get; set; }
    }

    public class VirusScanTestResource
    {
        public bool IsValid { get; set; }
        public string Message { get; set; }
    }
}
