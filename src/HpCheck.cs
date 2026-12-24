using System;
using System.IO;
using System.Management;
using System.Text;
using Microsoft.Win32;
public static class HpCheck {
  public static void Main() {
    if ((string)Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\BIOS","BaseBoardProduct","") != "88DF") return;
    var log=new StringBuilder();
    try {
      using(var query=new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM hpqBIntM"))
      using(var list=query.Get())
      foreach(ManagementObject device in list) {
        log.AppendLine("HP interface: "+device["Active"]);
        foreach(int op in new int[] { 0x10,0x26,0x2D,0x23 }) {
          try {
            string method = op==0x2D ? "hpqBIOSInt128":"hpqBIOSInt4";
            using(var input=new ManagementClass(@"root\wmi:hpqBDataIn").CreateInstance())
            using(var args=device.GetMethodParameters(method)){
              input["Sign"]=new byte[]{83,69,67,85};
              input["Command"]=(uint)0x20008;
              input["CommandType"]=(uint)op;
              input["Size"]=4u;
              input["hpqBData"]=new byte[]{(byte)(op==0x23?1:0),0,0,0};
              args["InData"]=input;
              using(var result=device.InvokeMethod(method,args,null))
              using(var output=(ManagementBaseObject)result["OutData"]){
                byte[] data=(byte[])output["Data"];
                log.AppendLine(op.ToString("X")+" result="+output["rwReturnCode"]+" "+(data==null?"empty":BitConverter.ToString(data,0,Math.Min(4,data.Length))));
              }
            }
          } catch(Exception e) {log.AppendLine(e.Message);}
        }
        break;
      }
    }catch(Exception e){log.AppendLine(e.Message);}
    using(var stream=new FileStream(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"HP-read.txt"),FileMode.CreateNew,FileAccess.Write))
    using(var file=new StreamWriter(stream))file.WriteLine(log);
  }
}
