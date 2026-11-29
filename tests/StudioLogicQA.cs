using System;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;

static class StudioLogicQA
{
    const BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr CommandLineToArgvW(string command,out int count);
    [DllImport("kernel32.dll")]static extern IntPtr LocalFree(IntPtr memory);
    static int count;
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);Console.WriteLine("PASS "+message);count++;}
    static object Call(Type type,string name,params object[] args){return type.GetMethod(name,Flags).Invoke(null,args);}
    static int Main(string[] args)
    {
        try {
            var app=Assembly.LoadFrom(System.IO.Path.GetFullPath(args[0]));
            var settingsType=app.GetType("MirrorDesk.StudioSettings",true);var settings=Activator.CreateInstance(settingsType);
            Action<string,object> set=(name,value)=>settingsType.GetProperty(name).SetValue(settings,value,null);
            Func<string,object> get=name=>settingsType.GetProperty(name).GetValue(settings,null);
            var android=app.GetType("MirrorDesk.AndroidReceiver",true);var process=app.GetType("MirrorDesk.ProcessArguments",true);
            set("Serial","192.168.1.9:5555");set("Platform","android");set("NativeResolution",false);set("Width",2560);set("Height",1440);set("Fps",120);set("AudioBuffer",15);set("VideoBitrate",16);set("AudioBitrate",96);set("Record",true);set("RecordPath",@"C:\Capture folder\new movie.mkv");
            var command=(string[])Call(android,"BuildArguments",settings);
            foreach(var option in new[]{"--serial=192.168.1.9:5555","--max-size=2560","--max-fps=120","--audio-buffer=15","--video-bit-rate=16M","--audio-bit-rate=96K","--video-buffer=0",@"--record=C:\Capture folder\new movie.mkv"})Check(command.Contains(option),"actual Android arguments include "+option);
            Check(!(bool)Call(android,"ValidSerial","bad\" & whoami"),"untrusted device serial cannot inject arguments");
            Check((bool)Call(android,"ValidAddress","192.168.1.9:5555")&&!(bool)Call(android,"ValidAddress","host:70000")&&!(bool)Call(android,"ValidAddress","host:5555 --evil"),"wireless host and port validation rejects malformed endpoints");
            var samples=new[]{"simple","two words",@"C:\trailing path\","a\"b",@"C:\a\"+"\""+@"quoted\path","","设备名称"};
            foreach(var sample in samples) {
                string quoted=(string)Call(process,"Quote",sample);int length;var argv=CommandLineToArgvW("test.exe "+quoted,out length);
                try {Check(length==2&&Marshal.PtrToStringUni(Marshal.ReadIntPtr(argv,IntPtr.Size))==sample,"Windows argument quoting round-trips a literal argument");}finally{LocalFree(argv);}
            }
            set("AudioBuffer",400);set("VideoBitrate",999);set("Width",99999);set("Seed","bad");settingsType.GetMethod("Validate").Invoke(settings,null);
            Check((int)get("AudioBuffer")==200&&(int)get("VideoBitrate")==100&&(int)get("Width")==7680&&(string)get("Seed")=="#6750A4","settings validation bounds latency, bitrate, resolution and seed color");
            set("Serial","malicious\" serial");
            try {Call(android,"BuildArguments",settings);throw new Exception("invalid serial was accepted");}catch(TargetInvocationException e){Check(e.InnerException is ArgumentException,"launch refuses invalid selected devices");}
            Console.WriteLine(count+" Studio logic checks passed");return 0;
        } catch(Exception error){Console.Error.WriteLine(error);return 1;}
    }
}
