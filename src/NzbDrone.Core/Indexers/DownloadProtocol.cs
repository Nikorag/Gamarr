namespace NzbDrone.Core.Indexers
{
    public enum DownloadProtocol
    {
        Unknown = 0,
        Usenet = 1,
        Torrent = 2,

        // Files fetched straight from a source by the direct download client, not via Usenet or BitTorrent.
        Direct = 3
    }
}
