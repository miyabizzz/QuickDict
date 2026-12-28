using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace QuickDict {
    sealed partial class Floating {
        internal bool UpdateIdle {get{return !capturing && !parked && !expanded && !moving && !pointerDown && !docking &&
            (fixedBar==null || fixedBar.UpdateIdle);}}
    }
    sealed partial class Settings {
        Grid updatePage;
        SettingsScroll updateBody;
        internal UpdateService Updates;
        Action refreshUpdate;
        internal void ShowUpdates() {
            EndRecording();
            if(Updates==null) Updates=new UpdateService(prefs);
            if(updatePage==null) BuildUpdatePage();
            if(scroll.Content!=updatePage)updateBody.ScrollToTop();
            SwitchPage(updatePage);
            refreshUpdate();
            // The import action must remain available on an offline machine.
        }
        static TextBlock Center(string value,double size,Brush color,bool strong=false) {
            var label=UI.Text(value,size,color,strong);
            label.TextAlignment=TextAlignment.Center;label.TextWrapping=TextWrapping.Wrap;
            label.TextTrimming=TextTrimming.None;
            return label;
        }
        void BuildUpdatePage() {
            var service=Updates;
            updatePage=new Grid{Margin=new Thickness(24,16,24,8)};
            updatePage.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            updatePage.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
            updatePage.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            updatePage.Children.Add(PageHeader("软件更新",ShowStartup));
            var page=new StackPanel{Margin=new Thickness(0,0,0,6)};
            updateBody=new SettingsScroll{Content=page,Focusable=false,FocusVisualStyle=null,
                VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
                PanningMode=PanningMode.VerticalOnly};
            Grid.SetRow(updateBody,1);updatePage.Children.Add(updateBody);
            var footer=new StackPanel{Margin=new Thickness(0,8,0,0)};
            Grid.SetRow(footer,2);updatePage.Children.Add(footer);
            var auto=LookupOption("自动更新",()=>prefs.AutoUpdate,delegate {
                prefs.AutoUpdate=!prefs.AutoUpdate;
                service.Toggle();
            },"开启后在空闲时自动安装并重启，关闭后仅提醒新版本。");
            var card=Card(auto);card.Margin=new Thickness(0,10,0,0);page.Children.Add(card);
            var version=Center("QuickDict "+Release.Version,19,UI.Ink,true);
            version.Margin=new Thickness(0,22,0,0);
            page.Children.Add(version);
            var status=Center("",15,UI.Muted);status.Margin=new Thickness(6,7,6,12);
            page.Children.Add(status);
            var notes=UI.Text("",14);notes.TextWrapping=TextWrapping.Wrap;notes.TextTrimming=TextTrimming.None;
            notes.LineHeight=23;
            var release=new StackPanel();
            var caption=UI.Text("更新内容",15,UI.Ink,true);caption.Margin=new Thickness(0,0,0,7);
            release.Children.Add(caption);release.Children.Add(notes);
            var log=Card(release);page.Children.Add(log);
            var progress=new ProgressBar {Height=5,Margin=new Thickness(16,2,16,8),Foreground=UI.Ink,
                Background=UI.Line,BorderThickness=new Thickness(0),Maximum=100};
            footer.Children.Add(progress);
            var info=Center("",13,UI.Muted);info.Margin=new Thickness(0,0,0,12);footer.Children.Add(info);
            var label=Center("",15,UI.Paper,true);label.HorizontalAlignment=HorizontalAlignment.Center;
            var button=UI.Button(label,()=>{
                if(service.Downloading)CancelUpdate();
                else if(service.Ready)RequestInstall();
                else service.Check(service.Next!="");
            },"检查更新",46,UI.Ink,14,false,true);
            button.Width=202;footer.Children.Add(button);
            var import=UI.Button(Center("导入更新包",14,UI.Ink),delegate{
                var picker=new Microsoft.Win32.OpenFileDialog {Filter="QuickDict 便携包|*.zip"};
                if(picker.ShowDialog(this)==true)service.Import(picker.FileName);
            },"导入更新包",42);
            import.Width=182;import.Margin=new Thickness(0,2,0,0);
            footer.Children.Add(import);
            refreshUpdate=delegate {
                bool loading=service.Busy && !service.Downloading;
                status.Text=service.Status;
                var active=service.Next!="";
                // Preserve the reader's position while a download rechecks the release.
                if(!loading && notes.Text!=service.Notes){
                    notes.Text=service.Notes;
                    updateBody.ScrollToTop();
                }
                log.Visibility=notes.Text.Length>0?Visibility.Visible:Visibility.Collapsed;
                progress.Visibility=service.Downloading?Visibility.Visible:Visibility.Collapsed;
                progress.Value=service.Percent;
                info.Text=service.Downloading?service.ProgressText:service.Ready?
                    (service.InstallBlocked()?"组件任务完成前不会重启安装":service.WillInstall?"关闭设置并收起查词窗口后自动安装":"准备就绪，重启 QuickDict 完成安装"):
                    active?"下载大小约 "+UpdateService.Size(service.Bytes):"";
                info.Visibility=info.Text==""?Visibility.Collapsed:Visibility.Visible;
                button.IsEnabled=!loading && !service.Cancelling && !(service.Ready && service.InstallBlocked());
                button.Opacity=button.IsEnabled?1:.5;
                import.IsEnabled=service.CanImport;import.Opacity=import.IsEnabled?1:.4;
                label.Text=loading?service.Status:service.Downloading?"取消下载":service.Ready?"立即重启":active?"下载更新":"检查更新";
                System.Windows.Automation.AutomationProperties.SetName(button,label.Text);
            };
            service.Changed+=refreshUpdate;
            Closed+=delegate {service.Changed-=refreshUpdate;};
        }
    }
}
