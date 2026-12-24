using System;
using System.IO;
using System.Diagnostics;
class CloseOld {
    static int Main(){
        foreach(var p in Process.GetProcessesByName("PavilionFan")){
            if(!String.Equals(p.MainModule.FileName,Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,@"..\PavilionFan.exe")),StringComparison.OrdinalIgnoreCase)) return 2;
            if(!p.CloseMainWindow() || !p.WaitForExit(8000)) return 3;
        }
        return 0;
    }
}
