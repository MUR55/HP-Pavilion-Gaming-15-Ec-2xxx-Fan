using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
namespace Pavilion {
    static class StartupTest {
        [STAThread] static int Main(){
            using(var log=new StreamWriter(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"startup-test.txt"))){
                log.AutoFlush=true;
                var app=new Application();
                var p=new Panel();
                var w=p.Window;
                int step=0;
                var t=new DispatcherTimer {Interval=TimeSpan.FromSeconds(2)};
                t.Tick+=delegate {
                    step++;
                    var temp=(TextBlock)w.FindName("CpuTemperature");
                    log.WriteLine(step+" visible="+w.IsVisible+" CPU="+temp.Text);
                    if(step==1) {
                        if(w.IsVisible || temp.Text.Contains("—"))throw new Exception("Hidden startup or temperature failed");
                        typeof(Panel).GetMethod("ShowWindow",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(p,null);
                    }
                    if(step==2){
                        if(!w.IsVisible || temp.Text.Contains("—"))throw new Exception("Show failed");
                        w.Close();
                    }
                    if(step==3){
                        if(w.IsVisible)throw new Exception("Close to tray failed");
                        t.Stop(); p.Exit();
                    }
                };
                t.Start();p.Run(app);log.WriteLine("PASS");
            }
            return 0;
        }
    }
}
