using System;
using System.Windows;
using System.Windows.Controls;

namespace QuickDict {
    sealed partial class Settings {
        void VerifyGuide(string label,string url) {
            var link=Tests.FindButton(scroll,label);
            Tests.Check(link!=null && (Uri)link.Tag==new Uri(url) && link.ActualWidth>44 &&
                !IsVisible && scroll.ScrollableWidth==0,"offscreen help link "+label);
        }
        internal void CheckGuides(int theme) {
            Action<string> render=page=>{
                Tests.Pump(365);
                Tests.Render((Border)Content,Width,Height,"guide-"+page+"-"+theme);
            };
            try{
                ShowLookup();render("lookup");
                VerifyGuide("如何更换快捷键",ShortcutGuide);
                VerifyGuide("历史与剪贴板",HistoryGuide);
                VerifyGuide("词条阅读指南",WordGuide);
                ShowTranslationSettings();render("translation");
                VerifyGuide("长文阅读与点查",ReadingGuide);
                ShowOcr();render("ocr");
                VerifyGuide("截图识别指南",OcrGuide);
                ShowStartup();render("general");
                VerifyGuide("更新指南",UpdateGuide);
                ShowComponents();render("components");
                VerifyGuide("如何本地导入",Docs+"guide/update.html#transfer");
                ShowAbout();render("about");
                VerifyGuide("常见问题",FaqGuide);
                VerifyGuide("固定窗口与恢复会话",SessionGuide);
                Tests.Check(scroll.ScrollableHeight==0,"tips fit");
                Tests.FindButton(scroll,"数据与隐私").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                render("privacy");
                VerifyGuide("查看隐私说明",PrivacyGuide);
                Tests.Check(scroll.ScrollableHeight==0,"privacy fits");
                Console.WriteLine("GUIDES PASS "+theme);
            }finally{Close();}
        }
    }
}
