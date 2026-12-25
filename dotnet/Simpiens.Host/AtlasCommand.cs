using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Simpiens.Hosting.Atlas;

namespace Simpiens.Host
{
    /// <summary>
    /// Handles <c>simpiens atlas export</c> and <c>simpiens atlas serve</c>: exports live
    /// <c>Simpiens.Core</c> introspection + <c>docs/ROADMAP.md</c> + <c>tools/atlas/overlay.json</c>
    /// and optionally serves the interactive Simulation Atlas web workbench locally.
    /// </summary>
    internal static class AtlasCommand
    {
        private static readonly Dictionary<string, string> MimeTypes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [".html"] = "text/html; charset=utf-8",
            [".css"] = "text/css; charset=utf-8",
            [".js"] = "text/javascript; charset=utf-8",
            [".mjs"] = "text/javascript; charset=utf-8",
            [".json"] = "application/json; charset=utf-8",
            [".svg"] = "image/svg+xml",
            [".png"] = "image/png",
            [".ico"] = "image/x-icon"
        };

        public static int Run(Options options, CancellationToken ct)
        {
            string verb = options.Verb ?? "serve";
            string root = options.Text("root") ?? AtlasExporter.FindRepoRoot();
            if (string.IsNullOrWhiteSpace(root))
            {
                Console.Error.WriteLine("Could not locate repo root (missing docs/ROADMAP.md). Pass --root PATH.");
                return 1;
            }

            switch (verb)
            {
                case "export":
                    return Export(options, root);
                case "serve":
                    return Serve(options, root, ct);
                default:
                    Console.Error.WriteLine($"Unknown atlas verb '{verb}'. Expected 'export' or 'serve'.");
                    return 64;
            }
        }

