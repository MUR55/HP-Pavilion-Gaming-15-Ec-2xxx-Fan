using System;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using Microsoft.Win32;

namespace Pavilion {
    internal static class Machine {
        static string Bios(string field) {
            return Convert.ToString(Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\BIOS", field, ""));
        }
        internal static void Check() {
            if (Bios("SystemManufacturer") != "HP" || Bios("BaseBoardProduct") != "88DF" ||
                Bios("SystemProductName") != "HP Pavilion Gaming Laptop 15-ec2xxx" || Bios("SystemSKU") != "434L1EA#AB8")
                throw new InvalidOperationException("Bu sürüm yalnızca HP Pavilion Gaming 434L1EA (88DF) için hazırlandı.");
            if (Bios("BIOSVersion") != "F.31")
                throw new InvalidOperationException("BIOS sürümü değişti. Fan adreslerinin yeniden doğrulanması gerekiyor.");
        }
        internal static bool Conflict() {
            using (var svc = new ServiceController("NbfcService")) {
                try { return svc.Status != ServiceControllerStatus.Stopped; }
                catch (InvalidOperationException ex) {
                    var win = ex.InnerException as System.ComponentModel.Win32Exception;
                    if (win != null && win.NativeErrorCode == 1060) return false;
                    throw;
                }
            }
        }
        internal static void EnsureExclusive() {
            if (Conflict()) throw new InvalidOperationException("NBFC hizmeti çalışıyor. İki uygulamanın aynı anda fanlara erişmesi engellendi.");
        }
    }

    internal interface IFans : IDisposable {
        Sample Read();
        void Max();
        void Auto();
    }

    internal struct Sample {
        internal readonly int Cpu, Gpu, CpuTarget, GpuTarget;
        internal Sample(int cpu, int gpu, int cpuTarget, int gpuTarget) {
            Cpu=cpu; Gpu=gpu; CpuTarget=cpuTarget; GpuTarget=gpuTarget;
        }
        public override string ToString() {
            return String.Format("CPU={0} GPU={1} target={2}/{3}", Cpu, Gpu, CpuTarget, GpuTarget);
        }
    }

