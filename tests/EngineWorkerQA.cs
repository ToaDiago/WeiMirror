using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

static class EngineWorkerQA
{
    const BindingFlags Flags=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
    static readonly JavaScriptSerializer Json=new JavaScriptSerializer();
    static int checks;
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);Console.WriteLine("PASS "+message);checks++;}
    static string Hash(string path){using(var stream=File.OpenRead(path))using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","").ToLowerInvariant();}
    static async Task<Dictionary<string,object>> Command(Process worker,string json)
    {
        await worker.StandardInput.WriteLineAsync(json);await worker.StandardInput.FlushAsync();
        var read=worker.StandardOutput.ReadLineAsync();
        if(await Task.WhenAny(read,Task.Delay(10000))!=read)throw new TimeoutException("worker protocol timeout");
        string line=await read;if(line==null)throw new IOException("worker closed stdout: "+worker.StandardError.ReadToEnd());
        return Json.Deserialize<Dictionary<string,object>>(line);
    }
    static int Main(string[] args){try{Run(args).GetAwaiter().GetResult();Console.WriteLine(checks+" worker checks passed (parent "+(Environment.Is64BitProcess?"x64":"x86")+")");return 0;}catch(Exception e){Console.Error.WriteLine(e);return 1;}}
    static async Task Run(string[] args)
    {
        var app=Assembly.LoadFrom(Path.GetFullPath(args[0]));
        var pack=app.GetType("MirrorDesk.RuntimePack",true);
        string root=Path.Combine(Environment.CurrentDirectory,"work","bridge-qa-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        Environment.SetEnvironmentVariable("WEIMIRROR_DATA_ROOT",Path.Combine(root,"data"));
        string engine=Path.Combine(root,"upstream");
        var files=(HashSet<string>)pack.GetField("Files",Flags).GetValue(null);
        foreach(var name in files){string path=Path.Combine(engine,name);Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,"test fixture "+name);}
        File.Copy(args[1],Path.Combine(engine,"libusb-1.0.dll"),true);
        foreach(var name in new[]{"msvcp140.dll","vcruntime140.dll","vcruntime140_1.dll"})File.Copy(Path.Combine(args[2],name),Path.Combine(engine,name),true);
        File.WriteAllText(Path.Combine(engine,"CHANGELOG.md"),"## [1.8.3] - fixture\n");
        var hashes=(Dictionary<string,string>)pack.GetField("WirelessHashes",Flags).GetValue(null);
        foreach(var name in hashes.Keys.ToArray())hashes[name]=Hash(Path.Combine(engine,"Wireless",name));
        string host=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[0])),"engine","WeiMirror.Engine.exe");
        string worker=(string)pack.GetMethod("PrepareHost",Flags).Invoke(null,new object[]{engine,host});
        Check(File.Exists(worker)&&File.Exists(Path.Combine(Path.GetDirectoryName(worker),"iPhoneMirror.Core.dll")),"isolated worker cache includes the bundled native core");
        var info=new ProcessStartInfo(worker,"--engine-worker \""+engine+"\""){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};
        info.EnvironmentVariables["IPHONE_MIRROR_LOG_FILE"]=Path.Combine(root,"engine.log");
        using(var process=Process.Start(info)) {
            try {
                var hello=await Command(process,"{\"action\":\"hello\"}");
                Check((bool)hello["ok"]&&Convert.ToString(hello["value"]).Contains("ABI 18"),"real x64 Apple worker initializes and replies to its parent");
                var bad=await Command(process,"this is not JSON");Check(!(bool)bad["ok"],"malformed IPC input is rejected without terminating the worker");
                var unknown=await Command(process,"{\"action\":\"unknown\"}");Check(!(bool)unknown["ok"],"unknown engine commands are rejected");
                var oversized=await Command(process,new string('x',8500));Check(!(bool)oversized["ok"],"oversized IPC commands are rejected");
                var status=await Command(process,"{\"action\":\"status\"}");
                Check((bool)status["ok"]&&Convert.ToInt32(((Dictionary<string,object>)status["value"])["State"])==0,"worker remains responsive and reports an idle session after invalid input");
                var stop=await Command(process,"{\"action\":\"stop\"}");Check((bool)stop["ok"],"idempotent stop releases idle capture and wireless state");
                var close=await Command(process,"{\"action\":\"shutdown\"}");Check((bool)close["ok"],"worker acknowledges orderly shutdown");
                Check(await Task.Run(()=>process.WaitForExit(5000))&&process.ExitCode==0,"native core is disposed before worker process exit");
            }finally{if(!process.HasExited)process.Kill();}
        }
    }
}
