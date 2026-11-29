using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using MirrorDesk;
internal class RuntimeTests {
    static readonly Type Pack = typeof(RuntimePack);
    const BindingFlags Flags = BindingFlags.Static | BindingFlags.NonPublic;
    static void Check(bool x, string test) { if(!x) throw new Exception(test); Console.WriteLine("PASS " + test); }
    static void Put(ZipArchive z, string name, string value) { using(var w = new StreamWriter(z.CreateEntry(name).Open())) w.Write(value); }
    sealed class CancelOnRead : MemoryStream {
        readonly CancellationTokenSource signal;
        internal CancelOnRead(CancellationTokenSource signal) : base(new byte[256 * 1024]) { this.signal = signal; }
        public override int Read(byte[] buffer, int offset, int count) {
            int result = base.Read(buffer,offset,count);
            signal.Cancel();
            return result;
        }
    }
    static int Main() {
        try { Run(); Console.WriteLine("Runtime checks finished"); return 0; }
        catch (Exception ex) { Console.Error.WriteLine(ex.GetType().Name + ": " + ex.Message); return 1; }
    }
    static void Run() {
        string home=Path.Combine(Environment.CurrentDirectory, "work", "runtime-fixture-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(home);
        string previousDataRoot=Environment.GetEnvironmentVariable("WEIMIRROR_DATA_ROOT");
        try {
            Environment.SetEnvironmentVariable("WEIMIRROR_DATA_ROOT",Path.Combine(home,"Data"));
            Check(RuntimePack.GetDownloadDirectory("")==Path.Combine(home,"Data","packs"),"existing installs retain their default folder");
            string custom=Path.Combine(home,"自定义下载","Apple components");
            Check(RuntimePack.GetDownloadDirectory(custom)==custom,"download folder accepts spaces and Unicode");
            Check(RuntimePack.NormalizeDownloadDirectory(@"C:relative")=="" && RuntimePack.NormalizeDownloadDirectory(@"\relative")=="","relative Windows paths rejected");
            Check(RuntimePack.OrderSources("auto", 15, 50, 90, 20).SequenceEqual(new[]{"github","gitcode"}),"automatic mode uses ping when both downloads respond");
            Check(RuntimePack.OrderSources("auto", 15, null, null, 40).SequenceEqual(new[]{"gitcode","github"}),"a ping response does not override an unavailable download");
            Check(RuntimePack.OrderSources("auto", null, null, 80, 40).SequenceEqual(new[]{"gitcode","github"}),"HTTPS latency is used when ping is blocked");
            Check(RuntimePack.OrderSources("gitcode", 15, 50, 90, null).SequenceEqual(new[]{"gitcode"}),"manual selection uses only the chosen source");
            string stage = Path.Combine(home,"engine");
            Directory.CreateDirectory(stage);
            var required=(HashSet<string>)Pack.GetField("Files",Flags).GetValue(null);
            var hashes=(Dictionary<string,string>)Pack.GetField("WirelessHashes",Flags).GetValue(null);
            using(var bytes=new MemoryStream()){
                using(var z=new ZipArchive(bytes, ZipArchiveMode.Create,true)){
                    string prefix = "iPhoneMirror-v1.8.3-win-x64/";
                    foreach(var rel in required) Put(z,prefix + rel,"Test-only synthetic file: " + rel);
                    Put(z,prefix+"CHANGELOG.md","## [Unreleased]\n## [1.8.3] - test\n");
                    Put(z,prefix+"Wireless/licenses/SOURCE.md","notice");
                    Put(z,prefix+"licenses/text.txt","notice");
                    Put(z,prefix+"iPhoneMirror.exe","ignored");
                    Put(z,prefix+"AppleMobileDeviceSupport64.msi","optional");
                    Put(z,prefix+"tools/ffmpeg/ffmpeg.exe","ignored");
                    Put(z,prefix+"tools/dummy/iPhoneMirror.Core.dll","ignored");
                }
                bytes.Position=0;
                using(var z=new ZipArchive(bytes,ZipArchiveMode.Read,true))
                    Pack.GetMethod("Extract",Flags).Invoke(null,new object[]{z,stage,null,CancellationToken.None});
            }
            Check(required.All(x=>File.Exists(Path.Combine(stage,x))) && File.Exists(Path.Combine(stage,@"Wireless\licenses\SOURCE.md")), "required files plus licences extracted from wrapped ZIP");
            Check(File.Exists(Path.Combine(stage,"AppleMobileDeviceSupport64.msi")),"optional official Apple MSI retained");
            Check(!File.Exists(Path.Combine(stage,"iPhoneMirror.exe"))&&!Directory.Exists(Path.Combine(stage,"tools")),"upstream GUI omitted");
            try { RuntimePack.UseDirectory(stage); throw new Exception("bad DLL accepted"); } catch (InvalidDataException) { Check(true,"invalid wireless codec hashes rejected"); }
            // QA fixtures never enter the deliverable. Permit the exact synthetic bytes for subsequent path tests.
            foreach(var name in hashes.Keys.ToArray()) using(var h=SHA256.Create()) using(var f=File.OpenRead(Path.Combine(stage,"Wireless",name)))
                hashes[name]=BitConverter.ToString(h.ComputeHash(f)).Replace("-","").ToLowerInvariant();
            Check(RuntimePack.UseDirectory(stage)==stage && RuntimePack.Find()==stage,"select and rediscover nested external package");
            string sevenZip=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"7zip","7zr.exe");
            if(File.Exists(sevenZip)) TestMirror(sevenZip,home,stage,custom);
            string damaged = Path.Combine(home, "older-cached-engine");
            Directory.CreateDirectory(damaged);
            foreach (string rel in required.Concat(new[] { "CHANGELOG.md" })) {
                var path = Path.Combine(damaged,rel);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.Copy(Path.Combine(stage,rel),path);
            }
            File.WriteAllText(Path.Combine(damaged,"Wireless","dnssd.dll"),"Damaged cache");
            File.WriteAllText(Path.Combine(home,"Data","pack-v1.8.3.txt"), damaged);
            Check(RuntimePack.UseDirectory(stage)==stage && RuntimePack.Find()==stage,"explicit repair is remembered across restarts despite an older managed cache");
            using (var cancel = new CancellationTokenSource())
            using (var stream = new CancelOnRead(cancel)) {
                try { Pack.GetMethod("DigestStream",Flags).Invoke(null,new object[]{stream,cancel.Token}); throw new Exception("hash ignored mid-read cancellation"); }
                catch (TargetInvocationException e) { Check(e.InnerException is OperationCanceledException,"directory verification observes cancellation during hashing"); }
                try { RuntimePack.UseDirectory(damaged,cancel.Token); throw new Exception("cancelled selection accepted"); }
                catch (OperationCanceledException) { Check(RuntimePack.Find()==stage,"cancelled selection leaves previous verified directory active"); }
            }
            string source = Path.Combine(home,"myapp.exe");
            File.WriteAllText(source,"fictional exe");
            string target = RuntimePack.PrepareHost(stage,source);
            Check(File.Exists(target)&&File.Exists(Path.Combine(Path.GetDirectoryName(target),"iPhoneMirror.UsbConfigurationSwitch.exe")),"worker adjacent to switch");
            Check(RuntimePack.PrepareHost(stage,target)==target,"running worker is idempotent");
            File.Delete(Path.Combine(Path.GetDirectoryName(target),"libusb0.dll"));
            string repaired=RuntimePack.PrepareHost(stage,source);
            Check(repaired!=target && RuntimePack.PrepareHost(stage,repaired)==repaired,"damaged cache recovers");
            try { RuntimePack.PrepareAsync(source,null,CancellationToken.None).GetAwaiter().GetResult(); throw new Exception("bad zip accepted"); } catch(InvalidDataException) { Check(true,"incorrect ZIP byte size rejected"); }
            Check(RuntimePack.Find()==stage && !Directory.EnumerateFileSystemEntries(Path.Combine(home,"Data","packs")).Any(),"failed import leaves previous runtime intact / staging cleaned");
            using(var zbytes=new MemoryStream()){
                using(var z=new ZipArchive(zbytes,ZipArchiveMode.Create,true)){
                    Put(z,"iPhoneMirror.Core.dll","x");
                    Put(z,"licenses/../../escape","bad");
                }
                zbytes.Position=0;
                using(var z=new ZipArchive(zbytes,ZipArchiveMode.Read,true)){
                    try { Pack.GetMethod("Extract",Flags).Invoke(null,new object[]{z,stage,null,CancellationToken.None}); throw new Exception("bad path accepted"); }
                    catch(TargetInvocationException e) { Check(e.InnerException is InvalidDataException,"traversal rejected"); }
                }
            }
        } finally {
            Environment.SetEnvironmentVariable("WEIMIRROR_DATA_ROOT",previousDataRoot);
            Directory.Delete(home,true);
        }
    }

