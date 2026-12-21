namespace NzbDrone.Core.Download
{
    // Download client settings with a category (label, group) that marks Gamarr's downloads.
    public interface IHasGameCategory
    {
        string GameCategory { get; }
    }
}
