using System;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Controls;
namespace Pavilion {
    internal static class LiveTest {
        [STAThread] public static int Main() {
            var app=new Application();
            var panel=new Panel();
            var win=panel.Window;
            win.ShowInTaskbar=false;
            win.ShowActivated=false;
            win.Opacity=0;
            using(var log=new StreamWriter(new FileStream(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"hold-"+DateTime.Now.ToString("HHmmssfff")+".txt"),FileMode.CreateNew))) {
                log.AutoFlush=true;
                int step=0;
                var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(1000)};
                Action<string> click=name=>((Button)win.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Func<string,string> value=name=>((TextBlock)win.FindName(name)).Text;
                timer.Tick+=delegate {
                    step++; if(step==17 || step==68) SlowRead.delays=2;
                    log.WriteLine(step+" "+value("Status")+" "+value("Cpu")+" "+value("Gpu")+" "+value("Hint"));
                    if(value("Status")=="Kontrol gerekli"||value("Status")=="Beklemede"||step>=131) {
                        timer.Stop(); win.Close();
                        if(win.IsVisible){ win.Opacity=1;win.ShowInTaskbar=true; }
                    } else if(step==1 && value("Status")=="Salt okunur" && ((Button)win.FindName("Max")).IsEnabled) click("Max");
                    else if(step==128 && value("Status")=="Tam hız") click("Monitor");
                    else if(step==130 && value("Status")=="Salt okunur" && ((Button)win.FindName("Max")).IsEnabled) click("Max");
                };
                timer.Start();
                panel.Run(app);
                using(var f=new Fans()) {
                    var s=f.Read();
                    log.WriteLine("Closed "+s);
                    return s.CpuTarget==255 && s.GpuTarget==255 ? 0 : 1;
                }
            }
        }
    }
}

namespace Pavilion {
    sealed class SlowRead : IFans {
        internal static int delays;
        readonly Fans real=new Fans();
        public Sample Read() {
            if(delays>0){delays--; throw new System.TimeoutException("Fan yanıtı gecikti (00/3/1).");}
            return real.Read();
        }
        public void Max(){real.Max();}
        public void Auto(){real.Auto();}
        public void Dispose(){real.Dispose();}
    }
}
