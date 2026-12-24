using System;
using System.IO;
using System.Threading;
namespace Pavilion {
    static class CheckFans {
        public static int Main() {
            using(var log=new StreamWriter(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"restore-test.txt"))) {
                log.AutoFlush=true;
                try {
                    using(var fans=new Fans()){
                        var c=new Control(fans);
                        log.WriteLine("Before "+c.Poll());
                        try {
                            log.WriteLine("Start "+c.Start());
                            for(int i=1;i<=36;i++){
                                Thread.Sleep(1000);
                                if(i==12 || i==26) {
                                    fans.Auto();
                                    Thread.Sleep(150);
                                    log.WriteLine("Simulated BIOS return "+fans.Read());
                                }
                                try { log.WriteLine(i+" "+c.Poll()); }
                                catch(TimeoutException){log.WriteLine("Retry");}
                            }
                        } finally {log.WriteLine("Reset "+c.Release());}
                    }
                    return 0;
                }catch(Exception e){log.WriteLine(e);return 1;}
            }
        }
    }
}