    static void TestMirror(string sevenZip, string home, string stage, string custom)
    {
        string archive=Path.Combine(home,"mirror fixture.7z");
        string root=Path.Combine(home,"iPhoneMirror-v1.8.3-win-x64");
        Directory.Move(stage,root);
        try
        {
            using(var process=Process.Start(new ProcessStartInfo(sevenZip,
                "a -t7z -bso0 -bsp0 \"" + archive + "\" iPhoneMirror-v1.8.3-win-x64") {
                    WorkingDirectory=home, UseShellExecute=false, CreateNoWindow=true }))
            {
                process.WaitForExit();
                Check(process.ExitCode==0,"7-Zip creates a genuine wrapped 7z fixture");
            }
        }
        finally { Directory.Move(root,stage); }
        var expected=Directory.EnumerateFiles(stage,"*",SearchOption.AllDirectories).ToDictionary(
            file=>file.Substring(stage.Length+1).Replace('\\','/'),
            file=> { using(var hash=SHA256.Create()) using(var source=File.OpenRead(file))
                return BitConverter.ToString(hash.ComputeHash(source)).Replace("-","").ToLowerInvariant(); });
        var wrong=new Dictionary<string,string>(expected) { ["iPhoneMirror.Core.dll"]=new String('0',64) };
        var unpack=Pack.GetMethod("UnpackMirror",Flags);
        Directory.CreateDirectory(custom);
        try {
            unpack.Invoke(null,new object[]{archive,Path.Combine(custom,"reject"),wrong,null,CancellationToken.None});
            throw new Exception("unverified 7z accepted");
        } catch(TargetInvocationException e) { Check(e.InnerException is InvalidDataException,"7z component hash mismatch rejected"); }
        unpack.Invoke(null,new object[]{archive,custom,expected,null,CancellationToken.None});
        Check(File.Exists(Path.Combine(custom,"iPhoneMirror.Core.dll")) &&
            File.Exists(Path.Combine(custom,@"Wireless\licenses\SOURCE.md")) &&
            !Directory.Exists(custom+"-7z"), "7z unpacks verified components under a Unicode custom folder and cleans staging");
        string old=RuntimePack.Find();
        try {
            RuntimePack.PreparePackageAsync(Guid.NewGuid(),archive,custom,"github",null,CancellationToken.None).GetAwaiter().GetResult();
            throw new Exception("invalid import accepted");
        } catch(InvalidDataException) {
            Check(RuntimePack.Find()==old && !Directory.GetDirectories(RuntimePack.ComponentDownloadDirectory,".unpack-*").Any(),
                "failed import preserves the active runtime and cleans staging");
        }
    }
}
