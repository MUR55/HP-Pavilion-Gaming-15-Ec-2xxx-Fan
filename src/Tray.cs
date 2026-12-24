using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Forms=System.Windows.Forms;

namespace Pavilion {
    internal sealed class CpuTemperature : IDisposable {
        readonly Port port;
        readonly Mutex access;
        internal CpuTemperature() {
            Machine.Check();
            access=new Mutex(false,@"Global\Access_PCI");
            try { port=new Port("AMDFamily17.bin"); }
            catch { access.Dispose(); throw; }
        }
        internal static int Decode(uint raw) {
            double degrees=(raw >> 21)*0.125;
            if((raw & 0x80000)!=0 || (raw & 0x30000)==0x30000) degrees-=49;
            if(degrees<1 || degrees>125) throw new IOException("Geçersiz CPU sıcaklığı.");
            return (int)Math.Round(degrees);
        }
        internal int Read() {
            bool held=false;
            try {
                try { held=access.WaitOne(100); } catch(AbandonedMutexException) { held=true; }
                if(!held) throw new TimeoutException();
                return Decode(port.ReadCpuTemperatureRegister());
            } finally { if(held) access.ReleaseMutex(); }
        }
        public void Dispose() { port.Dispose(); access.Dispose(); }
    }

    internal sealed class TemperatureTray : IDisposable {
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
        readonly Forms.NotifyIcon notify=new Forms.NotifyIcon();
        readonly Forms.ContextMenuStrip menu=new Forms.ContextMenuStrip();
        readonly Forms.ToolStripMenuItem monitor, max;
        Icon icon;
        CpuTemperature sensor;
        int? last;
        int? drawn;
        internal TemperatureTray(Action open, Action auto, Action full, Action exit) {
            menu.Items.Add("Pavilion Fan'ı aç",null,delegate { open(); });
            menu.Items.Add(new Forms.ToolStripSeparator());
            monitor=(Forms.ToolStripMenuItem)menu.Items.Add("Salt okunur",null,delegate { auto(); });
            max=(Forms.ToolStripMenuItem)menu.Items.Add("Tam hız",null,delegate { full(); });
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("Çıkış",null,delegate { exit(); });
            notify.ContextMenuStrip=menu;
            notify.MouseClick+=delegate(object sender,Forms.MouseEventArgs e) { if(e.Button==Forms.MouseButtons.Left) open(); };
            SetIcon(null);
            notify.Text="Pavilion Fan | CPU sıcaklığı bekleniyor";
            notify.Visible=true;
        }
        void SetIcon(int? value) {
            if(icon!=null && drawn==value) return;
            string label=value.HasValue?value.Value.ToString():"--";
            using(var bmp=new Bitmap(32,32))
            using(var g=Graphics.FromImage(bmp))
            using(var ink=new SolidBrush(!value.HasValue?Color.LightGray:value.Value>85?Color.Red:value.Value>=70?Color.Gold:Color.FromArgb(85,231,191)))
            using(var glyphs=new GraphicsPath())
            using(var font=new FontFamily("Arial")) {
                g.Clear(Color.Transparent);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                glyphs.AddString(label,font,(int)FontStyle.Bold,32,PointF.Empty,StringFormat.GenericTypographic);
                RectangleF bounds=glyphs.GetBounds();
                float scale=Math.Min(28f/bounds.Width,26f/bounds.Height), width=bounds.Width*scale, height=bounds.Height*scale;
                using(var matrix=new Matrix(width/bounds.Width,0,0,height/bounds.Height,
                    (32f-width)/2f-bounds.X*scale,(32f-height)/2f-bounds.Y*scale)) {
                    glyphs.Transform(matrix);
                }
                g.FillPath(ink,glyphs);
                var h=bmp.GetHicon();
                Icon next;
                try { using(var borrowed=Icon.FromHandle(h)) next=(Icon)borrowed.Clone(); }
                finally { DestroyIcon(h); }
                notify.Icon=next;
                if(icon!=null) icon.Dispose();
                icon=next; drawn=value;
            }
        }
        internal int? Update(string mode,bool canAuto,bool canMax,bool running) {
            monitor.Enabled=canAuto; max.Enabled=canMax;
            monitor.Checked=!running && canAuto; max.Checked=running;
            try {
                if(sensor==null) sensor=new CpuTemperature();
                last=sensor.Read();
            } catch { last=null; }
            SetIcon(last);
            notify.Text="CPU "+(last.HasValue?last.Value+" °C":"—")+" | "+mode;
            return last;
        }
        public void Dispose() {
            notify.Visible=false; notify.Dispose(); menu.Dispose();
            if(icon!=null) icon.Dispose();
            if(sensor!=null) sensor.Dispose();
        }
    }
}
