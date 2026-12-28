using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace QuickDict {
    sealed partial class Floating {
        void CheckToolbar(bool speak,bool copy,bool waiting) {
            var row=output.Tools??(Grid)output.Content;
            var action=Tests.FindButton(row,waiting?"取消翻译":"重试");
            var voice=Tests.FindButton(row,"朗读译文");
            var duplicate=Tests.FindButton(row,"复制译文");
            Tests.Check(voice.IsEnabled==speak && duplicate.IsEnabled==copy &&
                voice.Visibility==Visibility.Visible && duplicate.Visibility==Visibility.Visible &&
                (voice.Opacity<.5)==!speak && (duplicate.Opacity<.5)==!copy,"inactive icons stay visible but dimmed");
            var end=action.TranslatePoint(new Point(action.ActualWidth,0),row);
            var center=action.TranslatePoint(new Point(action.ActualWidth/2,0),controls);
            var close=closeEditor.TranslatePoint(new Point(closeEditor.ActualWidth/2,0),controls);
            Tests.Check(Math.Abs(center.X-close.X)<1 && Math.Abs(row.TranslatePoint(new Point(),output).Y)<1,
                "right edge aligns with close and remains under divider");
            Tests.Check(Math.Abs(end.X-row.ActualWidth)<.5 && action.ActualWidth==44 &&
                Math.Abs(voice.TranslatePoint(new Point(),row).X+132-end.X)<.5 &&
                Math.Abs(duplicate.TranslatePoint(new Point(),row).X+88-end.X)<.5,"fixed right-aligned actions");
        }
        public void CheckOfflineWait() {
            try {
                PrepareOrb();OpenBar();Tests.Pump(450);
                input.Text="thebhvuyv";TestKey(System.Windows.Input.Key.Enter);
                Tests.Pump(420);DemoPreview("offline-wait");CheckToolbar(false,false,true);
                Tests.Check(translating!=null && HasAction(output.Tools,"取消翻译") &&
                    !HasAction(output.Content,"取消"),"offline stop stays in toolbar");
                WaitForText(input.Text);Tests.Pump(200);DemoPreview("offline-miss");CheckToolbar(false,false,false);
                var page=(TranslationPage)output.Content;
                Tests.Check(page.Translation=="" && ((TextBlock)page.Children[0]).Text.Contains("检查拼写") &&
                    translating==null && HasAction(output.Tools,"重试"),"word loop is a miss");
                input.Text="Where is the library?";TestKey(System.Windows.Input.Key.Enter);
                WaitForText(input.Text);Tests.Pump(180);DemoPreview("offline-normal");CheckToolbar(false,true,false);
                page=(TranslationPage)output.Content;
                Tests.Check(page.Translation.Contains("图书馆"),"normal sentence after miss");
                Click(page.Retry);
                Click(Tests.FindButton(output.Tools,"取消翻译"));
                Tests.Check(output.Content==page && HasAction(output.Tools,"重试") && translating==null,"offline retry cancel");
                input.Text="thebhvuyv.\nI like apples.";TestKey(System.Windows.Input.Key.Enter);
                Tests.Pump(150);
                Tests.Check(HasAction(output.Tools,"取消翻译") && !HasAction(output.Content,"取消"),"offline segments");
                Click(Tests.FindButton(output.Tools,"取消翻译"));
                Tests.Check(translating==null && output.Tools==null && armedText==null,"offline stop");
                input.Text="I like apples.";TestKey(System.Windows.Input.Key.Enter);
                WaitForText(input.Text);
                Tests.Check(((TranslationPage)output.Content).Translation.Contains("苹果"),"new query after cancel");
                prefs.Ai.Index=AiOptions.Custom;
                prefs.Ai.CustomUrl="http://127.0.0.1:1234/v1";
                prefs.Ai.Models[prefs.Ai.Index]="demo";
                prefs.AiTranslation=true;
                var mock=new MockAi {Delay=250};
                aiClient=new AiClient(mock);
                input.Text="How are you today?";TestKey(System.Windows.Input.Key.Enter);
                Click(Tests.FindButton(output.Tools,"在线"));
                Tests.Check(translating==null && aiJob!=null && HasAction(output.Tools,"取消翻译"),"direct switch online");
                Tests.Pump(610);
                Tests.Check(mock.Calls==1 && showingAi && aiJob==null && HasAction(output.Tools,"重试"),"switch succeeded");
            } finally {Cleanup();Close();}
        }
        public void CheckPending(int theme) {
            try {
                PrepareOrb();OpenBar();Tests.Pump(450);
                var mock=new MockAi {Delay=2000};
                aiClient=new AiClient(mock);
                prefs.Ai.Index=AiOptions.Custom;
                prefs.Ai.CustomUrl="http://127.0.0.1:1234/v1";
                prefs.Ai.Models[prefs.Ai.Index]="demo";
                prefs.AiTranslation=true;
                input.Text="田中先生的会员制餐厅。";
                Morph(true);
                armedText=offlineText=input.Text;
                ShowTranslation(Translated("Mr. Tanaka’s members-only restaurant.",false));
                Tests.Pump(450);DemoPreview("wait-before-"+theme);CheckToolbar(true,true,false);
                Tests.Check(!readInput.IsEnabled && readInput.Opacity<.5,"Chinese source speech dimmed");
                var page=(TranslationPage)output.Content;
                var body=page.Children[0];
                double top=body.TranslatePoint(new Point(),controls).Y;
                var retry=page.Retry.TranslatePoint(new Point(),controls);
                SelectTranslation(true,false);Tests.Pump(240);DemoPreview("wait-"+theme);CheckToolbar(true,true,true);
                var stop=Tests.FindButton(output.Tools,"取消翻译");
                Tests.Check(stop!=null && aiJob!=null && page.Children.Count==1 && page==output.Content &&
                    !HasAction(page,"取消") && !HasAction(output.Tools,"重试") && toast.Visibility!=Visibility.Visible,"only a toolbar stop");
                var pos=stop.TranslatePoint(new Point(),controls);
                Tests.Check((pos-retry).Length<.5 && Math.Abs(body.TranslatePoint(new Point(),controls).Y-top)<.5 &&
                    pos.Y+stop.ActualHeight<=top+.5 && stop.ActualWidth==44,"stop occupies retry slot above text");
                Click(stop);
                Tests.Check(aiJob==null && page==output.Content && HasAction(output.Tools,"重试"),"cancel restores retry");
                mock.Code=System.Net.HttpStatusCode.Unauthorized;
                mock.Delay=100;
                SelectTranslation(true,false);Tests.Pump(380);
                Tests.Check(aiJob==null && page==output.Content && HasAction(output.Tools,"重试") &&
                    !HasAction(output.Tools,"取消翻译"),"failure restores retry without replacing the document");
                mock.Code=System.Net.HttpStatusCode.OK;mock.Delay=2000;
                input.Text=String.Join("\n",Enumerable.Repeat("The sky is blue.",38));
                armedText=offlineText=input.Text;
                ShowTranslation(Translated(String.Join("\n",Enumerable.Repeat("天空是蓝色的，很适合散步。",38)),true));
                Tests.Pump(410);DemoPreview("wait-full-"+theme);
                output.ScrollToVerticalOffset(112);Tests.Pump(410);DemoPreview("wait-scrolled-"+theme);
                page=(TranslationPage)output.Content;
                double offset=output.VerticalOffset;
                SelectTranslation(true,false);Tests.Pump(180);DemoPreview("wait-parts-"+theme);
                Tests.Check(offset>0 && offset==output.VerticalOffset && output.Content==page && page.OnlineLabel.Text=="1/38" &&
                    HasAction(output.Tools,"取消翻译"),"segmented request keeps scroll and reports inside toolbar");
                SelectTranslation(false,false);
                Tests.Check(aiJob==null && page.OnlineLabel.Text=="在线" && page==output.Content && offset==output.VerticalOffset,"switch back");
                SelectTranslation(true,false);Tests.Pump(100);
                Tests.Check(aiJob!=null && HasAction(output.Tools,"取消翻译"),"old task cannot clear next request");
                input.Text="Good evening.";
                prefs.PreferAi=true;
                RunLive();Tests.Pump(200);DemoPreview("wait-new-"+theme);CheckToolbar(false,false,true);
                Tests.Check(output.Content!=page && HasAction(output.Tools,"取消翻译") && !HasAction(output.Content,"取消"),"first request");
                Click(Tests.FindButton(output.Tools,"取消翻译"));
                Tests.Check(output.Tools==null && aiJob==null && armedText==null,"first request cancel");
                Tests.Pump(200);DemoPreview("draft-tools-"+theme);CheckToolbar(false,false,false);
                Tests.Check(!Tests.FindButton(output.Content,"重试").IsEnabled,"no retry until first request");
                mock.Delay=100;RunLive();Tests.Pump(510);
                Tests.Check(showingAi && HasAction(output.Tools,"重试") && !HasAction(output.Tools,"取消翻译"),"completion restores retry");
            } finally {Cleanup();Close();}
        }
    }
}
