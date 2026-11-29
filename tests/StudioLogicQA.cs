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
            Check((int)get("AudioBuffer")==200&&(int)get("VideoBitrate")==100&&(int)get("Width")==3840&&(int)get("Height")==2160&&(string)get("Seed")=="#6750A4","settings validation migrates out-of-range sizes to the largest resolution preset");
            set("Width",1100);set("Height",2400);settingsType.GetMethod("Validate").Invoke(settings,null);
            Check((int)get("Width")==2560&&(int)get("Height")==1440,"a saved nonstandard portrait size migrates to the closest preset");
            var airPlayProfile=settingsType.GetMethod("AirPlayDisplayProfile",Flags);
            Check(airPlayProfile!=null,"AirPlay has an explicit compatibility policy for automatic resolution");
            set("NativeResolution",true);set("Fps",60);
            object profile=airPlayProfile.Invoke(settings,null);
            Func<string,int> field=name=>(int)profile.GetType().GetField(name,Flags).GetValue(profile);
            Check(field("Width")==1920&&field("Height")==1080&&field("Fps")==60,"automatic AirPlay uses the supported 1080p60 receiver profile");
            set("Fps",30);profile=airPlayProfile.Invoke(settings,null);
            Check(field("Width")==1280&&field("Height")==720&&field("Fps")==30,"automatic AirPlay honors 30 fps through the supported 720p30 profile");
            set("NativeResolution",false);profile=airPlayProfile.Invoke(settings,null);
            Check(field("Width")==2560&&field("Height")==1440&&field("Fps")==30,"manually selected 2K and fps reach the AirPlay profile");
            set("Serial","malicious\" serial");
            try {Call(android,"BuildArguments",settings);throw new Exception("invalid serial was accepted");}catch(TargetInvocationException e){Check(e.InnerException is ArgumentException,"launch refuses invalid selected devices");}
            Console.WriteLine(count+" Studio logic checks passed");return 0;
        } catch(Exception error){Console.Error.WriteLine(error);return 1;}
    }
}
