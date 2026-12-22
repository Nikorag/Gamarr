namespace NzbDrone.Core.VirusScanning
{
    // How clamd gets at the file: sent over the connection, or read by clamd from the same path.
    public enum VirusScanMethod
    {
        Stream = 0,
        Path = 1
    }

    // What an import does when a file couldn't be scanned (clamd unreachable, an error, a file over its limits).
    public enum VirusScanFailureAction
    {
        Hold = 0,
        ImportAnyway = 1
    }

    public class VirusScanSettings
    {
        public string Host { get; set; }
        public int Port { get; set; }
        public VirusScanMethod Method { get; set; }
    }
}
