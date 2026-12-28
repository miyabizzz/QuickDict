using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace QuickDict {
    sealed partial class Floating {
        public void CheckPhrases(int width){
            const string sentence="I look forward to seeing you again.";
            using(var lex=new Lexicon(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","words.qd"))){
                Tests.Check(lex.ReadAt("An apple.",4).Word=="apple" && lex.ReadAt("An apple.",2)==null,"word under pointer");
                foreach(var part in new[]{"look","forward","to"}){
                    var hit=lex.ReadAt(sentence,sentence.IndexOf(part,StringComparison.Ordinal));
                    Tests.Check(hit.Word=="look forward to" && hit.Summary.Contains("盼望"),"longest phrase from "+part);
                }
                Tests.Check(lex.ReadAt("She took care of me.",10).Word=="take care of","inflection");
                Tests.Check(lex.ReadAt("LOOK   forward\tTO",10).Word=="look forward to","case and whitespace");
                Tests.Check(lex.ReadAt("I used to sing.",4).Word=="used to","literal before root");
                Tests.Check(lex.ReadAt("He lives in New York City.",17).Word=="New York City","proper noun");
                foreach(var separator in new[]{", ",". ","\n","\r\n","中文"," / "}){
                    var text="take"+separator+"care of";
                    Tests.Check(lex.ReadAt(text,1).Word=="take","boundary "+separator);
                }
                Tests.Check(lex.ReadAt("look forward to it. I went forward.",30).Word=="go forward","second occurrence");
                Tests.Check(lex.ReadAt("这是中文",1)==null,"no Chinese lookup");
                var longLine=new string('x',11000)+" I look forward to it.";
                Tests.Check(lex.ReadAt(longLine,11009).Word=="look forward to","long text");
                Tests.Check(lex.ReadAt("as a matter of fact",8).Word=="as a matter of fact","long expression");
            }
            var saved=Path.GetFullPath(".cache/phrase-"+Guid.NewGuid().ToString("N")+".txt");
            favorites=new FavoriteWords(saved);
            try{
                PrepareOrb();OpenBar();Tests.Pump(430);
                input.Text=sentence;
                Morph(true);
                ShowTranslation(Translated("我期待着再次见到你。",true));
                input.Select(0,0);Tests.Pump(450);DemoPreview("phrase-before-"+width);
                PeekAt(input.Text,9,false,0);Tests.Pump(350);DemoPreview("phrase-source-"+width);
                var sound=Tests.FindButton(wordTip,"朗读 look forward to");
                var star=Tests.FindButton(wordTip,"收藏 look forward to");
                Tests.Check(sound!=null && star.IsEnabled && Grid.GetColumn(star)==1 && Grid.GetColumn(sound)==2 &&
                    !HasAction(wordTip,"收起释义") && !HasAction(wordTip,"单词") && wordTip.Height==56,"phrase first; two icons");
                Click(star);
                Tests.Check(favorites.Contains("look forward to") && !favorites.Contains("forward"),"independent phrase");
                Tests.Check(((Grid)wordTip.Child).Children[0] is StackPanel && !HasAction(wordTip,"朗读 forward"),"phrase text is not a toggle");
                PeekAt(input.Text,3,false,0);Tests.Pump(200);
                Tests.Check(HasAction(wordTip,"取消收藏 look forward to"),"same phrase on repeated lookup");
                input.Text="Forward!";
                input.Select(0,0);PeekAt(input.Text,1,false,0);Tests.Pump(250);
                Tests.Check(HasAction(wordTip,"朗读 forward") && HasAction(wordTip,"收藏 forward"),"standalone word");
                Tests.Check(wordTip.Margin.Top>=rule.Margin.Top+48 && wordTip.Margin.Top+wordTip.Height<=controls.Height,"source lookup below");
                Click(Tests.FindButton(wordTip,"收藏 forward"));
                Tests.Check(favorites.Contains("forward") && favorites.Read().Count==2,"word and phrase both saved");
                input.Text="我期待着再次见到你。";
                ShowTranslation(Translated(sentence,false));
                Tests.Pump(330);DemoPreview("phrase-result-before-"+width);
                var body=(TextBlock)((TranslationPage)output.Content).Children[0];
                TapResultWord(body,"forward");DemoPreview("phrase-result-"+width);
                Tests.Check(wordTip.Margin.Top+wordTip.Height<=rule.Margin.Top && HasAction(wordTip,"朗读 look forward to") &&
                    HasAction(wordTip,"取消收藏 look forward to"),"result lookup above");
                HideTip();SetSourceMode(1);Tests.Pump(300);DemoPreview("phrase-fold-before-"+width);
                TapResultWord(body,"forward");DemoPreview("phrase-compact-"+width);
                Tests.Check(wordTip.Margin.Top+wordTip.Height<=rule.Margin.Top && HasAction(wordTip,"取消收藏 look forward to"),"compact");
                HideTip();SetSourceMode(0);Tests.Pump(300);
                input.Text="她照顾我。\n谢谢你。";
                ShowTranslation(Translated("She took care of me.\nThank you.",false));Tests.Pump(350);
                Click(Tests.FindButton(output.Tools,"双语对照"));Tests.Pump(350);DemoPreview("phrase-pair-before-"+width);
                TapResultWord((TextBlock)((TranslationPage)output.Content).Children[1],"care");
                DemoPreview("phrase-pair-"+width);
                Tests.Check(HasAction(wordTip,"朗读 take care of") && !HasAction(wordTip,"收藏 care"),"paired result");
                PeekAt("An apple.",4,true,0);Tests.Pump(300);
                Tests.Check(HasAction(wordTip,"朗读 apple") && HasAction(wordTip,"收藏 apple") &&
                    ((Grid)wordTip.Child).Children[0] is StackPanel,"plain word has no toggle");
                PeekAt(sentence,8,true,0);HideTip();Tests.Pump(220);
                Tests.Check(wordTip.Visibility==Visibility.Collapsed && !IsVisible && aiJob==null && translator==null,"no stale card or request");
                Tests.Check(new FavoriteWords(saved).Contains("look forward to"),"phrase persisted");
                ShowFavorites();Tests.Pump(230);
                var window=favoritePage;
                var root=(FrameworkElement)window.Content;
                window.filter.Text="盼望";Tests.Pump(130);
                Tests.Render(root,window.Width,window.Height,"phrase-library-"+width);
                Tests.Check(HasAction(root,"look forward to") && !HasAction(root,"forward"),"Chinese phrase search");
                Click(Tests.FindButton(root,"look forward to"));Tests.Pump(400);
                Tests.Render(root,window.Width,window.Height,"phrase-detail-"+width);
                Tests.Check(HasAction(root,"返回收藏夹") && HasAction(root,"朗读 look forward to"),"phrase detail");
                Click(Tests.FindButton(root,"取消收藏 look forward to"));
                Tests.Check(favorites.Read().Count==2 && !favorites.Contains("look forward to"),"delayed removal");
                window.Close();
                Tests.Check(favorites.Read().Count==1 && favorites.Contains("forward"),"removal preserves word");
                input.Text="small   robots";ShowTranslation(Translated("小型机器人",true));Tests.Pump(250);
                Click(Tests.FindButton(output.Tools,"收藏 small robots"));
                var reopened=new FavoriteWords(saved);
                Tests.Check(reopened.Contains("SMALL robots") && reopened.Contains("forward") &&
                    FavoriteWords.Valid("a 24-hour service") && !FavoriteWords.Valid("two\nlines"),"phrase normalization and storage");
                ShowFavorites();Tests.Pump(200);
                window=favoritePage;root=(FrameworkElement)window.Content;
                window.filter.Text="小型机器人";Tests.Pump(100);
                Tests.Check(HasAction(root,"small robots"),"non-dictionary phrase searchable by translation");
                window.filter.Text="SMALL  robots";Tests.Pump(100);
                Click(Tests.FindButton(root,"small robots"));Tests.Pump(380);
                Tests.Check(HasAction(root,"取消收藏 small robots") && HasAction(root,"朗读 small robots"),
                    "non-dictionary phrase detail");
                window.Close();
                input.Text="小型机器人";ShowTranslation(Translated("small robots",false));
                Click(Tests.FindButton(output.Tools,"取消收藏 small robots"));
                Tests.Check(!reopened.Read().Contains("small robots") && favorites.Contains("forward"),"reverse phrase removal");
                Console.WriteLine("PHRASES PASS "+width);
            }finally{Cleanup();Close();if(File.Exists(saved))File.Delete(saved);}
        }
    }
}
