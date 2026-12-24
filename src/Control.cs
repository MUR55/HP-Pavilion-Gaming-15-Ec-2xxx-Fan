using System;
using System.IO;
using System.Threading;
using System.Diagnostics;

namespace Pavilion {
    // Reads are side-effect free in monitor mode. Never restore unless this process
    // attempted an override: even an initial failed write could affect one fan.
    internal sealed class Control {
        readonly IFans fans;
        readonly Func<long> now;
        long firstDelay;
        long nextRestore;
        bool confirmed;
        internal bool Retrying { get; private set; }
        internal bool NeedsReset { get; private set; }
        internal bool Running { get; private set; }
        internal Control(IFans fans, Func<long> milliseconds=null) {
            this.fans=fans;
            var clock=Stopwatch.StartNew();
            now=milliseconds ?? (()=>clock.ElapsedMilliseconds);
        }
        internal Sample Observe() {
            // The profile scales the tachometers for display. Only the separate
            // target registers establish whether the override is still active.
            return fans.Read();
        }
        internal Sample Start() {
            if(NeedsReset) throw new InvalidOperationException();
            var before=Observe();
            if(before.Cpu==255 || before.Gpu==255)
                throw new IOException("Fan sensörü yanıt vermedi. Tam hız uygulanmadı.");
            if(before.CpuTarget!=255 || before.GpuTarget!=255)
                throw new IOException("Mevcut fan ayarı BIOS denetimiyle eşleşmiyor. Tam hız uygulanmadı.");
            NeedsReset=true;
            confirmed=false;
            nextRestore=0;
            // A failed write might leave just one fan overridden. Never retry it blindly.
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
        Sample ReadTargets() {
            Sample sample=Observe();
            if(!Running) return sample;
            // EC reads can overlap a firmware update. Confirm a change before acting.
            for(int i=0;i<2 && !IsMax(sample);i++) {
                Thread.Sleep(70);
                var previous=sample;
                sample=Observe();
                if(i==1 && !IsMax(sample) && confirmed && now()>=nextRestore &&
                   KnownTargets(previous) && KnownTargets(sample) &&
                   previous.CpuTarget==sample.CpuTarget && previous.GpuTarget==sample.GpuTarget &&
                   sample.Cpu!=255 && sample.Gpu!=255) {
                    nextRestore=now()+10000;
                    try { fans.Max(); }
                    catch(TimeoutException e) { throw new IOException("Tam hız komutu tamamlanamadı.",e); }
                    Thread.Sleep(50);
                    sample=Observe();
                }
            }
            if(!IsMax(sample)) {
                string message=String.Format("Tam hız doğrulanamadı (CPU {0}, GPU {1}).",sample.CpuTarget,sample.GpuTarget);
                if(!confirmed) throw new IOException(message);
                throw new TimeoutException(message);
            }
            confirmed=true;
            return sample;
        }
        internal Sample Poll() {
            if(NeedsReset && !Running) return Release();
            try {
                Sample s;
                try { s=ReadTargets(); }
                catch(TimeoutException e) {
                    if(!Retrying) { firstDelay=now(); Retrying=true; }
                    if(now()-firstDelay < 5000) throw;
                    Retrying=false;
                    throw new IOException(Running
                        ? e.Message+" 5 saniye boyunca doğrulanamadı. Kontrol BIOS’a döndü."
                        : "Fan yanıtı 5 saniye boyunca alınamadı. Yeniden dene.",e);
                }
                Retrying=false;
                return s;
            } catch(TimeoutException) {
                // No writes during the grace period. The UI schedules the next read.
                throw;
            } catch { Retrying=false; if(NeedsReset) Release(); throw; }
        }
        // Explicit user action only. A forced process exit can leave max set.
        internal Sample Recover() {
            var s=Observe();
            if(s.CpuTarget!=100 || s.GpuTarget!=94)
                throw new IOException("Tam hız ayarı değişti. Fanlara komut gönderilmedi.");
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
                        return s;
                    }
                } catch (Exception) { }
                Thread.Sleep(100);
            }
            throw new IOException("BIOS’a dönüş doğrulanamadı. Salt okunur seçeneğini tekrar dene veya bilgisayarı yeniden başlat.");
        }
    }
}
