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
        const string MirrorSha256 = "8b29f5fad9fe1d0d6b5d6e6b50a3c7ef82b7b4a40136d80ded0939084fd90e66";
        const long MirrorBytes = 259721732;
        const string WrappedRoot = "iPhoneMirror-v1.8.3-win-x64";
        static readonly byte[] ZipSignature = { 0x50, 0x4b, 0x03, 0x04 };
        static readonly byte[] SevenZipSignature = { 0x37, 0x7a, 0xbc, 0xaf, 0x27, 0x1c };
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
                    if (mirror) UnpackMirror(target, stage, MirrorSha256, progress, cancel);
                    else UnpackZip(target, stage, progress, cancel);
                    return;
                }
                catch (Exception ex) when (ex is WebException || ex is IOException || ex is InvalidDataException || ex is Win32Exception)
                {
                    cancel.ThrowIfCancellationRequested();
                    failures.Add(new InvalidOperationException(name + ": " + ex.Message, ex));
                    if (failures.Count == sources.Length) break;
                    TryDeleteStage(stage);
                    Directory.CreateDirectory(FileSystemPath(stage));
                }
                finally { TryDeleteFile(target); }
            }
            throw new ComponentDownloadException(String.Join(Environment.NewLine, failures.Select(failure => failure.Message)),
                new AggregateException(failures));
        }

        static void DownloadArchive(Uri uri, string target, string name, bool mirror, IProgress<RuntimeProgress> progress, CancellationToken cancel)
        {
            var signature = mirror ? SevenZipSignature : ZipSignature;
            long maximum = mirror ? MirrorBytes : ZipBytes;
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
                            (expected >= 0 && expected != maximum) || !HasSignature(input, signature))
                            throw new InvalidDataException("The server did not return the expected component archive.");
                        using (var output = new FileStream(FileSystemPath(target), FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize))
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
                            if (total != maximum)
                                throw new EndOfStreamException("The component archive download was interrupted.");
                        }
                    }
                }
                catch (WebException ex) { ex.Response?.Dispose(); cancel.ThrowIfCancellationRequested(); throw; }
                catch (IOException) { cancel.ThrowIfCancellationRequested(); throw; }
            }
        }

        static void UnpackMirror(string archive, string stage, string sha256, IProgress<RuntimeProgress> progress, CancellationToken cancel)
        {
            Report(progress, 76, "正在校验 GitCode 7z 文件…", "Verifying the GitCode 7z archive…");
            using (var input = new FileStream(FileSystemPath(archive), FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize))
            {
                if (!HasSignature(input, SevenZipSignature))
                    throw new InvalidDataException("The GitCode archive is not a 7z file.");
                input.Position = 0;
                if (DigestStream(input, cancel) != sha256)
                    throw new InvalidDataException("The GitCode archive does not match the expected SHA-256.");
                string extracted = stage + "-7z";
                try
                {
                    Directory.CreateDirectory(FileSystemPath(extracted));
                    Report(progress, 80, "正在用 7-Zip 解压组件…", "Extracting components with 7-Zip…");
                    var entries = Files.Concat(SupportFiles).Concat(new[] { "licenses/*", Wireless + "licenses/*" });
                    ExtractSevenZip(archive, extracted, entries, cancel);
                    EnsureRegularEntries(extracted);
                    string wrapped = Path.Combine(extracted, WrappedRoot);
                    string root = HasLayout(wrapped) ? wrapped : extracted;
                    Validate(root, true, cancel);
                    foreach (string file in EnumerateExtractedFiles(root))
                    {
                        cancel.ThrowIfCancellationRequested();
                        string name = file.Substring(root.Length + 1).Replace('\\', '/');
                        if (!IsSelectedFile(name)) continue;
                        string target = Path.Combine(stage, name);
                        Directory.CreateDirectory(FileSystemPath(Path.GetDirectoryName(target)));
                        File.Move(FileSystemPath(file), FileSystemPath(target));
                    }
                    Validate(stage, false);
                }
                finally { TryDeleteStage(extracted); }
            }
        }

        static void ExtractSevenZip(string archive, string destination, IEnumerable<string> filenames, CancellationToken cancel)
        {
            string tool = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "7zip", "7zr.exe");
            if (!File.Exists(tool)) throw new FileNotFoundException("7-Zip is missing. Extract or reinstall the complete WeiMirror package.");
            cancel.ThrowIfCancellationRequested();
            var entries = filenames;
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
            foreach (string entry in Directory.EnumerateFileSystemEntries(FileSystemPath(directory)))
            {
                var attributes = File.GetAttributes(FileSystemPath(entry));
                if ((attributes & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("The GitCode archive contains a linked entry.");
                if ((attributes & FileAttributes.Directory) != 0) EnsureRegularEntries(entry);
            }
        }

        static IEnumerable<string> EnumerateExtractedFiles(string root)
        {
            string path = FileSystemPath(root);
            foreach (string file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
                yield return Path.Combine(root, file.Substring(path.Length + 1));
        }

    }
}
