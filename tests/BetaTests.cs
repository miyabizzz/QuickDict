using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace QuickDict {
    sealed partial class Floating {
        internal void CheckBeta(){
            string temp=Path.GetFullPath(".cache/beta-"+Guid.NewGuid().ToString("N")+".txt");
            recent=new RecentWords(temp);
            favorites=new FavoriteWords(temp+".favorites");
            try{
                Tests.Check(!prefs.RememberWords && prefs.ClipboardPreview,"history off, clipboard suggestions independent");
                prefs.RememberWords=true;
                Tests.Check(QuickDict.Release.Version=="1.9.0" && !ReleaseNumber.IsUpgrade("1.9.0",QuickDict.Release.Version),"current stable");
                Tests.Check(ReleaseNumber.IsUpgrade("1.9.0-fix1",QuickDict.Release.Version) && !ReleaseNumber.IsUpgrade("1.8.1",QuickDict.Release.Version),"stable upgrade order");
                foreach(var secret in new[]{"sk-abc","token = a value","验证码为 843636","a@b.com","https://a","abc123!","password: apple"})
                    Tests.Check(RecentWords.Preview(secret)==null,"secret");
                Tests.Check(RecentWords.Preview("The sky is blue.")!=null,"preview");
                recent.Record("true");recent.Record("apple");recent.Record("TRUE");recent.Record("two words");
                Tests.Check(String.Join(",",recent.Items())=="TRUE,apple","recent unique");
                Tests.Check(Study.Find("true")[2].Contains("correct") && Study.Find("happy")[6].Length>0,"study");
                Tests.Check(Study.Find("dictionary")[4].Split('|').Length==4,"syllables");
                var longSource=String.Concat(Enumerable.Repeat("Hello world. ",97));
                Tests.Check(Segments.Split(longSource).All(s=>s.Length<=320),"split length");
                try{Console.WriteLine("syllable audio bytes "+Speaker.Offline("sound","hæ").Length);}
                catch(Exception e){Console.WriteLine("voice unavailable "+e.Message);}
                PrepareOrb();OpenBar();Tests.Pump(450);
                LookupHome("The sky is blue.");Tests.Pump(320);
                DemoPreview("beta-history");
                var home=(UIElement)listScroll.Content;
                Tests.Check(!IsVisible && HasAction(home,"填入剪贴板") && HasAction(home,"apple 苹果") && !live,"home");
                HistoryActions("apple",clipSuggestion);
                Click(Tests.FindButton((UIElement)listScroll.Content,"删除 apple"));Tests.Pump(200);
                Tests.Check(recent.Items().Count==1,"delete history");
                JumpWord("happy");Tests.Pump(620);
                Tests.Check(currentWord!=null && HasAction((UIElement)listScroll.Content,"朗读例句"),"detail");
                DemoPreview("beta-happy");
                JumpWord("glad");Tests.Pump(480);
                Tests.Check(trail.Count==1,"follow");
                Click(Tests.FindButton((UIElement)listScroll.Content,"‹  happy"));
                Tests.Check(input.Text=="happy" && trail.Count==0,"back");
                ClearSource();Tests.Pump(300);
                recent.Record(null);Tests.Check(recent.Items().Count==0,"clear history");
                LookupHome("ignored");
                Click(Tests.FindButton((UIElement)listScroll.Content,"忽略剪贴板"));
                TestKey(System.Windows.Input.Key.Tab);
                Tests.Check(input.Text=="","hidden clipboard ignored");
                LookupHome("Open the local disk.");
                TestKey(System.Windows.Input.Key.Tab);
                Tests.Check(input.Text=="Open the local disk." && clipSuggestion==null,"Tab fills visible suggestion once");
                Tests.Check(input.SelectionLength==input.Text.Length && !live && translator==null,"preview does not submit");
                RunLive();
                for(int i=0;i<600 && translating!=null;i++)Tests.Pump(40);
                string translated=prefs.LocalResults.Get(input.Text);
                Console.WriteLine("local result: "+translated);
                Tests.Check(translated!=null && translated.Contains("本地磁盘"),"OPUS translation");
                input.Select(2,0);PeekAt(input.Text,2,false,0);Tests.Pump(400);
                Tests.Check(wordTip.Visibility==Visibility.Visible,"quick definition");
                DemoPreview("beta-tip");
                var mock=new MockAi {Answer=MockAi.Envelope("测试译文")};
                aiClient=new AiClient(mock);
                prefs.Ai.Index=AiOptions.Custom;
                prefs.Ai.CustomUrl="http://127.0.0.1:1234/v1";
                prefs.Ai.Models[prefs.Ai.Index]="demo";
                prefs.AiTranslation=prefs.PreferAi=true;
                input.Text=String.Concat(Enumerable.Repeat("Open the local disk.\n",9))+"A short example.";
                RunLive();Tests.Pump(800);
                Tests.Check(mock.Calls==2 && showingAi,"deduplicated segments");
                Click(Tests.FindButton(output.Tools,"双语对照"));
                Tests.Pump(350);DemoPreview("beta-parallel");
                var before=output.Tools.TranslatePoint(new Point(),controls);
                output.ScrollToVerticalOffset(150);
                Tests.Pump(230);DemoPreview("beta-scrolled");
                Tests.Check(output.VerticalOffset>0 && output.Tools.TranslatePoint(new Point(),controls)==before,"toolbar fixed");
                Click(Tests.FindButton(output.Tools,"只看译文"));
                Tests.Check(mock.Calls==2 && !parallel,"view switch no requests");
                var retained=output.Content;
                SelectTranslation(true,true);
                Click(Tests.FindButton(output.Tools,"取消翻译"));
                Tests.Pump(250);
                Tests.Check(aiJob==null && showingAi && !IsVisible && retained==output.Content &&
                    HasAction(output.Tools,"重试") && !HasAction(output.Tools,"取消翻译"),"cancel keeps last answer");
                Console.WriteLine("BETA PASS");
            }finally{Cleanup();Close();if(File.Exists(temp))File.Delete(temp);}
        }
    }
}
