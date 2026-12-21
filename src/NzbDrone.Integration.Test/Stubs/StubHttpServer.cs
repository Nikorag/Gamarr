using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace NzbDrone.Integration.Test.Stubs
{
    public class StubResponse
    {
        public int StatusCode { get; set; } = 200;
        public string ContentType { get; set; } = "application/json";
        public byte[] Body { get; set; } = Array.Empty<byte>();

        public static StubResponse Text(string body, string contentType)
        {
            return new StubResponse { ContentType = contentType, Body = Encoding.UTF8.GetBytes(body) };
        }
    }

    // A tiny HTTP server on a free loopback port that stands in for external services (metadata sources,
    // indexers), so integration tests never touch the network. Routes match on the path prefix.
    public sealed class StubHttpServer : IDisposable
    {
        private readonly HttpListener _listener = new();
        private readonly List<(string Prefix, Func<HttpListenerRequest, StubResponse> Handler)> _routes = new();
        private readonly CancellationTokenSource _cts = new();
        private Task _loop;

        public StubHttpServer()
        {
            Port = FreePort();
            _listener.Prefixes.Add($"http://127.0.0.1:{Port}/");
        }

        public int Port { get; }

        public string BaseUrl => $"http://127.0.0.1:{Port}";

        // Every request path and query received, in order, for assertions and diagnostics.
        public ConcurrentQueue<string> Requests { get; } = new();

        public StubHttpServer Route(string pathPrefix, Func<HttpListenerRequest, StubResponse> handler)
        {
            _routes.Add((pathPrefix, handler));
            return this;
        }

        public StubHttpServer Start()
        {
            _listener.Start();
            _loop = Task.Run(Loop);
            return this;
        }

        private async Task Loop()
        {
            while (!_cts.IsCancellationRequested)
            {
                HttpListenerContext context;

                try
                {
                    context = await _listener.GetContextAsync();
                }
                catch (Exception) when (_cts.IsCancellationRequested || !_listener.IsListening)
                {
                    return;
                }

                _ = Task.Run(() => Handle(context));
            }
        }

        private void Handle(HttpListenerContext context)
        {
            var request = context.Request;
            var path = request.Url.AbsolutePath;

            Requests.Enqueue(request.Url.PathAndQuery);

            StubResponse response;

            try
            {
                var route = _routes.Find(r => path.StartsWith(r.Prefix, StringComparison.OrdinalIgnoreCase));

                response = route.Handler?.Invoke(request) ?? new StubResponse { StatusCode = 404 };
            }
            catch (Exception ex)
            {
                response = StubResponse.Text(ex.ToString(), "text/plain");
                response.StatusCode = 500;
            }

            try
            {
                context.Response.StatusCode = response.StatusCode;
                context.Response.ContentType = response.ContentType;
                context.Response.ContentLength64 = response.Body.Length;
                context.Response.OutputStream.Write(response.Body, 0, response.Body.Length);
                context.Response.Close();
            }
            catch (Exception)
            {
                // The client went away; nothing to do.
            }
        }

        private static int FreePort()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();

            return port;
        }

        public void Dispose()
        {
            _cts.Cancel();

            if (_listener.IsListening)
            {
                _listener.Stop();
            }

            _listener.Close();
            _loop?.Wait(TimeSpan.FromSeconds(5));
        }
    }
}
