using System;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Collections.Generic;

namespace Pavilion {
    internal sealed class Control {
        readonly IFans fans;
        readonly Func<long> now;
        readonly Action<string> log;
        readonly Queue<long> restores=new Queue<long>();
        const int RetryWindow=5000, RestoreSpacing=2500;
        long firstDelay, nextRestore;
        bool confirmed;
        internal bool Retrying { get; private set; }
        internal bool NeedsReset { get; private set; }
        internal bool Running { get; private set; }
        internal Control(IFans fans, Func<long> milliseconds=null, Action<string> logger=null) {
            this.fans=fans;
            var clock=Stopwatch.StartNew();
            now=milliseconds ?? (()=>clock.ElapsedMilliseconds);
            log=logger ?? delegate {};
        }
        internal Sample Observe() { return fans.Read(); }
        internal Sample Start() {
            if(NeedsReset) throw new InvalidOperationException();
            var before=Observe();
            if(before.Cpu==255 || before.Gpu==255)
                throw new IOException("Fan sensörü yanıt vermedi. Tam hız uygulanmadı.");
            if(before.CpuTarget!=255 || before.GpuTarget!=255)
                throw new IOException("Fan ayarı BIOS denetimiyle eşleşmiyor. Tam hız uygulanmadı.");
            NeedsReset=true;
            confirmed=false;
            nextRestore=0;
            restores.Clear();
            try { fans.Max(); } catch { Release(); throw; }
            Running=true;
            return Poll();
        }
        static bool IsMax(Sample s) {
            return s.CpuTarget==100 && s.GpuTarget==94;
        }
        static bool KnownTargets(Sample s) {
            return (s.CpuTarget==100 || s.CpuTarget==255) &&
                   (s.GpuTarget==94 || s.GpuTarget==255);
        }
        bool CanRestore(Sample previous,Sample current) {
            if(!confirmed || now()<nextRestore || !KnownTargets(current)) return false;
            if(previous.CpuTarget!=current.CpuTarget || previous.GpuTarget!=current.GpuTarget) return false;
            if(current.Cpu==255 || current.Gpu==255) return false;
            // Bound repeated overrides if firmware keeps taking control.
            while(restores.Count>0 && now()-restores.Peek()>=30000) restores.Dequeue();
            return restores.Count<3;
        }
        Sample ReadTargets() {
            Sample sample=Observe();
            if(!Running) return sample;
            if(!IsMax(sample)) {
                if(!Retrying) log("Hedef değişti · "+sample);
                Thread.Sleep(70);
                var previous=Observe();
                if(IsMax(previous)) sample=previous;
                else {
                    Thread.Sleep(70);
                    sample=Observe();
                    if(!IsMax(sample) && CanRestore(previous,sample)) {
                        restores.Enqueue(now());
                        nextRestore=now()+RestoreSpacing;
                        log("Tam hız yeniden isteniyor · "+sample);
                        try { fans.Max(); }
                        catch(TimeoutException e) { throw new IOException("Tam hız komutu tamamlanamadı.",e); }
                        Thread.Sleep(50);
                        sample=Observe();
                        log("Komut sonrası · "+sample);
                    }
                }
            }
            if(!IsMax(sample)) {
                string message="Tam hız doğrulanamadı · "+sample;
                if(!confirmed) throw new IOException(message);
                throw new TimeoutException(message);
            }
            confirmed=true;
            return sample;
        }
        internal Sample Poll() {
            if(NeedsReset && !Running) return Release();
            try {
                Sample s=ReadTargets();
                if(Retrying) log("Okuma düzeldi · "+s);
                Retrying=false;
                return s;
            } catch(TimeoutException e) {
                if(!Retrying) {
                    firstDelay=now();
                    Retrying=true;
                    log("Yeniden deneniyor · "+e.Message);
                }
                if(now()-firstDelay<RetryWindow) throw;
                Retrying=false;
                if(NeedsReset) Release();
                throw new IOException("5 saniyelik doğrulama süresi doldu. "+e.Message,e);
            } catch {
                Retrying=false;
                if(NeedsReset) Release();
                throw;
            }
        }
        internal Sample Recover() {
            var s=Observe();
            if(!IsMax(s)) throw new IOException("Tam hız ayarı değişti. Fanlara komut gönderilmedi.");
            NeedsReset=true;
            return Release();
        }
        internal Sample Release() {
            Retrying=false;
            Running=false;
            if(!NeedsReset) return Observe();
            for(int i=0;i<3;i++) {
                try {
                    fans.Auto();
                    Thread.Sleep(40);
                    Sample s=fans.Read();
                    if(s.CpuTarget==255 && s.GpuTarget==255) {
                        NeedsReset=false;
                        log("BIOS kontrolü doğrulandı · "+s);
                        return s;
                    }
                    log("BIOS dönüşü bekleniyor · "+s);
                } catch(Exception e) { log("BIOS dönüş hatası · "+e.Message); }
                Thread.Sleep(100);
            }
            throw new IOException("BIOS’a dönüş doğrulanamadı. Salt okunur seçeneğini tekrar dene veya bilgisayarı yeniden başlat.");
        }
    }
}
