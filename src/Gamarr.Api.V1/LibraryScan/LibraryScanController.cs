using Microsoft.AspNetCore.Mvc;
using NzbDrone.Core.Games.LibraryScan;
using Sonarr.Http;

namespace Gamarr.Api.V1.LibraryScan
{
    // Scans and imports run as the LibraryScan and LibraryImport commands; this serves the last
    // scan's report for a root folder so the result can be reviewed before importing.
    [V1ApiController("libraryscan")]
    public class LibraryScanController : Controller
    {
        private readonly ILibraryScanService _libraryScanService;

        public LibraryScanController(ILibraryScanService libraryScanService)
        {
            _libraryScanService = libraryScanService;
        }

        [HttpGet]
        [Produces("application/json")]
        public ActionResult<LibraryScanReport> GetReport([FromQuery] string rootFolderPath)
        {
            var report = _libraryScanService.GetReport(rootFolderPath);

            return report == null ? NotFound() : report;
        }
    }
}
