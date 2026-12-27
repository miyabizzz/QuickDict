using System;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Documents;

namespace QuickDict {
    sealed class TranslationPage:StackPanel {
        public Grid Tools;
        public string Translation;
    }

    // Only the text moves. Touch scrolling never moves the controls off screen.
    sealed class ResultPane:DockPanel {
        readonly ScrollViewer view=new ScrollViewer {Focusable=false,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,PanningMode=PanningMode.VerticalOnly};
        readonly Border bar=new Border{Margin=new Thickness(14,0,4,0)};
        public event Action ScrolledDown;
        public ResultPane(){
            view.ScrollChanged+=delegate(object sender,ScrollChangedEventArgs e){
                if(e.OriginalSource!=view)return;
                ReadingFade.Apply(view,e.VerticalOffset,e.ExtentHeight,e.ViewportHeight);
                if(e.VerticalChange>0 && e.ExtentHeightChange==0 && e.ViewportHeightChange==0 && ScrolledDown!=null)
                    ScrolledDown();
            };
            SetDock(bar,Dock.Top);
            Children.Add(bar);Children.Add(view);
        }
        public UIElement Content{
            get{return view.Content as UIElement;}
            set{
                var page=value as TranslationPage;
                bar.Child=page==null?null:page.Tools;
                view.Content=value;
            }
        }
        public Grid Tools{get{return bar.Child as Grid;}}
        public double VerticalOffset{get{return view.VerticalOffset;}}
        public double ScrollableWidth{get{return view.ScrollableWidth;}}
        public void ScrollToTop(){view.ScrollToTop();}
        public void ScrollToVerticalOffset(double value){view.ScrollToVerticalOffset(value);}
    }
    sealed partial class Floating {
        Border wordTip;
        int tipId;
        bool tipFromResult;
        double tipTapY;
        void PlaceWordTip(){
            double top=rule.Margin.Top+49;
            double bottom=controls.Height-wordTip.Height-12;
            if(tipFromResult){
                if(sourceMode==0)top=rule.Margin.Top-wordTip.Height-7;
                else if(sourceMode==1)top=Bar-4;
                else if(tipTapY<(top+bottom+wordTip.Height)/2)top=bottom;
            }
            wordTip.Margin=new Thickness(14,Math.Max(Bar-4,Math.Min(top,bottom)),14,0);
        }
        void HideTip(){
            ++tipId;
            if(wordTip!=null){wordTip.Visibility=Visibility.Collapsed;wordTip.Child=null;}
        }
        static string WordAt(string text,int i){
            if(i<0 || i>=text.Length)return null;
            foreach(Match m in Regex.Matches(text,@"[a-zA-Z]+(?:['’-][a-zA-Z]+)*"))
                if(i>=m.Index && i<m.Index+m.Length)return m.Value;
            return null;
        }
        void PeekAt(string text,int index,bool result,double tapY){
            if(index<0 || index>=text.Length || (!result && input.SelectionLength!=0))return;
            Peek(WordAt(text,index),result,tapY);
        }
        async void Peek(string word,bool result=false,double tapY=0){
            HideTip();
            int ticket=tipId;
            if(word==null || !live || composing || (!result && input.SelectionLength>0))return;
            var entry=await ExactWord(word);
            if(ticket!=tipId || entry==null || !live || !expanded || (!result && input.SelectionLength!=0))return;
            bool canSave=FavoriteWords.Valid(entry.Word);
            var row=UI.Columns(-1,canSave?44:0,44,44);
            bool compact=result && sourceMode==1;
            var title=UI.Text(entry.Word,15,UI.Ink,true);
            var meaning=UI.Text(entry.Summary,14,UI.Muted);
            Panel lines;
            if(compact){
                var inline=UI.Columns(0,-1);
                title.MaxWidth=92;
                meaning.Margin=new Thickness(8,0,0,0);
                UI.Add(inline,title);UI.Add(inline,meaning,1);
                lines=inline;
            }else{
                lines=new StackPanel();
                lines.Children.Add(title);lines.Children.Add(meaning);
            }
            lines.VerticalAlignment=VerticalAlignment.Center;
            lines.Margin=new Thickness(10,0,0,0);
            UI.Add(row,lines);
            if(canSave)UI.Add(row,FavoriteButton(entry.Word),1);
            UI.Add(row,SpeakButton(entry),2);
            UI.Add(row,UI.ActionIcon(UI.Close,HideTip,"收起释义",16),3);
            wordTip.Child=row;
            wordTip.Height=compact?42:56;
            tipFromResult=result;
            tipTapY=tapY;
            PlaceWordTip();
            wordTip.Visibility=Visibility.Visible;
            UI.Animate(wordTip,OpacityProperty,0,1,120);
        }
        void PeekResult(TextBlock block,Point point){
            var pos=block.GetPositionFromPoint(point,false);
            if(pos==null)return;
            // Work in the tapped run. Inline boundaries are not text offsets,
            // and a tap on the right half of a glyph lands after it.
            string left=pos.GetTextInRun(LogicalDirection.Backward);
            string right=pos.GetTextInRun(LogicalDirection.Forward);
            int index=left.Length;
            Rect next=pos.GetCharacterRect(LogicalDirection.Forward);
            if(right.Length==0 || next.Top>point.Y || (point.Y<=next.Bottom && point.X<next.Left))--index;
            PeekAt(left+right,index,true,block.TranslatePoint(point,controls).Y);
        }
        void EnableResultLookup(TextBlock block){
            Point? down=null;
            double offset=0;
            block.AddHandler(Mouse.PreviewMouseDownEvent,new MouseButtonEventHandler(delegate(object sender,MouseButtonEventArgs e){
                if(e.ChangedButton!=MouseButton.Left)return;
                down=e.GetPosition(controls);
                offset=output.VerticalOffset;
            }),true);
            block.AddHandler(Mouse.PreviewMouseUpEvent,new MouseButtonEventHandler(delegate(object sender,MouseButtonEventArgs e){
                var start=down;down=null;
                if(!start.HasValue || e.ChangedButton!=MouseButton.Left || !live ||
                    (start.Value-e.GetPosition(controls)).Length>8 || Math.Abs(output.VerticalOffset-offset)>1)return;
                PeekResult(block,e.GetPosition(block));
            }),true);
        }
        void BuildTip(){
            wordTip=UI.Box(UI.Paper,12,null,true);wordTip.Height=56;
            wordTip.VerticalAlignment=VerticalAlignment.Top;Grid.SetColumnSpan(wordTip,3);
            Panel.SetZIndex(wordTip,1);
            controls.Children.Add(wordTip);
            HideTip();
            input.AddHandler(Mouse.PreviewMouseUpEvent,new MouseButtonEventHandler(delegate(object sender,MouseButtonEventArgs e){
                if(e.ChangedButton==MouseButton.Left && live && !composing)
                    PeekAt(input.Text,input.GetCharacterIndexFromPoint(e.GetPosition(input),false),false,0);
            }),true);
            input.PreviewKeyDown+=delegate(object s,KeyEventArgs e){if(e.Key!=Key.Escape)HideTip();};
            PreviewMouseDown+=delegate{
                if(!wordTip.IsMouseOver && !wordTip.AreAnyTouchesOver)HideTip();
            };
        }
        bool parallel;
        void ClearReading(){parallel=false;HideTip();}
        void ReadingTools(TranslationPage block,TextBlock body,string result,TextBlock caption){
            block.Translation=result;
            if(result.Length!=0)EnableResultLookup(body);
            var source=Segments.Split(input.Text.Trim());
            string[] answers=result.Split('\n');
            bool multiple=source.Length>1 && source.Length==answers.Length && result.Length>0;
            if(!multiple){
                parallel=false;
                UI.Add(block.Tools,caption);
                return;
            }
            var toggle=SmallAction("双语对照",delegate{});
            var label=(TextBlock)toggle.Content;
            UI.Add(block.Tools,toggle);
            // Build one formatted paragraph per pair only when requested.
            var pairs=new TextBlock{TextWrapping=TextWrapping.Wrap,FontFamily=UI.Font,FontSize=17,
                Foreground=UI.Ink,LineHeight=25,Margin=new Thickness(0,3,12,0)};
            EnableResultLookup(pairs);
            block.Children.Add(pairs);
            Action draw=delegate{
                label.Text=parallel?"只看译文":"双语对照";
                System.Windows.Automation.AutomationProperties.SetName(toggle,label.Text);
                body.Visibility=parallel?Visibility.Collapsed:Visibility.Visible;
                pairs.Visibility=parallel?Visibility.Visible:Visibility.Collapsed;
                if(!parallel || pairs.Inlines.Count>0)return;
                for(int i=0;i<source.Length;i++){
                    pairs.Inlines.Add(new System.Windows.Documents.Run((i==0?"":"\n\n")+source[i]+"\n"){Foreground=UI.Muted,FontSize=14});
                    pairs.Inlines.Add(new System.Windows.Documents.Run(answers[i]));
                }
            };
            toggle.Click+=delegate{HideTip();parallel=!parallel;draw();UpdateReadingLayout(block);output.ScrollToTop();};
            draw();
        }
    }
}
