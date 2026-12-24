using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NLog;
using NLog.Config;
using NLog.Targets;
using NzbDrone.Common.Disk;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Download;
using NzbDrone.Core.Download.Clients.Direct;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.Indexers;
using NzbDrone.Core.Indexers.Direct;
using NzbDrone.Core.IndexerSearch.Definitions;
using NzbDrone.Core.Localization;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.RemotePathMappings;

namespace DirectCli
{
    // Runs the real DirectIndexer search and DirectDownload client outside Gamarr:
    //   direct-cli <system> <title> [options]
    public static class Program
    {
        private const string Usage = @"Usage: direct-cli <system> <title> [options]

Searches the Direct indexer for <title> on <system> (e.g. snes, ps2, nds, psp)
and downloads the first result with the Direct download client.

Options:
  -o, --out <dir>          Where to put the finished file (default: current directory)
  -p, --pick <n>           Download result n (1-based) instead of the first
  -l, --list               Only list the search results, don't download
  -v, --verbose            Show Debug logs (every HTTP request/response)
      --cookie <value>     RomsFun cookie (DownloadClient setting RomsFunCookie)
      --user-agent <value> RomsFun user agent (DownloadClient setting RomsFunUserAgent)
      --region <name>      Preferred region for choosing a mirror, repeatable, best first (e.g. Europe, Usa,
                           World, Japan). Default: Gamarr's default, Usa Europe World Japan
      --flaresolverr <url> FlareSolverr server for Cloudflare challenges (default: $FLARESOLVERR_URL)
      --keep               Keep the temporary download folder (state file, .part)
";

        public static async Task<int> Main(string[] args)
        {
            string system = null;
            var titleParts = new List<string>();
            var outDir = Directory.GetCurrentDirectory();
            var pick = 1;
            var listOnly = false;
            var verbose = false;
            var keep = false;
            string cookie = null;
            string userAgent = null;
            var flareSolverr = Environment.GetEnvironmentVariable("FLARESOLVERR_URL");
            var regions = new List<Region>();

            for (var i = 0; i < args.Length; i++)
            {
                string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"{args[i]} needs a value");

                switch (args[i])
                {
                    case "-h":
                    case "--help":
                        Console.WriteLine(Usage);
                        return 0;
                    case "-o":
                    case "--out":
                        outDir = Path.GetFullPath(Next());
                        break;
                    case "-p":
                    case "--pick":
                        pick = int.Parse(Next());
                        break;
                    case "-l":
                    case "--list":
                        listOnly = true;
                        break;
                    case "-v":
                    case "--verbose":
                        verbose = true;
                        break;
                    case "--keep":
                        keep = true;
                        break;
                    case "--cookie":
                        cookie = Next();
                        break;
                    case "--user-agent":
                        userAgent = Next();
                        break;
                    case "--flaresolverr":
                        flareSolverr = Next();
                        break;
                    case "--region":
                        var region = Next();
                        regions.Add(Enum.TryParse<Region>(region, true, out var parsed)
                            ? parsed
                            : throw new ArgumentException($"Unknown region '{region}'. Known: {string.Join(", ", Enum.GetNames<Region>())}"));
                        break;
                    default:
                        if (system == null)
                        {
                            system = args[i];
                        }
                        else
                        {
                            titleParts.Add(args[i]);
                        }

                        break;
                }
            }

            if (system == null || titleParts.Count == 0)
            {
                Console.Error.WriteLine(Usage);
                return 2;
            }

            var title = string.Join(' ', titleParts);
            ConfigureLogging(verbose);
            var logger = LogManager.GetLogger("DirectCli");

            // The release parser reads RomsFun mirror names; its platform registry only needs the built-in platform list.
            var releaseParser = new GameReleaseParser(new PlatformRegistry(Null<IPlatformMappingRepository>(), LogManager.GetLogger(nameof(PlatformRegistry))));

            // The Direct classes only use their base-class services for things this tool doesn't call.
            var indexer = new DirectIndexer(Null<IIndexerStatusService>(), Null<IConfigService>(), LogManager.GetLogger(nameof(DirectIndexer)), Null<ILocalizationService>(), releaseParser)
            {
                Definition = new IndexerDefinition { Id = 1, Name = "Direct", Settings = new DirectIndexerSettings { FlareSolverrUrl = flareSolverr ?? string.Empty } }
            };

            var criteria = new GameSearchCriteria
            {
                PlatformRelease = new PlatformRelease { PlatformId = system, PreferredRegions = regions },
                Queries = new List<string> { title },
                UserInvokedSearch = true,
                InteractiveSearch = true
            };

            if (!string.IsNullOrWhiteSpace(flareSolverr))
            {
                Console.WriteLine($"Using FlareSolverr at {flareSolverr}");
            }

            Console.WriteLine($"Searching {system} for '{title}'...");
            var releases = await indexer.Fetch(criteria);
            if (releases.Count == 0)
            {
                Console.Error.WriteLine("No results. (Unknown systems return nothing; provider failures are logged as warnings above.)");
                return 1;
            }

            for (var i = 0; i < releases.Count; i++)
            {
                var r = releases[i];
                Console.WriteLine($"  {(i + 1 == pick ? '*' : ' ')} {i + 1,3}. {r.Title}{(r.Size > 0 ? $" ({FormatBytes(r.Size)})" : string.Empty)}{(string.IsNullOrEmpty(r.Origin) ? string.Empty : $" [{r.Origin}]")}");
                Console.WriteLine($"         {r.DownloadUrl}");
            }

            if (listOnly)
            {
                return 0;
            }