        private static int Export(Options options, string root)
        {
            string outPath = options.Text("out") ?? Path.Combine(root, "tools", "atlas", "atlas-data.json");
            if (!Path.IsPathRooted(outPath)) outPath = Path.GetFullPath(outPath);

            var watch = Stopwatch.StartNew();
            string json = AtlasExporter.ExportJson(root);
            string dir = Path.GetDirectoryName(outPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(outPath, json, new UTF8Encoding(false));
            watch.Stop();

            Console.WriteLine($"Atlas exported to {outPath} ({json.Length:N0} bytes in {watch.ElapsedMilliseconds} ms).");
            return 0;
        }

        private static int Serve(Options options, string root, CancellationToken ct)
        {
            int port = (int)options.Long("port", 4173);
            string host = options.Text("host", "127.0.0.1");
            bool openBrowser = !options.Flag("no-open");
            string webDir = Path.Combine(root, "tools", "atlas");
            if (!Directory.Exists(webDir))
            {
                Console.Error.WriteLine($"Atlas web directory not found: {webDir}");
                return 1;
            }

            string cachedJson = AtlasExporter.ExportJson(root);
            string dataPath = Path.Combine(webDir, "atlas-data.json");
            File.WriteAllText(dataPath, cachedJson, new UTF8Encoding(false));

            bool wildcard = host == "0.0.0.0" || host == "*" || host == "+";
            string prefix = wildcard ? $"http://*:{port}/" : $"http://{host}:{port}/";
            using var listener = new HttpListener();
            listener.Prefixes.Add(prefix);
            listener.Start();

            string browserUrl = wildcard ? $"http://127.0.0.1:{port}/" : prefix;
            Console.WriteLine($"Simpiens Simulation Atlas running at {browserUrl}");
            if (wildcard)
            {
                foreach (var ip in ListNetworkIPv4s())
                {
                    Console.WriteLine($"  Network: http://{ip}:{port}/");
                }
            }
            Console.WriteLine("Press Ctrl+C to stop. Click 'Refresh Live' in the UI to re-read docs/overlay.");

            if (openBrowser) TryOpenBrowser(browserUrl);

            using var reg = ct.Register(() =>
            {
                try { listener.Stop(); }
                catch (ObjectDisposedException) { }
            });

            while (!ct.IsCancellationRequested && listener.IsListening)
            {
                HttpListenerContext ctx;
                try
                {
                    ctx = listener.GetContext();
                }
                catch (HttpListenerException) when (ct.IsCancellationRequested || !listener.IsListening)
                {
                    break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }

                try
                {
                    HandleRequest(ctx, webDir, root, ref cachedJson);
                }
                catch (Exception e)
                {
                    Console.Error.WriteLine($"Atlas request error: {e.Message}");
                    try
                    {
                        WriteText(ctx.Response, 500, "text/plain; charset=utf-8", e.Message);
                    }
                    catch (Exception) { }
                }
            }

            return 0;
        }

        private static void HandleRequest(HttpListenerContext ctx, string webDir, string root, ref string cachedJson)
        {
            string rawPath = ctx.Request.Url?.AbsolutePath ?? "/";
            if (rawPath == "/api/atlas" || rawPath == "/atlas-data.json")
            {
                WriteText(ctx.Response, 200, "application/json; charset=utf-8", cachedJson);
                return;
            }

            if (rawPath == "/api/refresh")
            {
                cachedJson = AtlasExporter.ExportJson(root);
                File.WriteAllText(Path.Combine(webDir, "atlas-data.json"), cachedJson, new UTF8Encoding(false));
                WriteText(ctx.Response, 200, "application/json; charset=utf-8", cachedJson);
                return;
            }

            string rel = rawPath == "/" ? "index.html" : rawPath.TrimStart('/');
            rel = rel.Replace('/', Path.DirectorySeparatorChar);
            string fullPath = Path.GetFullPath(Path.Combine(webDir, rel));
            string webRootFull = Path.GetFullPath(webDir);
            if (!fullPath.StartsWith(webRootFull, StringComparison.Ordinal))
            {
                WriteText(ctx.Response, 403, "text/plain; charset=utf-8", "Forbidden");
                return;
            }

            if (!File.Exists(fullPath))
            {
                WriteText(ctx.Response, 404, "text/plain; charset=utf-8", "Not found");
                return;
            }

            string ext = Path.GetExtension(fullPath);
            string mime = MimeTypes.TryGetValue(ext, out var found) ? found : "application/octet-stream";
            byte[] bytes = File.ReadAllBytes(fullPath);
            ctx.Response.StatusCode = 200;
            ctx.Response.ContentType = mime;
            ctx.Response.Headers["Cache-Control"] = "no-store";
            ctx.Response.ContentLength64 = bytes.Length;
            ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
            ctx.Response.OutputStream.Close();
        }

        private static void WriteText(HttpListenerResponse response, int status, string contentType, string text)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            response.StatusCode = status;
            response.ContentType = contentType;
            response.Headers["Cache-Control"] = "no-store";
            response.ContentLength64 = bytes.Length;
            response.OutputStream.Write(bytes, 0, bytes.Length);
            response.OutputStream.Close();
        }

        private static IEnumerable<string> ListNetworkIPv4s()
        {
            var ips = new List<string>();
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ua.Address))
                        {
                            ips.Add(ua.Address.ToString());
                        }
                    }
                }
            }
            catch (NetworkInformationException) { }
            return ips;
        }

        private static void TryOpenBrowser(string url)
        {
            try
            {
                if (OperatingSystem.IsLinux())
                {
                    Process.Start(new ProcessStartInfo("xdg-open", url) { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true });
                }
                else if (OperatingSystem.IsMacOS())
                {
                    Process.Start(new ProcessStartInfo("open", url) { UseShellExecute = false });
                }
                else if (OperatingSystem.IsWindows())
                {
                    Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                }
            }
            catch (Exception)
            {
                // Headless or no browser handler available; URL is already printed to stdout.
            }
        }
    }
}