    // x64 PawnIOLib ABI. Load only the installed library in Program Files.
    internal sealed class Port : IDisposable {
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
        static extern IntPtr LoadLibraryEx(string path, IntPtr file, uint flags);
        [DllImport("kernel32.dll", CharSet=CharSet.Ansi, ExactSpelling=true)]
        static extern IntPtr GetProcAddress(IntPtr library, string proc);
        [DllImport("kernel32.dll")] static extern bool FreeLibrary(IntPtr library);
        delegate int Open(out IntPtr h);
        delegate int Load(IntPtr h, byte[] code, ulong count);
        delegate int Execute(IntPtr h, [MarshalAs(UnmanagedType.LPStr)]string name,
            [In] long[] ins, ulong n, [Out] long[] outs, ulong m, out ulong actual);
        delegate int Close(IntPtr h);
        IntPtr library, handle;
        readonly Execute execute;
        readonly Close close;
        readonly long[] input = new long[2], result = new long[1];
        T Bind<T>(string name) where T : class {
            var p = GetProcAddress(library, name);
            if(p == IntPtr.Zero) throw new InvalidOperationException("PawnIO sürümü uyumsuz.");
            return (T)(object)Marshal.GetDelegateForFunctionPointer(p,typeof(T));
        }
        static void Check(int hr) {
            if(hr < 0) throw new IOException("PawnIO erişim hatası (0x"+hr.ToString("X8")+"). Sürücü ve yönetici iznini kontrol et.");
        }
        internal Port(string module="LpcACPIEC.bin") {
            var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "PawnIO", "PawnIOLib.dll");
            library = LoadLibraryEx(path, IntPtr.Zero, 0x900);
            if(library==IntPtr.Zero) throw new IOException("PawnIO bulunamadı. Resmî sürücüyü kurup yeniden dene.");
            try {
                close=Bind<Close>("pawnio_close");
                execute=Bind<Execute>("pawnio_execute");
                Check(Bind<Open>("pawnio_open")(out handle));
                using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(module))
                using(var reader=new BinaryReader(stream)) {
                    var code=reader.ReadBytes(checked((int)stream.Length));
                    Check(Bind<Load>("pawnio_load")(handle,code,(ulong)code.Length));
                }
            } catch { Dispose(); throw; }
        }
        internal byte Input(byte port) {
            input[0]=port;
            ulong size;
            Check(execute(handle,"ioctl_pio_read",input,1,result,1,out size));
            if(size!=1) throw new IOException("Fan denetleyicisi yanıt vermedi.");
            return checked((byte)result[0]);
        }
        internal uint ReadCpuTemperatureRegister() {
            input[0]=0x59800;
            ulong size;
            Check(execute(handle,"ioctl_read_smn",input,1,result,1,out size));
            if(size!=1) throw new IOException("CPU sıcaklığı okunamadı.");
            return unchecked((uint)result[0]);
        }
        internal void Output(byte port,byte value) {
            input[0]=port; input[1]=value;
            ulong size;
            Check(execute(handle,"ioctl_pio_write",input,2,null,0,out size));
        }
        public void Dispose() {
            if(handle!=IntPtr.Zero && handle!=new IntPtr(-1)) close(handle);
            handle=IntPtr.Zero;
            if(library!=IntPtr.Zero) FreeLibrary(library);
            library=IntPtr.Zero;
        }
    }

    internal sealed class Fans : IFans {
        const byte Data=0x62, Status=0x66, CpuSense=177, GpuSense=179, CpuSet=44, GpuSet=45;
        readonly Mutex access;
        readonly Port port;
        internal Fans() {
            Machine.Check();
            Machine.EnsureExclusive();
            access=new Mutex(false,@"Global\Access_EC");
            try { port=new Port(); } catch { access.Dispose(); throw; }
        }
        void Locked(Action work) {
            bool held=false;
            try {
                try { held=access.WaitOne(200); } catch(AbandonedMutexException) { held=true; }
                if(!held) throw new System.TimeoutException("Fan denetleyicisi meşgul.");
                work();
            } finally { if(held) access.ReleaseMutex(); }
        }
        void Wait(byte mask,byte bits) {
            long end=Stopwatch.GetTimestamp()+Stopwatch.Frequency/40;
            byte last;
            do {
                last=port.Input(Status);
                if((last&mask)==bits) return;
                Thread.SpinWait(24);
            } while(Stopwatch.GetTimestamp()<end);
            throw new System.TimeoutException(String.Format("Fan yanıtı gecikti ({0:X2}/{1}/{2}).",last,mask,bits));
        }
        byte ReadByte(byte address) {
            Wait(3,0);
            port.Output(Status,0x80);
            Wait(3,0);
            port.Output(Data,address);
            Wait(3,1);
            return port.Input(Data);
        }
        void WriteFan(byte address,byte value) {
            if(!((address==CpuSet && (value==100 || value==255)) ||
                 (address==GpuSet && (value==94 || value==255)))) throw new ArgumentOutOfRangeException();
            Wait(3,0);
            port.Output(Status,0x81);
            Wait(3,0);
            port.Output(Data,address);
            Wait(3,0);
            port.Output(Data,value);
            Wait(2,0);
        }
        public Sample Read() {
            Machine.EnsureExclusive();
            for(int attempt=0;;attempt++) {
                try {
                    Sample s=new Sample();
                    Locked(delegate { s=new Sample(ReadByte(CpuSense),ReadByte(GpuSense),ReadByte(CpuSet),ReadByte(GpuSet)); });
                    return s;
                } catch(System.TimeoutException) {
                    if(attempt>=2) throw;
                    // Spread retries across different portions of the EC polling cycle.
                    Thread.Sleep(attempt==0 ? 37 : 113);
                }
            }
        }
        public void Max() {
            Machine.EnsureExclusive();
            Locked(delegate { WriteFan(CpuSet,100); WriteFan(GpuSet,94); });
        }
        public void Auto() {
            Machine.EnsureExclusive();
            Locked(delegate { try { WriteFan(CpuSet,255); } finally { WriteFan(GpuSet,255); } });
        }
        public void Dispose() { port.Dispose(); access.Dispose(); }
    }
}

