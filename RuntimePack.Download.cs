// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;

namespace MirrorDesk
{
    sealed class ComponentDownloadException : IOException
    {
        internal ComponentDownloadException(string message, Exception inner) : base(message, inner) { }
    }

    public static partial class RuntimePack
    {
        const string MirrorName = "iPhoneMirror-v1.8.3-win-x64.7z";
        internal const string MirrorUrl = "https://gitcode.com/ToaDiago/new-project/releases/download/111/" + MirrorName;
        const long MaxMirrorBytes = 512L * 1024 * 1024;
        const string WrappedRoot = "iPhoneMirror-v1.8.3-win-x64";
        static readonly byte[] ZipSignature = { 0x50, 0x4b, 0x03, 0x04 };
        static readonly byte[] SevenZipSignature = { 0x37, 0x7a, 0xbc, 0xaf, 0x27, 0x1c };
        static readonly Lazy<IReadOnlyDictionary<string, string>> MirrorFileHashes =
            new Lazy<IReadOnlyDictionary<string, string>>(ReadMirrorFileHashes);

        static IReadOnlyDictionary<string, string> ReadMirrorFileHashes()
        {
            var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            using (var resource = typeof(RuntimePack).Assembly.GetManifestResourceStream("WeiMirror.AppleComponentHashes"))
            {
                if (resource == null) throw new InvalidDataException("The Apple component checksums are missing from this build.");
                using (var reader = new StreamReader(resource))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        if (line.Length <= 66 || line.Substring(64, 2) != "  ")
                            throw new InvalidDataException("The Apple component checksum list is invalid.");
                        string name = line.Substring(66);
                        if (IsSelectedFile(name)) files.Add(name, line.Substring(0, 64));
                    }
                }
            }
            if (!Files.All(files.ContainsKey)) throw new InvalidDataException("The Apple component checksum list is incomplete.");
            return files;
        }

        internal static string NormalizeSource(string preference)
        {
            return preference == "github" || preference == "gitcode" ? preference : "auto";
        }

        internal static string[] OrderSources(string preference, long? githubPing, long? mirrorPing, long? githubHttp, long? mirrorHttp)
        {
            preference = NormalizeSource(preference);
            if (preference != "auto") return new[] { preference };
            bool mirrorFirst = mirrorHttp.HasValue && (!githubHttp.HasValue ||
                (githubPing.HasValue && mirrorPing.HasValue ? mirrorPing < githubPing : mirrorHttp < githubHttp));
            return mirrorFirst ? new[] { "gitcode", "github" } : new[] { "github", "gitcode" };
        }

        static string[] SelectSources(string preference, IProgress<RuntimeProgress> progress, CancellationToken cancel)
        {
            preference = NormalizeSource(preference);
            if (preference != "auto") return OrderSources(preference, null, null, null, null);

            Report(progress, 0, "正在探测 GitHub 和 GitCode…", "Checking GitHub and GitCode…");
            var github = new Uri(ZipUrl);
            var mirror = new Uri(MirrorUrl);
            var githubPing = Task.Run(() => PingHost(github.Host), cancel);
            var mirrorPing = Task.Run(() => PingHost(mirror.Host), cancel);
            var githubHttp = Task.Run(() => ProbeDownload(github, ZipSignature, cancel), cancel);
            var mirrorHttp = Task.Run(() => ProbeDownload(mirror, SevenZipSignature, cancel), cancel);
            try { Task.WaitAll(new Task[] { githubPing, mirrorPing, githubHttp, mirrorHttp }, 4500, cancel); }
            catch (AggregateException) { cancel.ThrowIfCancellationRequested(); }
            return OrderSources(preference, CompletedProbe(githubPing), CompletedProbe(mirrorPing),
                CompletedProbe(githubHttp), CompletedProbe(mirrorHttp));
        }

        static long? CompletedProbe(Task<long?> task)
        {
            return task.Status == TaskStatus.RanToCompletion ? task.Result : null;
        }

        static long? PingHost(string host)
        {
            try
            {
                using (var ping = new Ping())
                {
                    var reply = ping.Send(host, 1200);
                    return reply.Status == IPStatus.Success ? reply.RoundtripTime : (long?)null;
                }
            }
            catch (Exception ex) when (ex is PingException || ex is System.Net.Sockets.SocketException || ex is InvalidOperationException)
            {
                return null;
            }
        }

        static HttpWebRequest CreateRequest(Uri uri, int timeout, int readTimeout)
        {
            var request = (HttpWebRequest)WebRequest.Create(uri);
            request.UserAgent = "WeiMirror/" + typeof(RuntimePack).Assembly.GetName().Version.ToString(2);
            request.Timeout = timeout;
            request.ReadWriteTimeout = readTimeout;
            return request;
        }

        static long? ProbeDownload(Uri uri, byte[] signature, CancellationToken cancel)
        {
            var timer = Stopwatch.StartNew();
            var request = CreateRequest(uri, 3500, 1500);
            request.AddRange(0, signature.Length - 1);
            using (cancel.Register(request.Abort))
            {
                try
                {
                    using (var response = (HttpWebResponse)request.GetResponse())
                    using (var input = response.GetResponseStream())
                    {
                        if (response.ResponseUri.Scheme != Uri.UriSchemeHttps) return null;
                        return HasSignature(input, signature) ? timer.ElapsedMilliseconds : (long?)null;
                    }
                }
                catch (WebException ex) { ex.Response?.Dispose(); return null; }
                catch (IOException) { return null; }
            }
        }

        static bool HasSignature(Stream stream, byte[] signature)
        {
            foreach (byte expected in signature)
                if (stream.ReadByte() != expected) return false;
            return true;
        }

        static void DownloadPackage(string directory, string id, string stage, string preference, IProgress<RuntimeProgress> progress, CancellationToken cancel)
        {
            // Preserve the system default (0); opt older .NET profiles into TLS 1.2.
            if ((int)ServicePointManager.SecurityProtocol != 0)
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;

            var sources = SelectSources(preference, progress, cancel);
            var failures = new List<Exception>();
            foreach (string source in sources)
            {
                cancel.ThrowIfCancellationRequested();
                bool mirror = source == "gitcode";
                string name = mirror ? "GitCode" : "GitHub";
                string target = Path.Combine(directory, ".download-" + id + (mirror ? ".7z" : ".zip"));
                try
                {
                    Report(progress, 0, "正在连接 " + name + "…", "Connecting to " + name + "…");
                    DownloadArchive(new Uri(mirror ? MirrorUrl : ZipUrl), target, name, mirror, progress, cancel);
                    if (mirror) UnpackMirror(target, stage, MirrorFileHashes.Value, progress, cancel);
                    else UnpackZip(target, stage, progress, cancel);
                    return;
                }
                catch (Exception ex) when (ex is WebException || ex is IOException || ex is InvalidDataException || ex is Win32Exception)
                {
                    cancel.ThrowIfCancellationRequested();
                    failures.Add(new InvalidOperationException(name + ": " + ex.Message, ex));
                    if (failures.Count == sources.Length) break;
                    TryDeleteStage(stage);
                    Directory.CreateDirectory(stage);
                }
                finally { TryDeleteFile(target); }
            }
            throw new ComponentDownloadException(String.Join(Environment.NewLine, failures.Select(failure => failure.Message)),
                new AggregateException(failures));
        }

        static void DownloadArchive(Uri uri, string target, string name, bool mirror, IProgress<RuntimeProgress> progress, CancellationToken cancel)
        {
            var signature = mirror ? SevenZipSignature : ZipSignature;
            long maximum = mirror ? MaxMirrorBytes : ZipBytes;
            var request = CreateRequest(uri, 20000, 60000);
            using (cancel.Register(request.Abort))
            {
                try
                {
                    using (var response = (HttpWebResponse)request.GetResponse())
                    using (var input = response.GetResponseStream())
                    {
                        long expected = response.ContentLength;
                        if (response.StatusCode != HttpStatusCode.OK || response.ResponseUri.Scheme != Uri.UriSchemeHttps ||
                            expected > maximum || (expected >= 0 && expected < signature.Length) ||
                            (!mirror && expected >= 0 && expected != ZipBytes) || !HasSignature(input, signature))
                            throw new InvalidDataException("The server did not return the expected component archive.");
                        using (var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize))
                        {
                            output.Write(signature, 0, signature.Length);
                            byte[] buffer = new byte[BufferSize];
                            long total = signature.Length;
                            int last = -1, read;
                            while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                            {
                                cancel.ThrowIfCancellationRequested();
                                total += read;
                                if (total > maximum) throw new InvalidDataException("The archive exceeded the download size limit.");
                                output.Write(buffer, 0, read);
                                int percent = (int)(total * 75 / (expected > 0 ? expected : maximum));
                                if (percent != last)
                                {
                                    last = percent;
                                    string size = (total / 1048576) + (expected > 0 ? " / " + (expected / 1048576) : "") + " MiB";
                                    Report(progress, Math.Min(75, percent), name + " 下载中：" + size, "Downloading from " + name + ": " + size);
                                }
                            }
                            if ((expected >= 0 && total != expected) || (!mirror && total != ZipBytes))
                                throw new EndOfStreamException("The component archive download was interrupted.");
                        }
                    }
                }
                catch (WebException ex) { ex.Response?.Dispose(); cancel.ThrowIfCancellationRequested(); throw; }
                catch (IOException) { cancel.ThrowIfCancellationRequested(); throw; }
            }
        }

        static void UnpackMirror(string archive, string stage, IReadOnlyDictionary<string, string> fileHashes, IProgress<RuntimeProgress> progress, CancellationToken cancel)
        {
            using (var input = new FileStream(archive, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize))
            {
                if (!HasSignature(input, SevenZipSignature))
                    throw new InvalidDataException("The GitCode archive is not a 7z file.");
                string extracted = stage + "-7z";
                try
                {
                    Directory.CreateDirectory(extracted);
                    Report(progress, 76, "正在用 7-Zip 解压组件…", "Extracting components with 7-Zip…");
                    ExtractSevenZip(archive, extracted, fileHashes.Keys, cancel);
                    EnsureRegularEntries(extracted);
                    string wrapped = Path.Combine(extracted, WrappedRoot);
                    string zip = Path.Combine(extracted, ZipName);
                    string wrappedZip = Path.Combine(wrapped, ZipName);
                    if (File.Exists(zip) || File.Exists(wrappedZip))
                        UnpackZip(File.Exists(zip) ? zip : wrappedZip, stage, progress, cancel);
                    else
                    {
                        string root = HasLayout(wrapped) ? wrapped : extracted;
                        Validate(root, false);
                        Report(progress, 80, "正在验证组件文件…", "Verifying component files…");
                        CopyMirrorFiles(root, stage, fileHashes, cancel);
                        Validate(stage, false);
                    }
                }
                finally { TryDeleteStage(extracted); }
            }
        }

        static void ExtractSevenZip(string archive, string destination, IEnumerable<string> filenames, CancellationToken cancel)
        {
            string tool = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "7zip", "7zr.exe");
            if (!File.Exists(tool)) throw new FileNotFoundException("7-Zip is missing. Extract or reinstall the complete WeiMirror package.");
            cancel.ThrowIfCancellationRequested();
            var entries = filenames.Concat(new[] { ZipName });
            string filters = String.Join(" ", entries.Concat(entries.Select(entry => WrappedRoot + "/" + entry)));
            var start = new ProcessStartInfo(tool, "x -t7z -y -bd -bb0 -bso0 -bsp0 -o\"" + destination + "\" -- \"" + archive + "\" " + filters)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardInput = true,
                WorkingDirectory = Path.GetDirectoryName(tool)
            };
            using (var process = Process.Start(start))
            {
                process.StandardInput.Close();
                var error = process.StandardError.ReadToEndAsync();
                while (!process.WaitForExit(100))
                {
                    if (!cancel.IsCancellationRequested) continue;
                    try { process.Kill(); } catch (InvalidOperationException) { }
                    process.WaitForExit();
                    cancel.ThrowIfCancellationRequested();
                }
                cancel.ThrowIfCancellationRequested();
                if (process.ExitCode != 0)
                    throw new InvalidDataException("7-Zip could not extract the component archive: " + error.GetAwaiter().GetResult().Trim());
            }
        }

        static void EnsureRegularEntries(string directory)
        {
            foreach (string entry in Directory.EnumerateFileSystemEntries(directory))
            {
                var attributes = File.GetAttributes(entry);
                if ((attributes & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("The GitCode archive contains a linked entry.");
                if ((attributes & FileAttributes.Directory) != 0) EnsureRegularEntries(entry);
            }
        }

        static void CopyMirrorFiles(string root, string stage, IReadOnlyDictionary<string, string> fileHashes, CancellationToken cancel)
        {
            foreach (var expected in fileHashes)
            {
                cancel.ThrowIfCancellationRequested();
                string source = Path.Combine(root, expected.Key);
                if (!File.Exists(source)) continue;
                string target = Path.Combine(stage, expected.Key);
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                using (var file = File.OpenRead(source))
                {
                    if (DigestStream(file, cancel) != expected.Value)
                        throw new InvalidDataException("The GitCode component differs from the official package: " + expected.Key);
                    file.Position = 0;
                    using (var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        file.CopyTo(output);
                }
            }
        }
    }
}
