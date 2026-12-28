using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace QuickDict {
    sealed partial class Floating {
        void ListPreview(string name){
            var frame=Tests.Render(stage,Width,Height,"library-frame");
            double start=Double.IsNaN(Canvas.GetTop(results))?barY-Placement.Gap-results.ActualHeight:barY;
            var bounds=new Int32Rect((int)BarX,(int)start,(int)layout.Width,(int)(results.ActualHeight+Placement.Gap+Bar));
            var png=new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(new CroppedBitmap(frame,bounds)));
            using(var f=File.Create(".cache/"+name+".png"))png.Save(f);
        }
        static SettingsScroll ListScroller(DependencyObject item){
            if(item is SettingsScroll)return (SettingsScroll)item;
            foreach(var child in LogicalTreeHelper.GetChildren(item).OfType<DependencyObject>()){
                var found=ListScroller(child);
                if(found!=null)return found;
            }
            return null;
        }
        public void CheckDetailBounds(int z){
            try{
                PrepareOrb();
                var area=ContentArea(new Rect(0,0,1440,900));
                var point=new Point(80,area.Bottom-Placement.Pad-Placement.Gap-Bar/2-300);
                center=new Point(point.X*prefs.Zoom,point.Y*prefs.Zoom);
                SetStage(Placement.For(area,point,380));
                OpenBar();Tests.Pump(420);
                Tests.Check(!layout.Up,"initially below");
                Detail(new Entry{Word="example",Summary="例子",Meaning=String.Join("\n",Enumerable.Repeat("含义很长时也要能滚动到最后一行。",42))});
                Tests.Pump(480);
                Tests.Render(stage,Width,Height,"library-long-"+z);
                var up=Double.IsNaN(Canvas.GetTop(results));
                Tests.Check(up==(layout.SpaceAbove>layout.SpaceBelow),"more space");
                double first=Top+(up?barY-Placement.Gap-results.ActualHeight:barY+Bar+Placement.Gap)*zoom;
                Tests.Check(first>=0 && first+results.ActualHeight*zoom<=900 && listScroll.ScrollableHeight>0,"limited to screen");
                Tests.Check(Math.Abs(Top+barY*zoom-layout.Top*zoom)<1,"fixed input");
                listScroll.ScrollToEnd();Tests.Render(stage,Width,Height,"library-end-"+z);
                Tests.Pump(120);
                Tests.Check(listScroll.VerticalOffset>=listScroll.ScrollableHeight-1,"last line reachable");
                ClearSource();Tests.Pump(260);
                ShowList(Message("未找到匹配词条"));Tests.Pump(230);
                Tests.Check(!Double.IsNaN(Canvas.GetTop(results)) && listTarget<=Placement.List,"ordinary candidates below");
                Console.WriteLine("DETAIL PASS "+z);
            }finally{Cleanup();Close();}
        }
        static void CheckSlide(FavoriteWindow window,bool back,int theme){
            var frame=(SettingsFrame)window.Content;
            var host=(Grid)((DockPanel)frame.Child).Children[1];
            Tests.Check(host.Children.Count==2,"both pages remain during slide");
            var top=host.Children.Cast<UIElement>().OrderByDescending(Panel.GetZIndex).First();
            var bottom=host.Children.Cast<UIElement>().Single(p=>p!=top);
            Tests.Check(top.IsHitTestVisible!=back && bottom.IsHitTestVisible==back,"only incoming page is interactive");
            Tests.Pump(85);
            double front=top.RenderTransform.Value.OffsetX;
            double rear=bottom.RenderTransform.Value.OffsetX;
            Tests.Check(front>0 && front<host.ActualWidth && rear<0 && rear>-host.ActualWidth*.28,"opposing page motion");
            Tests.Render(frame,window.Width,window.Height,"slide-"+(back?"back-":"open-")+theme);
        }
        public void CheckLibrary(int theme){
            string file=Path.GetFullPath(".cache/library-"+Guid.NewGuid().ToString("N"));
            recent=new RecentWords(file+".history");
            favorites=new FavoriteWords(file+".favorites");
            try{
                Tests.Check(!prefs.RememberWords,"history is opt-in");
                prefs.RememberWords=true;
                PrepareOrb();
                var area=new Rect(0,0,1200,860);
                center=new Point(55,theme==1?805:55);
                SetStage(Placement.For(area,center,440));
                OpenBar();Tests.Pump(440);
                foreach(string word in new[]{"apple","journey","dictionary","study","beautiful","happy","true","give"}){
                    recent.Record(word);favorites.Toggle(word);
                }
                LookupHome(null);Tests.Pump(480);
                var rows=(StackPanel)listScroll.Content;
                Tests.Check(rows.Children.Count==5 && HasAction(rows,"取消收藏 give"),"five recent candidates");
                ListPreview("history-five-"+theme);
                LookupHome("The sky is blue.");Tests.Pump(350);
                rows=(StackPanel)listScroll.Content;
                Tests.Check(rows.Children.Count==5 && HasAction(rows.Children[4],"填入剪贴板") && HasAction(rows.Children[0],"取消收藏 give"),"four plus separate last clip");
                ListPreview("history-clip-"+theme);
                Tests.Check(listScroll.ScrollableHeight<2,"all rows visible");
                prefs.RememberWords=false;LookupHome("Open now");Tests.Pump(250);
                Tests.Check(((StackPanel)listScroll.Content).Children.Count==1,"clipboard alone");
                prefs.RememberWords=true;
                JumpWord("give");Tests.Pump(720);
                ListPreview("give-"+theme);
                Tests.Check(results.ActualHeight>Placement.List && listScroll.ScrollableHeight<2 &&
                    Math.Abs(Top+barY-layout.Top)<1,"detail expands without moving bar");
                Tests.Check(theme==1?Double.IsNaN(Canvas.GetTop(results)):!Double.IsNaN(Canvas.GetTop(results)),"side");
                JumpWord("happy");Tests.Pump(500);
                Tests.Check(HasAction((UIElement)listScroll.Content,"朗读例句") && HasAction((UIElement)listScroll.Content,"glad"),"extras on");
                prefs.ShowExamples=prefs.ShowRelated=false;
                JumpWord("happy");Tests.Pump(480);
                Tests.Check(!HasAction((UIElement)listScroll.Content,"朗读例句") && !HasAction((UIElement)listScroll.Content,"glad"),"extras off");
                ShowFavorites();Tests.Pump(340);
                var window=favoritePage;
                var root=(SettingsFrame)window.Content;
                Tests.Render(root,window.Width,window.Height,"library-"+theme);
                Tests.Check((Uri)Tests.FindButton(root,"收藏指南").Tag==new Uri(Settings.FavoritesGuide),"favorite guide");
                Tests.Check(window.filter.FocusVisualStyle==null && !window.IsVisible,"no native focus");
                Click(Tests.FindButton(root,"字母顺序"));Tests.Pump(320);
                window.filter.Text="happy";
                Click(Tests.FindButton(root,"happy"));
                CheckSlide(window,false,theme);
                var pages=(Grid)((DockPanel)root.Child).Children[1];
                var sheet=pages.Children[0];
                double position=sheet.RenderTransform.Value.OffsetX;
                Click(Tests.FindButton(root,"返回收藏夹"));
                // WPF applies the new animation on the next dispatcher tick.
                Tests.Pump(32);
                Tests.Check(sheet.RenderTransform.Value.OffsetX>=position-1 && sheet.RenderTransform.Value.OffsetX<pages.ActualWidth,"quick return continues from current position");
                Tests.Pump(385);
                Tests.Check(pages.Children.Count==1 && pages.Children[0].IsHitTestVisible,"interrupted slide cleaned up");
                Click(Tests.FindButton(root,"happy"));Tests.Pump(380);
                Tests.Render(root,window.Width,window.Height,"library-happy-"+theme);
                Tests.Check(HasAction(root,"返回收藏夹") && HasAction(root,"朗读例句") && HasAction(root,"glad") && HasAction(root,"unhappy"),"favorite always full");
                Click(Tests.FindButton(root,"glad"));Tests.Pump(310);
                Tests.Check(HasAction(root,"朗读 glad"),"linked details");
                Click(Tests.FindButton(root,"返回收藏夹"));Tests.Pump(370);
                Click(Tests.FindButton(root,"返回收藏夹"));Tests.Pump(370);
                Tests.Check(window.filter.Text=="happy" && HasAction(root,"happy") && !HasAction(root,"give"),"filter retained");
                window.filter.Clear();
                Tests.Render(root,window.Width,window.Height,"library-sorted");
                var scroller=ListScroller(root);
                scroller.ScrollToVerticalOffset(96);
                Tests.Render(root,window.Width,window.Height,"library-scrolled");
                Tests.Pump(120);
                var offset=scroller.VerticalOffset;
                var fade=((LinearGradientBrush)scroller.OpacityMask).GradientStops;
                Tests.Check(offset>0 && fade[0].Color.A==0,"scrolled with top fade");
                Click(Tests.FindButton(root,"give"));Tests.Pump(320);
                Tests.Render(root,window.Width,window.Height,"library-give-"+theme);
                Tests.Check(HasAction(root,"上一词") && HasAction(root,"下一词"),"paging");
                Click(Tests.FindButton(root,"下一词"));Tests.Pump(370);
                Tests.Check(HasAction(root,"朗读 happy") && HasAction(root,"glad"),"next details");
                Click(Tests.FindButton(root,"上一词"));Tests.Pump(370);
                Click(Tests.FindButton(root,"取消收藏 give"));
                Click(Tests.FindButton(root,"返回收藏夹"));
                CheckSlide(window,true,theme);Tests.Pump(310);
                Tests.Check(pages.Children.Count==1 && pages.Children[0].IsHitTestVisible,"returned to list");
                Tests.Render(root,window.Width,window.Height,"library-back-"+theme);
                Tests.Pump(160);
                Tests.Check(Math.Abs(scroller.VerticalOffset-offset)<1,"scroll restored");
                Tests.Check(HasAction(root,"收藏 give") && favorites.Read().Count==8,"pending");
                window.Close();
                Tests.Check(!favorites.Contains("give") && favorites.Read().Count==7,"removal on close");
                Console.WriteLine("LIBRARY PASS "+theme);
            }finally{Cleanup();Close();foreach(var p in new[]{file+".history",file+".favorites"})if(File.Exists(p))File.Delete(p);}
        }
    }
}
