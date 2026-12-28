using System;
using System.Linq;
using System.IO;
using System.Windows.Documents;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace QuickDict {
    sealed partial class Floating {
        void SimulatePaste(string value){
            var data=new DataObject(DataFormats.UnicodeText,value);
            var paste=new DataObjectPastingEventArgs(data,false,DataFormats.UnicodeText);
            input.RaiseEvent(paste);
            Tests.Check(!paste.CommandCancelled,"let the text box handle pastes");
            input.SelectedText=value;
        }
        public void CheckDraft(int width){
            string saved=Path.GetFullPath(".cache/peek-"+Guid.NewGuid().ToString("N")+".txt");
            favorites=new FavoriteWords(saved);
            try{
                var mock=new MockAi{Answer=MockAi.Envelope("模拟译文")};
                aiClient=new AiClient(mock);
                prefs.Ai.Index=AiOptions.Custom;
                prefs.Ai.CustomUrl="http://127.0.0.1:1234/v1";
                prefs.Ai.Models[prefs.Ai.Index]="demo";
                prefs.AiTranslation=prefs.PreferAi=true;
                PrepareOrb();OpenBar();Tests.Pump(460);
                input.IsInactiveSelectionHighlightEnabled=true;
                string lines="短文窗口保持原尺寸。\r\n80%、100%、150% 缩放均通过后台测试。";
                string sentence="Select text from the clipboard and keep the original text editable until the user is ready to translate.";
                LookupHome(lines);TestKey(Key.Tab);Tests.Pump(420);
                DemoPreview("draft-lines-"+width);
                Tests.Check(live && input.Text==lines && input.SelectedText==lines && input.SelectionOpacity<.3 &&
                    translator==null && mock.Calls==0 && HasAction(output.Content,"在线"),"multiline Tab is an unsent draft");
                Click(clearInput);Tests.Pump(360);
                Tests.Check(!live && expanded && input.Text=="" && SheetProgress==0 && input.TextWrapping==TextWrapping.NoWrap,"clear to bar");
                LookupHome("hello");TestKey(Key.Tab);Tests.Pump(200);
                DemoPreview("draft-word-"+width);
                Tests.Check(!live && input.SelectedText=="hello" && choices.Count==0,"short Tab");
                SimulatePaste("ab");Tests.Pump(200);
                Tests.Check(!live && input.Text=="ab","short paste");
                input.Select(1,0);SimulatePaste(sentence);Tests.Pump(420);
                Tests.Check(live && input.Text=="a"+sentence+"b" && mock.Calls==0 && translator==null,"paste within text");
                input.SelectAll();input.SelectedText="";Tests.Pump(300);
                Tests.Check(!live && output.Content==null && expanded,"keyboard deletion folds");
                SummonText(String.Concat(Enumerable.Repeat(lines+"\r\n",25)),true);
                Tests.Pump(550);DemoPreview("draft-selection-"+width);Tests.Pump(140);DemoPreview("draft-selection-"+width);
                Tests.Check(live && input.SelectionLength==input.Text.Length && input.VerticalOffset<1 &&
                    input.ExtentHeight>input.ViewportHeight && mock.Calls==0,"long selection starts at top");
                Click(returnButton);Tests.Pump(300);
                SimulatePaste("one\ntwo");Tests.Pump(410);
                Tests.Check(live && !IsVisible && mock.Calls==0 && aiJob==null,"short lines do not submit");
                TestKey(Key.Enter);Tests.Pump(700);
                Tests.Check(mock.Calls==2 && showingAi,"explicit enter submits each line once");
                Click(clearInput);Tests.Pump(330);
                LookupHome(sentence);TestKey(Key.Tab);Tests.Pump(360);
                Tests.Check(live && mock.Calls==2 && input.SelectedText==sentence,"single-line overflow");
                input.Text="我吃了一个苹果。\n这是我的书。";
                input.SelectAll();
                ShowTranslation(Translated("I ate an apple.\nThis is my book.",false));
                Tests.Pump(500);DemoPreview("draft-result-"+width);
                var card=(TranslationPage)output.Content;
                var body=(TextBlock)card.Children[0];
                TapResultWord(body,"apple");
                Tests.Check(HasAction(wordTip,"收藏 apple") && HasAction(wordTip,"朗读 apple"),"translated English lookup");
                Click(Tests.FindButton(wordTip,"收藏 apple"));
                Tests.Check(favorites.Contains("apple") && HasAction(wordTip,"取消收藏 apple"),"save from tip");
                DemoPreview("draft-star-"+width);
                Tests.Check(wordTip.Margin.Top+wordTip.Height<=rule.Margin.Top,"result tip above");
                HideTip();PeekAt(input.Text,5,false,0);
                Tests.Pump(650);
                Tests.Check(wordTip.Visibility==Visibility.Collapsed,"preserve selected source");
                input.Select(0,0);PeekAt(input.Text,5,false,0);
                Tests.Pump(850);
                Tests.Check(wordTip.Visibility==Visibility.Collapsed,"Chinese source cannot open lookup");
                HideTip();
                SetSourceMode(1);Tests.Pump(320);DemoPreview("draft-compact-"+width);
                TapResultWord(body,"apple");
                Tests.Check(wordTip.Margin.Top+wordTip.Height<=rule.Margin.Top && HasAction(wordTip,"取消收藏 apple"),"compact tip above");
                DemoPreview("draft-compact-"+width);
                HideTip();SetSourceMode(0);Tests.Pump(300);
                Click(Tests.FindButton(output.Tools,"双语对照"));Tests.Pump(350);
                DemoPreview("draft-pairs-"+width);
                var pairs=(TextBlock)card.Children[1];
                TapResultWord(pairs,"apple");
                Tests.Check(HasAction(wordTip,"取消收藏 apple") && wordTip.Margin.Top>180,"upper pair shows below");
                DemoPreview("draft-paired-tip-"+width);
                Click(Tests.FindButton(wordTip,"取消收藏 apple"));
                Tests.Check(!favorites.Contains("apple") && HasAction(wordTip,"收藏 apple"),"unsave from tip");
                HideTip();TapResultWord(pairs,"苹果");
                Tests.Check(wordTip.Visibility==Visibility.Collapsed,"Chinese pairs cannot open lookup");
                Tests.Check(mock.Calls==2 && !IsVisible,"tap uses offline lookup");
                Console.WriteLine("DRAFT PASS "+width);
            }finally{Cleanup();Close();if(File.Exists(saved))File.Delete(saved);}
        }
        void TapResultWord(TextBlock body,string word){
            var p=body.ContentStart;
            while(p!=null){
                if(p.GetPointerContext(LogicalDirection.Forward)==TextPointerContext.Text){
                    string run=p.GetTextInRun(LogicalDirection.Forward);
                    int index=run.IndexOf(word,StringComparison.Ordinal);
                    if(index>=0){
                        var r=p.GetPositionAtOffset(index+1).GetCharacterRect(LogicalDirection.Forward);
                        PeekResult(body,new Point(r.Left+1,r.Top+r.Height/2));
                        Tests.Pump(500);
                        return;
                    }
                }
                p=p.GetNextContextPosition(LogicalDirection.Forward);
            }
            throw new Exception("Missing rendered word "+word);
        }
    }
}
