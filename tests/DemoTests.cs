using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace QuickDict {
    sealed partial class Floating {
        void DemoPreview(string name){
            var frame=Tests.Render(stage,Width,Height,"demo-frame");
            var bounds=new Int32Rect((int)Math.Round(BarX*zoom),(int)Math.Round(PanelTop*zoom),
                (int)Math.Round(layout.Width*zoom),(int)Math.Round((PanelGrowth+Bar)*zoom));
            var png=new System.Windows.Media.Imaging.PngBitmapEncoder();
            png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(new System.Windows.Media.Imaging.CroppedBitmap(frame,bounds)));
            using(var f=File.Create(".cache/"+name+".png"))png.Save(f);
        }
        public void CheckDemo(int theme){
            var path=Path.GetFullPath(".cache/demo-"+Guid.NewGuid().ToString("N")+".txt");
            favorites=new FavoriteWords(path);
            try{
                PrepareOrb();OpenBar();Tests.Pump(480);
                var mock=new MockAi {Answer=MockAi.Envelope("雨停后，山间的小路渐渐清晰起来。")};
                aiClient=new AiClient(mock);
                prefs.Ai.Index=AiOptions.Custom;
                prefs.Ai.CustomUrl="http://127.0.0.1:1234/v1";
                prefs.Ai.Models[prefs.Ai.Index]="demo";
                prefs.AiTranslation=prefs.PreferAi=true;
                input.Text="After the rain, the mountain path slowly came into view.";
                RunLive();
                Tests.Check(aiJob!=null,"mock translation started");
                LostWindowFocus();Tests.Pump(620);
                Tests.Check(parked && !expanded && showingAi && aiJob==null,"response retained");
                SummonShortcut();Tests.Pump(500);
                Tests.Check(live && expanded && !parked && mock.Calls==1 && input.Text.StartsWith("After"),"restore without network");
                Click(pinButton);LostWindowFocus();
                Tests.Check(expanded && pinned && Topmost,"pin");
                DemoPreview("demo-translation-"+theme);
                var longText=String.Concat(System.Linq.Enumerable.Repeat("The quick brown fox jumps over the lazy dog. ",28));
                input.Text=longText;
                ShowTranslation(Translated(longText,true));
                Tests.Pump(260);Tests.Render(stage,Width,Height,"demo-long-"+theme);
                input.ScrollToVerticalOffset(38);output.ScrollToVerticalOffset(74);
                Tests.Pump(180);Tests.Render(stage,Width,Height,"demo-long-"+theme);
                double scrollBefore=output.VerticalOffset,sourceBefore=input.VerticalOffset;
                Tests.Check(scrollBefore>0 && sourceBefore>0,"scrolled before hiding");
                Click(pinButton);LostWindowFocus();Tests.Pump(360);SummonShortcut();Tests.Pump(500);
                Tests.Render(stage,Width,Height,"demo-long-"+theme);Tests.Pump(100);
                Tests.Check(Math.Abs(output.VerticalOffset-scrollBefore)<2 && Math.Abs(input.VerticalOffset-sourceBefore)<2,"restore scroll");
                Click(clearInput);Tests.Pump(300);
                Tests.Check(!live && expanded && input.Text=="" && output.Content==null,"trash returns to capsule");
                SummonText("close with text",true,true);Tests.Pump(330);
                Click(closeEditor);Tests.Pump(370);
                Tests.Check(!expanded && !parked && !pinned,"close discards");
                OpenBar();Tests.Pump(480);
                SummonText("expired",false,true);Tests.Pump(320);
                LostWindowFocus();Tests.Pump(320);parkedAt-=61000;SummonShortcut();Tests.Pump(500);
                Tests.Check(!parked && !live && input.Text=="","timeout");
                using(var dict=new Lexicon(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","words.qd"))){
                    Detail(dict.Find("ice cream",true)[0]);
                    Tests.Check(HasAction(listScroll.Content as UIElement,"收藏 ice cream"),"phrase in dictionary");
                    foreach(var word in new[]{"horizon","serene","journey","true"}){
                        var items=dict.Find(word,true);
                        var rows=Candidates(items);
                        Tests.Check(!HasAction(rows,"朗读 "+word),"candidate has no speaker");
                        Click(Tests.FindButton(rows,"收藏 "+word));
                        Tests.Check(HasAction(rows,"取消收藏 "+word),"star updates in place");
                    }
                    Detail(dict.Find("true",true)[0]);
                    Tests.Check(HasAction((UIElement)listScroll.Content,"朗读 true"),"detail keeps pronunciation");
                    Status("");Tests.Pump(160);
                    DemoPreview("demo-detail-"+theme);
                }
                Tests.Check(new FavoriteWords(path).Read().Count==4 && !favorites.Toggle("two\nwords"),"one entry per line, persistent");
                Click(lookupClear);Tests.Pump(180);
                foreach(bool left in new[]{false,true}){
                    center=new Point(left?1080:120,360);
                    SetExpansion(Placement.For(new Rect(0,0,1200,800),center,prefs.LookupWidth));
                    ArrangeBar();DrawFrame(1);
                    double distance=favoriteMotion.X-searchMotion.X;
                    DrawFrame(1.025);
                    DemoPreview("demo-bounce-"+theme+"-"+left);
                    Tests.Check(Math.Abs(favoriteMotion.X-searchMotion.X-distance)<.001 &&
                        Math.Abs(favoriteMotion.X)>1,"favorites tracks search during spring");
                    DrawFrame(1);
                }
                Click(openFavorites);Tests.Pump(300);
                var page=favoritePage;
                Tests.Check(!page.IsVisible && listTarget==0 && page.Content is SettingsFrame,"independent offscreen favorites window");
                var root=(SettingsFrame)page.Content;
                Tests.Render(root,page.Width,page.Height,"demo-favorites-"+theme);
                page.filter.Text="旅行";
                Tests.Check(HasAction(root,"journey") && !HasAction(root,"true"),"Chinese filter");
                page.filter.Text="HORIZ";
                Tests.Check(HasAction(root,"horizon") && !HasAction(root,"true"),"English filter");
                page.filter.Clear();
                Click(Tests.FindButton(root,"取消收藏 true"));
                Tests.Check(favorites.Read().Count==4 && HasAction(root,"true") && HasAction(root,"收藏 true"),"pending removal stays in list");
                page.filter.Text="true";page.Refresh();
                Click(Tests.FindButton(root,"收藏 true"));
                Tests.Check(favorites.Contains("true"),"undo");
                page.filter.Clear();
                Click(Tests.FindButton(root,"取消收藏 true"));
                Click(Tests.FindButton(root,"journey"));
                Tests.Pump(360);
                Tests.Render(root,page.Width,page.Height,"demo-expanded-"+theme);
                Tests.Check(input.Text=="" && page==favoritePage,"open in favorites without typing in lookup");
                page.Close();
                Tests.Check(favorites.Read().Count==3 && !favorites.Contains("true"),"removal committed on close");
                Fold();Tests.Pump(350);
                prefs.FixedLookup=true;SummonShortcut();
                var fixedView=fixedBar;
                fixedView.SummonText("hello",false,true);Tests.Pump(320);
                fixedView.LostWindowFocus();SummonShortcut();
                Tests.Check(fixedView.expanded && fixedView.live && fixedView.input.Text=="hello","fixed resume");
                fixedView.ReturnToLookup();Tests.Check(!fixedView.live && fixedView.input.Text=="","return");
                Tests.Check(!IsVisible && !fixedView.IsVisible,"offscreen only");
                Console.WriteLine("DEMO PASS "+theme);
            }finally{Cleanup();Close();if(File.Exists(path))File.Delete(path);}
        }
    }
}
