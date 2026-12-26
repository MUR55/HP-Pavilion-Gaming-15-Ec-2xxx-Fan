using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Pavilion {
    internal class Fake : IFans {
        internal int writes, resets, reads, delayRead;
        internal Sample? glitch;
        internal bool failMax, failRead, ignoreMax, ignoreReset;
        internal Sample s=new Sample(11,9,255,255);
        public Sample Read() {
            reads++;
            if(glitch.HasValue) {
                var result=glitch.Value;
                glitch=null;
                return result;
            }
            if(reads==delayRead) throw new TimeoutException("Fan yanıtı gecikti (00/3/1).");
            if(failRead) {failRead=false;throw new IOException();}
            return s;
        }
        public void Max() {writes++;if(!ignoreMax) s=new Sample(12,10,100,94);if(failMax) throw new IOException();}
        public void Auto() {resets++;if(!ignoreReset)s=new Sample(15,13,255,255);}
        public void Dispose(){}
    }
    internal static class Tests {
        static void Icon(Window window) {
            var rotor=new System.Windows.Controls.ContentControl {
                ContentTemplate=(DataTemplate)window.Resources["Rotor"], Content="#55E7BF"
            };
            rotor.Measure(new Size(25,25));rotor.Arrange(new Rect(0,0,25,25));rotor.UpdateLayout();
            var v=new DrawingVisual();
            using(var dc=v.RenderOpen()){
                dc.DrawRoundedRectangle(window.Background,null,new Rect(2,2,124,124),30,30);
                dc.DrawRectangle(new VisualBrush(rotor),null,new Rect(10,10,108,108));
            }
            var bmp=new RenderTargetBitmap(128,128,96,96,PixelFormats.Pbgra32);bmp.Render(v);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
            using(var bytes=new MemoryStream())
            using(var file=new BinaryWriter(File.Create(@"build\app.ico"))) {
                encoder.Save(bytes);
                file.Write(new byte[]{0,0,1,0,1,0,128,128,0,0,1,0,32,0});
                file.Write((int)bytes.Length);file.Write(22);file.Write(bytes.ToArray());
            }
        }
        static void Check(bool ok) {if(!ok) throw new Exception("Assertion failed");}
        static void Throws(Action action) {
            try { action(); } catch(IOException) {return;}
            throw new Exception("Expected IO failure");
        }
        static void Delayed(Action read) {
            try {read();} catch(TimeoutException) {return;}
            throw new Exception("Expected a temporary timeout");
        }
        static void TimeoutTests() {
            long ms=0;
            var f=new Fake();
            var c=new Control(f,()=>ms);
            f.delayRead=1;
            Delayed(()=>c.Poll());
            Check(c.Retrying && !c.NeedsReset);
            c.Poll();
            Check(!c.Retrying && f.resets==0 && f.writes==0);
            f.delayRead=f.reads+2;
            Delayed(()=>c.Start());
            Check(c.Running && c.NeedsReset && c.Retrying && f.resets==0);
            ms=4999;
            f.delayRead=f.reads+1;
            Delayed(()=>c.Poll());
            Check(c.Running && f.writes==1 && f.resets==0);
            c.Poll();
            Check(c.Running && !c.Retrying && f.writes==1 && f.resets==0);
            ms=30000;
            f.delayRead=f.reads+1;
            Delayed(()=>c.Poll());
            Check(c.Running && c.Retrying);
            c.Release();
            Check(!c.Running && !c.Retrying && !c.NeedsReset && f.resets==1);
            c.Start();
            f.delayRead=f.reads+1;
            Delayed(()=>c.Poll());
            ms+=5000;
            f.delayRead=f.reads+1;
            Throws(()=>c.Poll());
            Check(!c.Running && !c.Retrying && !c.NeedsReset && f.resets==2);
            c.Start();
            f.glitch=new Sample(17,16,9,94);
            int sent=f.writes;
            c.Poll();
            Check(c.Running && f.writes==sent && f.resets==2);
            f.s=new Sample(17,16,100,255);
            c.Poll();
            Check(c.Running && f.writes==sent+1 && f.resets==2);
            f.s=new Sample(17,16,255,255);
            Delayed(()=>c.Poll());
            Check(c.Running && f.resets==2);
            ms+=2600;
            c.Poll();
            Check(c.Running && !c.Retrying && f.writes==sent+2);
            c.Release();
            Check(!c.Running && !c.NeedsReset && f.resets==3);
            var game=new GameMode();
            Check(game.Transition(true,false)==true);
            Check(game.Transition(true,true)==null);
            Check(game.Transition(false,true)==false);
            Check(game.Transition(true,true)==null && game.Transition(false,true)==null);
            Check(game.Transition(true,false)==true);
            game.Manual();
            Check(game.Transition(true,false)==null && game.Transition(false,false)==null);
            Check(Options.ParseGames("cs2.exe, CS2, SquadGame-Win64-Shipping").Length==2);
            Console.WriteLine("PASS second BIOS restore within timeout, game start, exit and manual override");
            Console.WriteLine("PASS intermittent timeout, no redundant writes, manual release during retry, five-second cutoff, target mismatch");
        }
        [STAThread] static void Main() {
            TimeoutTests();
            var f=new Fake(); var c=new Control(f);
            c.Observe();c.Poll();c.Release();
            Check(f.writes+f.resets==0);
            c.Start();c.Poll();Check(c.Running && c.NeedsReset);
            c.Release();Check(!c.Running && !c.NeedsReset && f.resets==1);
            f.failMax=true;Throws(delegate{c.Start();}); Check(f.resets==2 && !c.NeedsReset);
            f.failMax=false;f.ignoreMax=true;Throws(delegate{c.Start();});Check(f.resets==3);
            f.ignoreMax=false;c.Start();f.failRead=true;Throws(delegate{c.Poll();});Check(f.resets==4 && !c.NeedsReset);
            c.Start();f.ignoreReset=true;Throws(delegate{c.Release();});Check(c.NeedsReset && f.resets==7);
            f.ignoreReset=false;c.Release();Check(!c.NeedsReset);
            f.s=new Sample(255,10,255,255);Throws(delegate {c.Start();});
            f.s=new Sample(11,9,13,22);Throws(delegate {c.Start();});
            Check(f.writes==5);
            Throws(delegate{c.Recover();});
            f.s=new Sample(18,17,100,94);c.Poll();Check(f.resets==8);
            c.Recover();Check(f.resets==9 && !c.NeedsReset);
            Console.WriteLine("PASS monitor, max, release, failed send, ignored command, sensor failure, reset retry, limits, conflict");
            var app=new Application();
            var panel=new Panel();
            var speeds=new Fake();
            long elapsed=0;
            var active=new Control(speeds,()=>elapsed);
            active.Start();
            var cpu=(System.Windows.Controls.TextBlock)panel.Window.FindName("Cpu");
            var gpu=(System.Windows.Controls.TextBlock)panel.Window.FindName("Gpu");
            speeds.s=new Sample(19,18,100,94);
            for(int i=0;i<100;i++) panel.Render(active.Poll(),active.Running);
            Check(cpu.Text=="%100" && gpu.Text=="%100");
            speeds.s=new Sample(255,17,100,94);
            panel.Render(active.Poll(),active.Running);
            Check(cpu.Text=="—" && gpu.Text=="%100");
            speeds.s=new Sample(18,17,100,94);
            panel.Render(active.Poll(),active.Running);
            Check(cpu.Text=="%100" && active.Running && speeds.resets==0 && speeds.writes==1);
            speeds.s=new Sample(19,18,255,255);
            active.Poll();
            Check(active.Running && speeds.resets==0 && speeds.writes==2);
            speeds.s=new Sample(18,17,100,144);
            Delayed(()=>active.Poll());
            elapsed+=3000;
            Delayed(()=>active.Poll());
            Check(active.Running && speeds.resets==0 && speeds.writes==2);
            speeds.s=new Sample(18,17,100,94);
            active.Poll();
            Check(active.Running && !active.Retrying);
            speeds.s=new Sample(18,17,100,144);
            Delayed(()=>active.Poll());
            elapsed+=5000;
            Throws(()=>active.Poll());
            Check(!active.Running && speeds.resets==1 && speeds.writes==2);
            Console.WriteLine("PASS over-range readings, isolated sensor outlier, recovery and target change");
            Icon(panel.Window);
            panel.Render(new Sample(11,9,255,255),false);
            var root=(FrameworkElement)panel.Window.Content;
            root.Measure(new Size(448,double.PositiveInfinity));
            root.Arrange(new Rect(0,0,448,root.DesiredSize.Height));root.UpdateLayout();
            int h=(int)Math.Ceiling(root.DesiredSize.Height);
            var bmp=new RenderTargetBitmap(448,h,96,96,PixelFormats.Pbgra32);
            var visual=new DrawingVisual();
            using(var dc=visual.RenderOpen()) {
                dc.DrawRectangle(panel.Window.Background,null,new Rect(0,0,448,h));
                dc.DrawRectangle(new VisualBrush(root),null,new Rect(24,21,root.ActualWidth,root.ActualHeight));
            }
            bmp.Render(visual);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
            using(var file=File.Create(@"build\preview.png")) png.Save(file);
            app.Shutdown();
        }
    }
}
