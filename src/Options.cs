using Microsoft.Win32;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Runtime.InteropServices;

namespace Pavilion {
    internal static class Options {
        const string Key=@"HKEY_CURRENT_USER\Software\PavilionFan";
        internal const string Defaults="SquadGame-Win64-Shipping, cs2";
        internal static string Get(string name,string fallback="") {
            return Registry.GetValue(Key,name,fallback) as string ?? fallback;
        }
        internal static void Save(string name,string value) {
            Registry.SetValue(Key,name,value,RegistryValueKind.String);
        }
        internal static string[] ParseGames(string text) {
            var names=text.Split(',').Select(s=>s.Trim()).Where(s=>s.Length>0)
                .Select(s=>s.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?s.Substring(0,s.Length-4):s)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if(names.Length==0 || names.Length>24 || names.Any(s=>s.Length==0 || s.Length>100 ||
                    s.IndexOfAny(Path.GetInvalidFileNameChars())>=0))
                throw new ArgumentException("Virgülle ayrılmış 1–24 oyun dosyası adı gir.");
            return names;
        }
        internal static bool Playing(string[] games) {
            var processes=Process.GetProcesses();
            try {
                foreach(var p in processes) {
                    try {
                        if(games.Contains(p.ProcessName,StringComparer.OrdinalIgnoreCase) &&
                            p.SessionId==Session) return true;
                    } catch(InvalidOperationException) {}
                      catch(System.ComponentModel.Win32Exception) {}
                }
                return false;
            } finally { foreach(var p in processes) p.Dispose(); }
        }
        static readonly int Session=Process.GetCurrentProcess().SessionId;
    }

    internal class GameMode {
        bool active, owns;
        internal bool Owns { get { return owns; } }
        internal void Manual() { owns=false; }
        internal void Reset() { active=false; owns=false; }
        // A manual choice takes priority until all matching games have exited.
        internal bool? Transition(bool playing,bool full) {
            if(active==playing) return null;
            active=playing;
            if(playing) {
                owns=!full;
                if(owns) return true;
            } else {
                bool release=owns && full;
                owns=false;
                if(release) return false;
            }
            return null;
        }
    }

    internal static class Events {
        internal static string Recent {get; private set;}
        static Events() {
            try { Recent=Options.Get("Events"); } catch { Recent=""; }
        }
        internal static void Add(string message) {
            string line=DateTime.Now.ToString("dd.MM HH:mm:ss")+"  "+message.Replace('\n',' ').Replace('\r',' ');
            Recent=String.Join(Environment.NewLine,(line+"\n"+Recent).Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Take(120));
            try { Options.Save("Events",Recent); } catch { /* Keep in memory if storage is unavailable. */ }
        }
    }

    internal static class Startup {
        const string Name="Pavilion Fan";
        static readonly string PathName=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Name,"PavilionFan.exe");
        internal static bool Configure(bool? enabled=null) {
            dynamic scheduler=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
            scheduler.Connect();
            dynamic root=scheduler.GetFolder(@"\");
            dynamic task=null;
            try { task=root.GetTask(Name); }
            catch(Exception e) {
                if(e.HResult!=unchecked((int)0x80070002)) throw;
            }
            if(task!=null) {
                dynamic actions=task.Definition.Actions;
                if(actions.Count!=1 || actions[1].Type!=0 ||
                   !String.Equals(((string)actions[1].Path).Trim('"'),PathName,StringComparison.OrdinalIgnoreCase) ||
                   !String.IsNullOrWhiteSpace((string)actions[1].Arguments))
                    throw new InvalidOperationException("Aynı isimde farklı bir görev var.");
                if(enabled.HasValue) task.Enabled=enabled.Value;
                return task.Enabled;
            }
            if(enabled!=true) return false;
            if(!File.Exists(PathName)) throw new IOException("Önce Pavilion Fan’ı Program Files klasörüne kur.");
            dynamic definition=scheduler.NewTask(0);
            string user=WindowsIdentity.GetCurrent().Name;
            definition.Principal.UserId=user;
            definition.Principal.LogonType=3;
            definition.Principal.RunLevel=1;
            definition.Settings.DisallowStartIfOnBatteries=false;
            definition.Settings.StopIfGoingOnBatteries=false;
            definition.Settings.ExecutionTimeLimit="PT0S";
            definition.Settings.MultipleInstances=2;
            dynamic trigger=definition.Triggers.Create(9);
            trigger.UserId=user;
            dynamic launch=definition.Actions.Create(0);
            launch.Path=PathName;
            launch.WorkingDirectory=Path.GetDirectoryName(PathName);
            return root.RegisterTaskDefinition(Name,definition,2,user,null,3).Enabled;
        }
    }
}
