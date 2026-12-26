using System;
using System.Windows;
using System.Windows.Controls;

namespace Pavilion {
    internal sealed partial class Panel {
        readonly GameMode game=new GameMode();
        string[] games;
        CheckBox gaming, login, startFull;
        TextBlock gameStatus, saveResult;
        TextBox names, records;
        Button settingsButton, logsButton;
        bool startRequested, lastPlaying;
        string page="Dashboard";

        void SetupFeatures() {
            gaming=Find<CheckBox>("Gaming");
            login=Find<CheckBox>("Login");
            startFull=Find<CheckBox>("StartFull");
            gameStatus=Find<TextBlock>("GameStatus");
            saveResult=Find<TextBlock>("SaveResult");
            names=Find<TextBox>("GameNames");
            records=Find<TextBox>("Records");
            settingsButton=Find<Button>("SettingsButton");
            logsButton=Find<Button>("LogsButton");
            try {
                games=Options.ParseGames(Options.Get("Games",Options.Defaults));
                gaming.IsChecked=Options.Get("Gaming","1")=="1";
                startRequested=Options.Get("StartFull")=="1";
            } catch(Exception e) {
                games=Options.ParseGames(Options.Defaults);
                Events.Add(e.Message);
            }
            gaming.Click+=delegate {
                try { Options.Save("Gaming",gaming.IsChecked==true?"1":"0"); }
                catch(Exception e) { Events.Add(e.Message); }
                CheckGame();
            };
            settingsButton.Click+=delegate { Navigate(page=="Preferences"?"Dashboard":"Preferences"); };
            logsButton.Click+=delegate { Navigate(page=="History"?"Dashboard":"History"); };
            Find<Button>("Save").Click+=delegate { SaveOptions(); };
            Find<Button>("Copy").Click+=delegate {
                try { Clipboard.SetText(records.Text); Find<Button>("Copy").Content="Kopyalandı"; }
                catch(Exception e) { Events.Add(e.Message); Find<Button>("Copy").Content="Yeniden kopyala"; }
            };
        }

        internal void Navigate(string next) {
            page=next;
            foreach(string name in new[]{"Dashboard","Preferences","History"})
                Find<StackPanel>(name).Visibility=page==name?Visibility.Visible:Visibility.Collapsed;
            settingsButton.Content=page=="Preferences"?"← Fan kontrolü":"Ayarlar";
            logsButton.Content=page=="History"?"← Fan kontrolü":"Hata kayıtları";
            if(page=="History") {
                records.Text=Events.Recent;
                records.ScrollToHome();
                Find<Button>("Copy").Content="Kayıtları kopyala";
            }
            if(page!="Preferences") return;
            names.Text=String.Join(", ",games);
            saveResult.Text="";
            try {
                startFull.IsChecked=Options.Get("StartFull")=="1";
                login.IsChecked=Startup.Configure();
                login.IsEnabled=true;
            } catch(Exception e) {
                login.IsEnabled=false;
                saveResult.Text=e.Message;
                Events.Add("Başlangıç · "+e.Message);
            }
        }

        void SaveOptions() {
            try {
                string[] updated=Options.ParseGames(names.Text);
                if(login.IsEnabled) Startup.Configure(login.IsChecked==true);
                Options.Save("Games",String.Join(", ",updated));
                Options.Save("StartFull",startFull.IsChecked==true?"1":"0");
                games=updated;
                CheckGame();
                Navigate("Dashboard");
                Events.Add("Ayarlar kaydedildi.");
            } catch(Exception e) {
                saveResult.Text=e.Message;
                Events.Add("Ayarlar · "+e.Message);
            }
        }

        void Manual(bool full) {
            if(control==null || !(full?max:monitor).IsEnabled) return;
            game.Manual();
            startRequested=false;
            Change(full);
        }

        void CheckGame() {
            if(paused || exiting) return;
            if(page=="History" && records.Text!=Events.Recent) records.Text=Events.Recent;
            if(control==null || !timer.IsEnabled) {
                gameStatus.Text="Fan bağlantısı bekleniyor";
                return;
            }
            bool enabled=gaming.IsChecked==true;
            bool playing;
            try { playing=enabled && Options.Playing(games); }
            catch(Exception e) { gameStatus.Text="Oyunlar okunamadı"; Events.Add(e.Message); return; }
            if(startRequested && !control.Retrying) {
                startRequested=false;
                if(max.IsEnabled) Change(true);
            }
            if(playing!=lastPlaying) {
                Events.Add(playing?"Oyun algılandı.":"Oyun takibi sona erdi.");
                lastPlaying=playing;
            }
            if(!control.Retrying || !playing) {
                bool? change=game.Transition(playing,control.Running);
                if(change==true && max.IsEnabled) Change(true);
                else if(change==false) Change(false);
                else if(change==true) game.Manual();
            }
            gameStatus.Text=!enabled?"Kapalı":!playing?"Seçili oyunlar bekleniyor":
                game.Owns && control.Running?"Oyun açık · Otomatik tam hız":"Oyun açık · Elle kontrol";
        }
    }
}