            if (pick < 1 || pick > releases.Count)
            {
                Console.Error.WriteLine($"--pick {pick} is out of range (1-{releases.Count}).");
                return 2;
            }

            var release = releases[pick - 1];
            var work = Path.Combine(Path.GetTempPath(), "direct-cli-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(work);
            Directory.CreateDirectory(outDir);

            var settings = new DirectDownloadSettings { DownloadFolder = work, MaxParallelDownloads = 1, FlareSolverrUrl = flareSolverr ?? string.Empty };
            if (cookie != null)
            {
                settings.RomsFunCookie = cookie;
            }

            if (userAgent != null)
            {
                settings.RomsFunUserAgent = userAgent;
            }

            var client = new DirectDownload(Null<IConfigService>(), Null<IDiskProvider>(), Null<IRemotePathMappingService>(), LogManager.GetLogger(nameof(DirectDownload)), Null<ILocalizationService>(), releaseParser)
            {
                Definition = new DownloadClientDefinition { Id = 1, Name = "Direct", Settings = settings }
            };

            using var cancel = new CancellationTokenSource();
            Console.CancelKeyPress += (_, e) =>
            {
                e.Cancel = true;
                cancel.Cancel();
            };

            Console.WriteLine($"Downloading '{release.Title}'...");
            var inContainer = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DIRECT_CLI_HOST_OUT"));
            if (!inContainer)
            {
                Console.WriteLine($"  working folder: {work}");
            }

            var platformRelease = new PlatformRelease { PlatformId = system, PreferredRegions = regions };
            var id = await client.Download(new RemoteGame { Release = release, PlatformRelease = platformRelease }, indexer);

            DownloadClientItem item;
            var lastLine = string.Empty;
            var misses = 0;
            while (true)
            {
                item = client.GetItems().FirstOrDefault(x => x.DownloadId == id);

                // GetItems can catch download.json mid-write and skip it for one poll (see the WARN above when it does).
                if (item == null)
                {
                    if (++misses >= 5)
                    {
                        Console.Error.WriteLine("Download state disappeared.");
                        return 1;
                    }

                    await Task.Delay(200);
                    continue;
                }

                misses = 0;

                var done = item.TotalSize - item.RemainingSize;
                var line = item.TotalSize > 0
                    ? $"  {item.Status}: {FormatBytes(done)} / {FormatBytes(item.TotalSize)} ({100.0 * done / item.TotalSize:F1}%)"
                    : $"  {item.Status}...";
                if (line != lastLine)
                {
                    Console.Write("\r" + line.PadRight(lastLine.Length));
                    lastLine = line;
                }

                if (item.Status is DownloadItemStatus.Completed or DownloadItemStatus.Failed)
                {
                    break;
                }

                try
                {
                    await Task.Delay(1000, cancel.Token);
                }
                catch (OperationCanceledException)
                {
                    Console.WriteLine();
                    client.RemoveItem(item, true);
                    Console.Error.WriteLine("Cancelled.");
                    TryDelete(work);
                    return 130;
                }
            }

            Console.WriteLine();
            if (item.Status == DownloadItemStatus.Failed)
            {
                Console.Error.WriteLine($"FAILED: {item.Message}");
                if (!inContainer)
                {
                    Console.Error.WriteLine($"State kept in {work}");
                }

                return 1;
            }

            var source = item.OutputPath.FullPath;
            var destination = Path.Combine(outDir, Path.GetFileName(source));
            File.Move(source, destination, overwrite: true);
            // In the container wrapper, show where the file is on the host rather than /out.
            var hostOut = Environment.GetEnvironmentVariable("DIRECT_CLI_HOST_OUT");
            var shown = string.IsNullOrEmpty(hostOut) ? destination : Path.Combine(hostOut, Path.GetFileName(destination));
            Console.WriteLine($"Done: {shown} ({FormatBytes(new FileInfo(destination).Length)})");

            if (!keep)
            {
                TryDelete(work);
            }

            logger.Debug("Finished");
            return 0;
        }

        private static void ConfigureLogging(bool verbose)
        {
            var config = new LoggingConfiguration();
            var console = new ColoredConsoleTarget("console")
            {
                Layout = "${level:uppercase=true:padding=-5} ${logger:shortName=true}: ${message}${onexception:${newline}${exception:format=ToString}}",
                StdErr = true
            };
            config.AddRule(verbose ? LogLevel.Debug : LogLevel.Info, LogLevel.Fatal, console);
            LogManager.Configuration = config;
        }

        private static void TryDelete(string folder)
        {
            try
            {
                Directory.Delete(folder, true);
            }
            catch (IOException)
            {
            }
        }

        private static string FormatBytes(long bytes)
        {
            string[] units = { "B", "KB", "MB", "GB" };
            double value = bytes;
            var unit = 0;
            while (value >= 1024 && unit < units.Length - 1)
            {
                value /= 1024;
                unit++;
            }

            return $"{value:0.#} {units[unit]}";
        }

        // A do-nothing implementation of T: members return default values, or empty lists for collections.
        private static T Null<T>()
            where T : class => DispatchProxy.Create<T, NullProxy>();

        public class NullProxy : DispatchProxy
        {
            protected override object Invoke(MethodInfo targetMethod, object[] args)
            {
                var type = targetMethod.ReturnType;
                if (type.IsGenericType && type.GetGenericArguments().Length == 1)
                {
                    var list = typeof(List<>).MakeGenericType(type.GetGenericArguments()[0]);
                    if (type.IsAssignableFrom(list))
                    {
                        return Activator.CreateInstance(list);
                    }
                }

                return type.IsValueType && type != typeof(void) ? Activator.CreateInstance(type) : null;
            }
        }
    }
}
