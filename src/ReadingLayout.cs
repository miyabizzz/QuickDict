using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace QuickDict {
    static class ReadingFade {
        // Feather only the clipped edges, never the first or last readable line.
        public static void Apply(FrameworkElement area,double offset,double extent,double viewport){
            bool top=offset>1,bottom=extent-viewport-offset>1;
            if(viewport<26 || (!top && !bottom)){area.OpacityMask=null;return;}
            double fade=Math.Min(.2,13/viewport);
            var old=area.OpacityMask as LinearGradientBrush;
            if(old!=null && old.GradientStops[1].Offset==fade &&
                (old.GradientStops[0].Color.A==0)==top && (old.GradientStops[3].Color.A==0)==bottom)return;
            var brush=new LinearGradientBrush{StartPoint=new Point(.5,0),EndPoint=new Point(.5,1)};
            brush.GradientStops.Add(new GradientStop(top?Colors.Transparent:Colors.Black,0));
            brush.GradientStops.Add(new GradientStop(Colors.Black,fade));
            brush.GradientStops.Add(new GradientStop(Colors.Black,1-fade));
            brush.GradientStops.Add(new GradientStop(bottom?Colors.Transparent:Colors.Black,1));
            brush.Freeze();
            area.OpacityMask=brush;
        }
    }

    sealed partial class Floating {
        static readonly DependencyProperty ReadingExtraProperty=DependencyProperty.Register(
            "ReadingExtra",typeof(double),typeof(Floating),new PropertyMetadata(0.0,OnReadingFrame));
        static readonly DependencyProperty SourceFoldProperty=DependencyProperty.Register(
            "SourceFold",typeof(double),typeof(Floating),new PropertyMetadata(0.0,OnReadingFrame));
        static readonly DependencyProperty WritingProperty=DependencyProperty.Register(
            "Writing",typeof(double),typeof(Floating),new PropertyMetadata(0.0,OnReadingFrame));
        double Writing{get{return (double)GetValue(WritingProperty);}}
        double NormalSource{get{return Math.Max(36,Math.Min(114,Math.Floor(layout.Room*.43)));}}
        double ReadingExtra{get{return (double)GetValue(ReadingExtraProperty);}}
        double SourceFold{get{return (double)GetValue(SourceFoldProperty);}}
        double BaseGrowth{get{return layout.Room+Placement.Gap;}}
        double PanelGrowth{get{return BaseGrowth+ReadingExtra;}}
        double PanelRise{get{
            // Grow towards the original side first. If it runs out of room,
            // borrow space from the opposite side without moving the resting orb.
            return layout.Up?Math.Min(PanelGrowth,layout.SpaceAbove):Math.Max(0,PanelGrowth-layout.SpaceBelow);
        }}
        double LimitExtra{get{return Math.Max(0,Math.Min(layout.ReadingLimit-Bar,layout.SpaceAbove+layout.SpaceBelow)-BaseGrowth);}}
        bool HasReadingSpace{get{return stage.Height>2*restingBarY+Bar+.5;}}
        double targetExtra;
        bool writing;
        int sourceMode;
        Button sourcePreview;
        TextBlock previewText;
        static void OnReadingFrame(DependencyObject obj,DependencyPropertyChangedEventArgs args){
            var w=(Floating)obj;
            if(w.closed || w.sourcePreview==null)return;
            w.ArrangeReadingRows();
            w.SetFieldBounds();
            w.DrawFrame((double)w.GetValue(ProgressProperty));
        }
        void BuildReadingLayout(){
            var row=UI.Columns(-1,28);
            previewText=UI.Text("",15,UI.Muted);
            UI.Add(row,previewText);
            UI.Add(row,UI.Icon("M6 9 L12 15 L18 9",16,UI.Muted),1);
            sourcePreview=UI.Button(row,delegate{
                SetSourceMode(0);
                if(IsVisible)input.Focus();
            },"展开原文",38);
            sourcePreview.VerticalAlignment=VerticalAlignment.Top;
            sourcePreview.Margin=new Thickness(18,Bar-3,18,0);
            sourcePreview.Visibility=Visibility.Collapsed;
            Grid.SetColumnSpan(sourcePreview,3);
            controls.Children.Add(sourcePreview);
            output.ScrolledDown+=delegate{
                HideTip();
                if(!live || !expanded || parked || parallel || sourceMode!=0 || output.Tools==null ||
                   composing || SheetProgress<.95)return;
                if(targetExtra>0 || input.ExtentHeight>input.ViewportHeight+1)
                    SetSourceMode(1);
            };
            input.AddHandler(ScrollViewer.ScrollChangedEvent,new ScrollChangedEventHandler(delegate(object s,ScrollChangedEventArgs e){
                if(live)ReadingFade.Apply(input,e.VerticalOffset,e.ExtentHeight,e.ViewportHeight);
            }));
        }
        void ArrangeReadingRows(){
            sourceHeight=NormalSource+Writing*Math.Max(0,PanelGrowth-NormalSource-100);
            double fold=SourceFold;
            double gap=fold<=1?(sourceHeight+6)*(1-fold)+38*fold:38*(2-fold);
            double line=Bar+gap;
            rule.Margin=new Thickness(18,line,18,0);
            output.Margin=new Thickness(5,line+4,5,10);
            if(wordTip!=null && wordTip.Visibility==Visibility.Visible)PlaceWordTip();
        }
        void DrawSource(double t){
            double fold=SourceFold;
            double preview=Math.Max(0,1-Math.Abs(fold-1));
            if(sourceMode!=1)preview=0;
            sourcePreview.Visibility=preview>0 && t>0?Visibility.Visible:Visibility.Collapsed;
            sourcePreview.Opacity=(returning?Ramp(t,.46,.94):Ramp(t,.65,1))*Ramp(preview,.55,1);
            sourcePreview.IsHitTestVisible=sourceMode==1 && live;
            centerGrid.Opacity*=1-Ramp(fold,0,.65)*Ramp(t,0,.7);
            centerGrid.IsHitTestVisible=!live || sourceMode==0;
        }
        void SetSourceMode(int mode){
            if(sourceMode==mode)return;
            HideTip();
            sourceMode=mode;
            if(mode==1){
                var text=input.Text.Trim();
                int end=Math.Min(150,text.Length);
                if(end>0 && Char.IsHighSurrogate(text[end-1]))end--;
                previewText.Text=text.Substring(0,end).Replace('\r',' ').Replace('\n',' ');
            }
            UI.Animate(this,SourceFoldProperty,SourceFold,mode,185);
        }
        void ReserveReadingSpace(){
            if(LimitExtra<=0 || (targetExtra==0 && ReadingExtra==0))return;
            double total=BaseGrowth+LimitExtra;
            double above=layout.Up?Math.Min(total,layout.SpaceAbove):Math.Max(0,total-layout.SpaceBelow);
            double top=Math.Max(restingBarY,Math.Ceiling(above+Pad));
            double bottom=Math.Max(restingBarY,Math.Ceiling(total-above+Pad));
            if(top>barY || bottom>stage.Height-barY-Bar)
                ResizeReadingStage(Math.Max(top,barY),Math.Max(bottom,stage.Height-barY-Bar));
        }
        void ResizeReadingStage(double above,double below){
            // Allocate once, before animation. No HWND resizing on scroll frames.
            barY=above;
            stage.Height=above+Bar+below;
            Height=stage.Height*zoom;
            Top=center.Y-orbY*zoom;
            Canvas.SetTop(orb,orbY-OrbDiameter/2);
            Canvas.SetTop(results,layout.Up?double.NaN:barY+Bar+Placement.Gap);
            Canvas.SetBottom(results,layout.Up?stage.Height-barY+Placement.Gap:double.NaN);
            DrawFrame((double)GetValue(ProgressProperty));
        }
        void ResetReadingSpace(bool keepStage=false){
            targetExtra=0;
            writing=false;
            BeginAnimation(WritingProperty,null);SetValue(WritingProperty,0.0);
            BeginAnimation(ReadingExtraProperty,null);
            SetValue(ReadingExtraProperty,0.0);
            input.OpacityMask=null;
            // The layered window can briefly repaint its old bitmap at a new origin.
            // Keep the transparent reserve until Fold/PlaceOrb releases it.
            if(!keepStage && HasReadingSpace && expanded && !moving)ResizeReadingStage(restingBarY,restingBarY);
        }
        double TextHeight(string text,double size,double lineHeight,double width){
            if(String.IsNullOrEmpty(text))return 0;
            if(text.Length>1200)return Double.PositiveInfinity;
            var formatted=new FormattedText(text,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
                new Typeface(input.FontFamily,input.FontStyle,input.FontWeight,input.FontStretch),
                size,input.Foreground,scale);
            formatted.MaxTextWidth=Math.Max(40,width);
            formatted.LineHeight=lineHeight;
            return formatted.Height;
        }
        void UpdateReadingLayout(TranslationPage page){
            if(!live || closed)return;
            bool paired=page!=null && parallel;
            SetSourceMode(paired?2:0);
            double width=layout.Width-44;
            double source=TextHeight(input.Text,input.FontSize,27,width)+input.Padding.Top+input.Padding.Bottom;
            double result=page==null?0:TextHeight(page.Translation,18,28,width);
            double wanted=paired?source+result+64:Math.Max(source+100,result+NormalSource+84);
            bool editing=page==null && source>NormalSource;
            if(editing!=writing){
                writing=editing;
                UI.Animate(this,WritingProperty,Writing,editing?1:0,200);
            }
            double extra=Math.Min(LimitExtra,Math.Max(0,Math.Ceiling(wanted-BaseGrowth)));
            if(extra<20)extra=0;
            if(wanted>BaseGrowth && layout.ReadingLimit>=Bar+180 && layout.ReadingLimit<Bar+BaseGrowth)
                extra=layout.ReadingLimit-Bar-BaseGrowth;
            if(Math.Abs(extra-targetExtra)<.5)return;
            targetExtra=extra;
            ReserveReadingSpace();
            UI.Animate(this,ReadingExtraProperty,ReadingExtra,extra,235);
        }
    }
}
