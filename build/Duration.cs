using System;
using System.IO;
using System.Threading;
namespace Pavilion {
    static class Probe {
        public static int Main(string[] args) {
            bool test=args.Length==1 && args[0]=="--cycle";
            string name=test?"duration":"observe";
            using(var file=new FileStream(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name+"-"+DateTime.Now.ToString("HHmmssfff")+".txt"),FileMode.CreateNew,FileAccess.Write))
            using(var log=new StreamWriter(file)) {
                log.AutoFlush=true;
                try {
                    
                    using(var first=new Fans())log.WriteLine("Live "+first.Read());
                    foreach(var p in System.Diagnostics.Process.GetProcessesByName("PavilionFan")) {
                        if(!String.Equals(p.MainModule.FileName,Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,@"..\PavilionFan.exe")),StringComparison.OrdinalIgnoreCase))return 2;
                        if(!p.CloseMainWindow() || !p.WaitForExit(4000))return 3;
                    }
                    using(var single=new Mutex(false,@"Global\PavilionFan_88DF")){
                    if(!single.WaitOne(0)) return 4;
                    using(var fan=new Fans()) {
                        for(int i=0;i<(test?3:15);i++) {
                            try {
                            Sample s=fan.Read();
                            log.WriteLine("Before "+s);
                            if(test && (s.Cpu>18 || s.Gpu>17 || s.CpuTarget!=255 || s.GpuTarget!=255)) throw new IOException("Unexpected initial data");
                            } catch(Exception e){if(test)throw; log.WriteLine(e.Message);}
                            Thread.Sleep(test?700:400);
                        }
                        if(test) {
                            try {
                                fan.Max();
                                for(int i=0;i<55;i++) {
                                    Thread.Sleep(1000);
                                    Sample s=fan.Read();
                                    log.WriteLine((i+1)+"s "+s);
                                    if(s.CpuTarget!=100 || s.GpuTarget!=94) break;
                                }
                            } finally {
                                for(int i=1;i<=4;i++) {
                                    try {
                                        fan.Auto();
                                        Thread.Sleep(100);
                                        Sample s=fan.Read();
                                        log.WriteLine("Reset "+s);
                                        if(s.CpuTarget==255 && s.GpuTarget==255) break;
                                        throw new IOException("Reset unconfirmed");
                                    } catch(Exception e) { log.WriteLine(e.Message); if(i==4) throw; Thread.Sleep(200); }
                                }
                            }
                            for(int i=0;i<6;i++) {Thread.Sleep(1000);log.WriteLine("After "+fan.Read());}
                        }
                    }
                    }return 0;
                } catch(Exception e) {log.WriteLine(e); return 1;}
            }
        }
    }
}

