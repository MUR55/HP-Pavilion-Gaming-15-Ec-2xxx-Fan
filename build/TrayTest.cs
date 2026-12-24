using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Threading;
namespace Pavilion {
    static class TrayTest {
        [STAThread] static int Main(){
            using(var log=new StreamWriter(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"tray-test.txt"))){
                log.AutoFlush=true;
                using(var sensor=new CpuTemperature()) log.WriteLine("CPU sensor: "+sensor.Read()+" C");
                var app=new Application();
                var p=new Panel();
                var w=p.Window;
                int step=0;
                var t=new DispatcherTimer {Interval=TimeSpan.FromSeconds(2)};
                t.Tick+=delegate {
                    step++;
                    var tray=typeof(Panel).GetField("tray",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(p);
                    var temp=tray.GetType().GetField("last",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(tray);
                    log.WriteLine(step+" visible="+w.IsVisible+" CPU="+temp);
                    if(step==1) w.WindowState=WindowState.Minimized;
                    if(step==2) {
                        if(w.IsVisible) throw new Exception("Minimize failed");
                        typeof(Panel).GetMethod("ShowWindow",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(p,null);
                    }
                    if(step==3){
                        if(!w.IsVisible)throw new Exception("Restore failed");
                        w.Close();
                    }
                    if(step==4){
                        if(w.IsVisible || temp==null)throw new Exception("Close to tray or sensor failed");
                        t.Stop();p.Exit();
                    }
                };
                t.Start();p.Run(app);log.WriteLine("PASS tray minimize, restore, close, live temperature, exit");
            }
            return 0;
        }
    }
}
