using System;
using System.IO;
using System.Security;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace QuickDict {
    partial class App {
        ToastNotification updateToast;
        bool updateFallback;
        void ViewUpdate() {
            Dispatcher.BeginInvoke(new Action(delegate {
                if(Dispatcher.HasShutdownStarted) return;
                OpenSettings();
                settings.ShowUpdates();
            }));
        }
        // A portable desktop app has no packaged logo. Use the same icon as the
        // tray, converted to PNG at a stable per-user path for Notification Center.
        internal static string ToastIcon(string folder) {
            Directory.CreateDirectory(folder);
            string path=Path.Combine(folder,"QuickDict-toast.png");
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(UI.Logo));
            using(var file=File.Create(path))encoder.Save(file);
            return Path.GetFullPath(path);
        }
        internal static XmlDocument ToastContent(string message,string icon) {
            var xml=new XmlDocument();
            string image=icon==null?"":"<image placement=\"appLogoOverride\" src=\""+
                SecurityElement.Escape(new Uri(icon).AbsoluteUri)+"\"/>";
            xml.LoadXml("<toast><visual><binding template=\"ToastGeneric\">"+image+"<text>QuickDict</text><text>"+
                SecurityElement.Escape(message)+"</text></binding></visual></toast>");
            return xml;
        }
        void NotifyUpdate(string message) {
            NotifyDesktop(message,true);
        }
        void NotifyDesktop(string message,bool update) {
            try {
                const string id="QuickDict.Desktop";
                string icon=null;
                try{icon=ToastIcon(RecentWords.Folder);}
                catch(IOException){}
                catch(UnauthorizedAccessException){}
                using(var key=Registry.CurrentUser.CreateSubKey(@"Software\Classes\AppUserModelId\"+id)){
                    key.SetValue("DisplayName","QuickDict");
                    if(icon!=null){key.SetValue("IconUri",icon);key.SetValue("IconBackgroundColor","0");}
                }
                var toast=new ToastNotification(ToastContent(message,icon)){Tag=update?"update":"shortcut"};
                if(update){
                    updateToast=toast;
                    updateToast.Activated+=(sender,args)=>ViewUpdate();
                }
                ToastNotificationManager.CreateToastNotifier(id).Show(toast);
            } catch(Exception) {
                updateFallback=update;
                tray.ShowBalloonTip(update?6000:2500,"QuickDict",message,
                    update?System.Windows.Forms.ToolTipIcon.Info:System.Windows.Forms.ToolTipIcon.Warning);
            }
        }
    }
}
