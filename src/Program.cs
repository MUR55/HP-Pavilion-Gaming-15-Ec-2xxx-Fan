using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Markup;
using System.Windows.Interop;
using System.Threading;
using System.Reflection;
using System.ServiceProcess;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using System.ComponentModel;

namespace Pavilion {
    internal sealed partial class Panel {
        internal readonly Window Window;
        readonly Button monitor, max, action;
        readonly TextBlock cpu, gpu, hint, status, cpuTemperature;
        readonly UniformGrid cpuBar, gpuBar;
        readonly System.Windows.Shapes.Ellipse dot;
        readonly DispatcherTimer timer=new DispatcherTimer();
        readonly DispatcherTimer trayTimer=new DispatcherTimer();
        TemperatureTray tray;
        bool exiting, closed;
        readonly Brush mint=ColorOf("#55E7BF"), blue=ColorOf("#92B4FF"), dim=ColorOf("#323D4C");
        readonly Brush dark=ColorOf("#101B21"), normal=ColorOf("#232B35"), light=ColorOf("#DAE1EC"), warning=ColorOf("#FFCA80");
        IFans fans;
        Control control;
        bool conflict, paused, recover;
        static Brush ColorOf(string hex) {
            var b=(SolidColorBrush)new BrushConverter().ConvertFromString(hex);
            b.Freeze(); return b;
        }
        T Find<T>(string name) where T:class {return Window.FindName(name) as T;}
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int key,ref int value,int size);
        internal Panel() {
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Panel.xaml"))
                Window=(Window)XamlReader.Load(stream);
            monitor=Find<Button>("Monitor"); max=Find<Button>("Max"); action=Find<Button>("Action");
            hint=Find<TextBlock>("Hint"); status=Find<TextBlock>("Status");
            cpu=Find<TextBlock>("Cpu"); gpu=Find<TextBlock>("Gpu");
            cpuTemperature=Find<TextBlock>("CpuTemperature");
            dot=Find<System.Windows.Shapes.Ellipse>("Dot");
            cpuBar=Find<UniformGrid>("CpuBar"); gpuBar=Find<UniformGrid>("GpuBar");
            CreateBar(cpuBar,18); CreateBar(gpuBar,17);
            Window.SourceInitialized+=delegate {
                int darkMode=1; DwmSetWindowAttribute(new WindowInteropHelper(Window).Handle,20,ref darkMode,4);
            };
            SetupFeatures();
            monitor.Click+=delegate { Manual(false); };
            max.Click+=delegate { Manual(true); };
            action.Click+=delegate {
                if(recover) {
                    try { Render(control.Recover(),false); timer.Start(); }
                    catch(Exception ex) { Error(ex); }
                    return;
                }
                if(conflict) {
                    try {
                        using(var svc=new ServiceController("NbfcService")) {
                            if(svc.Status==ServiceControllerStatus.Running) svc.Stop();
                            svc.WaitForStatus(ServiceControllerStatus.Stopped,TimeSpan.FromSeconds(6));
                        }
                    } catch(Exception ex) { Error(ex); return; }
                }
                if(control!=null && control.NeedsReset) Change(false);
                else Connect();
            };
            timer.Interval=TimeSpan.FromSeconds(1.5);
            timer.Tick+=delegate { if(!paused) Tick(); };
            Window.Closing+=delegate(object sender,CancelEventArgs e) {
                if(tray!=null && !exiting) {
                    e.Cancel=true;
                    Window.Hide();
                    return;
                }
                if(!ReturnToBios()) e.Cancel=true;
            };
            Window.StateChanged+=delegate {
                if(tray!=null && Window.WindowState==WindowState.Minimized) Window.Hide();
            };
            Window.Closed+=delegate { closed=true; timer.Stop(); trayTimer.Stop(); SystemEvents.PowerModeChanged-=Power; DisposeFans(); };
        }
        void ShowWindow() {
            Window.Show();
            Window.WindowState=WindowState.Normal;
            Window.Activate();
        }
        internal void Exit() {
            exiting=true;
            Window.Close();
            if(!closed) { exiting=false; ShowWindow(); }
            else Application.Current.Shutdown();
        }
        void UpdateTray() {
            if(tray!=null && !paused) {
                int? temperature=tray.Update(status.Text,monitor.IsEnabled,max.IsEnabled,control!=null && control.Running);
                cpuTemperature.Text=temperature.HasValue?temperature.Value+" °C":"— °C";
                cpuTemperature.Foreground=!temperature.HasValue?light:temperature.Value>85?ColorOf("#FF4D4D"):temperature.Value>=70?warning:mint;
            }
        }
        void CreateBar(UniformGrid bar,int n) {
            for(int i=0;i<n;i++) bar.Children.Add(new Border{Margin=new Thickness(0,0,2,0),CornerRadius=new CornerRadius(1.5),Background=dim});
        }
        void Value(UniformGrid bar,TextBlock text,int n,Brush color) {
            int total=bar.Children.Count;
            // Allow one extra step at the top of the scale. Larger outliers
            // leave only that fan blank until its next valid reading.
            if(n==total+1) n=total;
            text.Text=n<0 || n>total ? "—" : "%"+Math.Round(n*100.0/total);
            for(int i=0;i<total;i++) ((Border)bar.Children[i]).Background=(i<n && n<=total)?color:dim;
        }
        void Select(Button btn,bool active) {
            btn.Background=active?mint:normal; btn.Foreground=active?dark:light;
        }
        internal void Render(Sample s,bool running) {
            timer.Interval=TimeSpan.FromMilliseconds(1500);
            recover=!running && s.CpuTarget==100 && s.GpuTarget==94;
            action.Visibility=recover ? Visibility.Visible : Visibility.Collapsed;
            if(recover) action.Content="Kontrolü BIOS’a geri ver";
            status.Text=running?"Tam hız":"Salt okunur"; dot.Fill=mint;
            Select(monitor,!running); Select(max,running);
            monitor.IsEnabled=true;
            bool auto=s.CpuTarget==255 && s.GpuTarget==255;
            max.IsEnabled=running || auto;
            Value(cpuBar,cpu,s.Cpu,mint);Value(gpuBar,gpu,s.Gpu,blue);
            hint.Foreground=light;
            bool missing=s.Cpu>cpuBar.Children.Count+1 || s.Gpu>gpuBar.Children.Count+1;
            hint.Text=running && missing?"Tam hız komutu etkin. Eksik fan ölçümü yeniden okunuyor.":
                running?"İki fan da tam hıza ayarlandı. Tepsi menüsünden Çıkış seçilince kontrol BIOS’a döner.":
                auto?"Fan hızlarını BIOS ayarlıyor. Uygulama yalnızca hızları okuyor.":
                recover?"İki fan da tam hızda kalmış. Şu an yalnızca hızlar okunuyor.":
                "Farklı bir fan ayarı algılandı. Tam hız için önce diğer fan kontrolünü kapat.";
        }
        void Error(Exception ex) {
            Events.Add(status.Text+" · "+cpuTemperature.Text+" · "+ex.Message);
            if(ex is System.TimeoutException && control!=null && control.Retrying) {
                status.Text="Yeniden okunuyor"; dot.Fill=warning;
                Value(cpuBar,cpu,-1,mint); Value(gpuBar,gpu,-1,blue);
                Select(monitor,!control.Running); Select(max,control.Running);
                monitor.IsEnabled=control.Running; max.IsEnabled=false;
                action.Visibility=Visibility.Collapsed;
                hint.Foreground=warning;
                hint.Text=control.Running ? "Tam hız isteği korunuyor. Fanların yanıtı bekleniyor." :
                    "Fanların yanıtı bekleniyor. Hız ayarı değişmedi.";
                timer.Interval=TimeSpan.FromMilliseconds(570);
                timer.Start();
                return;
            }
            timer.Stop();
            recover=false;
            try { conflict=Machine.Conflict(); } catch { conflict=false; }
            bool pending=control!=null && control.NeedsReset;
            status.Text=pending?"Kontrol gerekli":"Beklemede"; dot.Fill=warning;
            Value(cpuBar,cpu,-1,mint); Value(gpuBar,gpu,-1,blue);
            Select(monitor,false);Select(max,false); monitor.IsEnabled=pending;max.IsEnabled=false;
            hint.Foreground=warning;
            hint.Text=conflict?"NBFC hizmeti çalışıyor. Fanları okumak için hizmeti bu oturumda durdurabilirsin.":ex.Message;
            action.Content=conflict?"NBFC hizmetini durdur ve bağlan":pending?"BIOS’a dönüşü tekrar dene":"Yeniden dene";
            action.Visibility=Visibility.Visible;
        }
        void DisposeFans() {
            if(fans!=null) {fans.Dispose();fans=null;control=null;}
        }
        void Connect() {
            timer.Stop();
            conflict=false;
            try {
                if(control!=null && control.NeedsReset) control.Release();
                DisposeFans();
                Machine.Check();
                conflict=Machine.Conflict();
                if(conflict) { Error(new IOException()); return; }
                fans=new Fans();
                game.Reset();
                control=new Control(fans,null,Events.Add);
                Render(control.Poll(),false);
                timer.Start();
            } catch(Exception e) { Error(e); }
        }
        void Change(bool full) {
            if(control==null || (full && control.Running)) return;
            try {
                var result=full?control.Start():control.Release();
                Events.Add((full?"Tam hız":"Salt okunur")+" · "+result);
                Render(result,full);
                timer.Start();
            }
            catch(Exception e) { Error(e); }
        }
        void Tick() {
            if(control==null) return;
            try { Render(control.Poll(),control.Running); }
            catch(Exception e) { Error(e); }
        }
        internal bool ReturnToBios() {
            if(control==null || !control.NeedsReset) return true;
            try {Render(control.Release(),false);return true;}
            catch(Exception e){Error(e);return false;}
        }
        void Power(object sender,PowerModeChangedEventArgs e) {
            if(e.Mode==PowerModes.StatusChange || Window.Dispatcher.HasShutdownStarted) return;
            Window.Dispatcher.Invoke(new Action(delegate {
                paused=e.Mode==PowerModes.Suspend;
                if(paused) ReturnToBios(); else Connect();
            }));
        }
        internal void Run(Application app) {
            app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
            Events.Add("Pavilion Fan başlatıldı.");
            try {
                Connect();
                tray=new TemperatureTray(ShowWindow,()=>Manual(false),()=>Manual(true),Exit);
                trayTimer.Interval=TimeSpan.FromSeconds(2);
                trayTimer.Tick+=delegate { UpdateTray(); CheckGame(); };
                UpdateTray();
                trayTimer.Start();
                CheckGame();
                SystemEvents.PowerModeChanged+=Power;
                app.SessionEnding+=delegate {exiting=true;ReturnToBios();};
                app.DispatcherUnhandledException+=delegate {ReturnToBios();};
                app.Run();
            } finally {
                trayTimer.Stop();
                timer.Stop();
                SystemEvents.PowerModeChanged-=Power;
                if(tray!=null) { tray.Dispose(); tray=null; }
                ReturnToBios(); DisposeFans();
            }
        }
    }
    internal static class Program {
        [STAThread] public static void Main() {
            bool first;
            using(var instance=new Mutex(true,@"Global\PavilionFan_88DF",out first)) {
                if(!first){MessageBox.Show("Pavilion Fan zaten açık.","Pavilion Fan");return;}
                try { var app=new Application();new Panel().Run(app); }
                catch(Exception e) {MessageBox.Show(e.GetBaseException().Message,"Pavilion Fan",MessageBoxButton.OK,MessageBoxImage.Warning);}
            }
        }
    }
}
