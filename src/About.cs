using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace QuickDict {
    sealed partial class Settings {
        static string BuildLabel() {
            return "版本 "+Release.Version;
        }
        static string VocabularyLabel() {
            try {
                using(var lex=new Lexicon(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","words.qd")))
                    return lex.Count.ToString("N0",CultureInfo.InvariantCulture)+" 条词目";
            } catch(IOException) {return "词库不可用";}
              catch(UnauthorizedAccessException) {return "词库不可用";}
              catch(InvalidDataException) {return "词库不可用";}
        }
        void ShowAbout() {
            var page=new StackPanel {Margin=new Thickness(24,16,24,12)};
            page.Children.Add(PageHeader("关于",ShowHome));
            var mark=UI.Box(UI.Ink,32,UI.Icon(UI.Search,38,UI.Paper,2));
            mark.Width=mark.Height=64;
            mark.Margin=new Thickness(0,8,0,6);
            page.Children.Add(mark);
            var name=UI.Text("QuickDict",25,UI.Ink,true);
            name.HorizontalAlignment=HorizontalAlignment.Center;
            page.Children.Add(name);
            var links=UI.Columns(0,1,0,1,0);
            links.HorizontalAlignment=HorizontalAlignment.Center;
            links.Margin=new Thickness(0,0,0,6);
            UI.Add(links,HelpLink("官方网站",Site,36));
            var separator=UI.Box(UI.Line,0);separator.Height=13;
            UI.Add(links,separator,1);
            UI.Add(links,HelpLink("使用文档",Docs,36),2);
            var divider=UI.Box(UI.Line,0);divider.Height=13;
            UI.Add(links,divider,3);
            UI.Add(links,HelpLink("常见问题",FaqGuide,36),4);
            page.Children.Add(links);
            var details=UI.Columns(-1,1,-1);
            var build=UI.Text(BuildLabel(),14);
            var count=UI.Text(VocabularyLabel(),14);
            build.HorizontalAlignment=count.HorizontalAlignment=HorizontalAlignment.Center;
            UI.Add(details,build);
            UI.Add(details,UI.Box(UI.Line,0),1);
            UI.Add(details,count,2);
            page.Children.Add(Card(details));

            var body=new StackPanel();
            Action<int> select=delegate(int index) {
                body.Children.Clear();
                if(index==0) {
                    AboutRow(body,"唤出查词","点悬浮按钮，或在「查词」设置快捷键");
                    AboutRow(body,"补全单词","Tab 填入剪贴板建议，输入后轮选候选词");
                    AboutRow(body,"直接翻译","Ctrl + Enter、连按两次 Enter 或双击放大镜");
                    AboutRow(body,"长文翻译","Shift + Enter 换行，点英文单词查词或收藏");
                    AboutRow(body,"切换译文","启用在线翻译后，按回车切换离线与在线译文");
                } else if(index==1) {
                    AboutRow(body,"本地处理","查词、输入预测、截图识别和离线翻译");
                    AboutRow(body,"在线服务","在线翻译发送原文和提示词给服务商。Edge 语音发送朗读文本给微软。");
                    AboutRow(body,"剪贴板","仅预览，不自动提交。可在查词设置中关闭");
                    AboutRow(body,"本机数据","收藏和最近 50 个查过的单词保存在本机");
                    AboutRow(body,"数据保存","翻译和语音缓存随退出清空，密钥加密保存");
                } else {
                    AboutRow(body,"词库","ECDICT  ·  Linwei  ·  MIT");
                    AboutRow(body,"词汇拓展","WordNet · CMUdict · Tatoeba 例句（CC BY 2.0 FR）。逐条署名见 assets/study-credits.txt。");
                    AboutRow(body,"离线翻译","OPUS-MT  ·  Jörg Tiedemann 与 Santhosh Thottingal  ·  CC BY 4.0\nArgos、CTranslate2、SentencePiece");
                    AboutRow(body,"语音与字体","edge-tts、Python、MiSans");
                    AboutRow(body,"许可文件","见 assets 和已安装组件目录");
                }
                if(index<2){
                    var guide=index==0?HelpLink("固定窗口与恢复会话",SessionGuide):HelpLink("查看隐私说明",PrivacyGuide);
                    guide.HorizontalAlignment=HorizontalAlignment.Right;
                    guide.Margin=new Thickness(0,3,0,-5);
                    body.Children.Add(guide);
                }
                UI.Animate(body,OpacityProperty,.4,1,150);
            };
            var tabs=Segments(new[]{"使用技巧","数据与隐私","开源致谢"},0,select,false);
            tabs.Margin=new Thickness(0,10,0,6);
            page.Children.Add(tabs);
            page.Children.Add(Card(body));
            select(0);
            SwitchPage(page);
        }
        static void AboutRow(StackPanel body,string title,string text) {
            if(body.Children.Count>0) body.Children.Add(Divider());
            var row=UI.Columns(82,-1);
            row.MinHeight=26;
            var value=UI.Text(text,13,UI.Muted);
            value.TextWrapping=TextWrapping.Wrap;
            value.TextTrimming=TextTrimming.None;
            value.LineHeight=19;
            UI.Add(row,UI.Text(title,14,UI.Ink,true));
            UI.Add(row,value,1);
            body.Children.Add(row);
        }
    }
}
