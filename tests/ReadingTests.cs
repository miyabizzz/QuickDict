using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace QuickDict {
    sealed partial class Floating {
        void CheckReadingReturn(int z,bool escape){
            double windowTop=Top,windowHeight=Height,offset=output.VerticalOffset;
            var page=output.Content;
            int mode=sourceMode;
            if(escape)TestKey(System.Windows.Input.Key.Escape);else Click(returnButton);
            Tests.Check(!live && expanded && input.Text=="" && output.Content==page && !output.IsHitTestVisible &&
                sourceMode==mode && centerGrid.Opacity==0 && openFavorites.Visibility==Visibility.Collapsed,
                "first frame keeps the scrolled result without flashing empty editor controls");
            double previous=1,lookup=0;
            for(int i=0;i<40 && returning;i++){
                Tests.Pump(12);
                Tests.Check(SheetProgress<=previous && centerGrid.Opacity>=lookup && Top==windowTop &&
                    Height==windowHeight,"monotone return without moving the native window");
                Tests.Check(Math.Max(heading.Opacity,output.Opacity)+centerGrid.Opacity>.1,"no blank frame at the handoff");
                if(centerGrid.Opacity>0)Tests.Check((PanelRise<2*Bar?heading.Opacity:output.Opacity)==0,
                    "no text underneath incoming lookup row");
                if(SheetProgress>.46){
                    Tests.Check(sourceMode==mode && output.Content==page && Math.Abs(output.VerticalOffset-offset)<1 &&
                        centerGrid.Opacity==0 && openFavorites.Visibility==Visibility.Collapsed,
                        "source stays folded until outgoing content fades");
                }else if(centerGrid.Opacity>0){
                    Tests.Check(placeholder.Text=="输入英文或中文" && Math.Abs(Canvas.GetTop(controls)+
                        textMotion.Y-barY-1)<.01,"lookup controls appear at their final position");
                }
                previous=SheetProgress;lookup=centerGrid.Opacity;
            }
            var frame=Tests.Render(stage,Width,Height,"read-back-"+z+"-"+mode);
            var pixels=new byte[frame.PixelWidth*frame.PixelHeight*4];
            frame.CopyPixels(pixels,4*frame.PixelWidth,0);
            for(int y=0;y<frame.PixelHeight;y++){
                double logical=(y+.5)/zoom;
                if(Math.Abs(logical-orbY)<=restingBarY+Bar/2+1)continue;
                for(int x=0;x<frame.PixelWidth;x++)
                    if(pixels[(y*frame.PixelWidth+x)*4+3]!=0)throw new Exception("visible pixels in reading reserve");
                Tests.Check(stage.InputHitTest(new Point(BarX+layout.Width/2,logical))==null,
                    "transparent reserve has no input target");
            }
            Tests.Check(!returning && SheetProgress==0 && output.Content==null && SourceFold==0 &&
                sourceMode==0 && sourcePreview.Visibility==Visibility.Collapsed && input.Text=="" &&
                openFavorites.Visibility==Visibility.Visible && PanelGrowth==BaseGrowth &&
                Math.Abs(Top+orbY*zoom-center.Y)<1 && !IsVisible,"clean lookup at original anchor");
        }
        public void CheckReading(int z){
            try{
                PrepareOrb();
                var screen=new Rect(-120,0,1450,850);
                var area=ContentArea(screen);
                double y=z==100?area.Bottom-52:z==150?area.Top+54:area.Height*.49;
                center=new Point(275,y*zoom);
                SetStage(Placement.For(area,new Point(center.X/zoom,y),prefs.LookupWidth));
                OpenBar();Tests.Pump(400);
                input.Text="The sky is blue.";
                Morph(true);ShowTranslation(Translated("天空是蓝色的。",true));
                Tests.Pump(450);DemoPreview("read-short-"+z);
                Tests.Check(PanelGrowth==BaseGrowth && sourceMode==0 && !HasReadingSpace,"short unchanged");
                string a="新增查词历史和剪贴板建议，支持按 Tab 直接填入并全选。";
                string b="新增双语例句、音节点读、词汇等级、近反义词及连续查词返回。";
                string c="Added lookup history and clipboard suggestions. Press Tab to fill the search box and select all the text.";
                string d="Explore bilingual examples, syllable pronunciation, vocabulary levels, synonyms and antonyms.";
                var original=String.Join("\n",Enumerable.Repeat(a+"\n"+b,7));
                var translation=String.Join("\n",Enumerable.Repeat(c+"\n"+d,7));
                input.Text=original;input.Select(0,0);
                Tests.Pump(380);DemoPreview("read-edit-"+z);
                Tests.Check(sourceHeight>NormalSource+30 && output.ActualHeight>=60,"editor uses extra height");
                ShowTranslation(Translated(translation,false));
                Tests.Pump(400);DemoPreview("read-long-"+z);Tests.Pump(70);
                double top=Top+PanelTop*zoom,full=(PanelGrowth+Bar)*zoom;
                Console.WriteLine("zoom="+z+" top="+top+" height="+full+" base="+BaseGrowth+" source="+sourceHeight);
                Tests.Check(top>=screen.Top-.1 && top+full<=screen.Bottom+.1 && full<=screen.Height*.65+1 && full>=(screen.Height*.65-2),"screen bounds");
                Tests.Check(Math.Abs(Top+orbY*zoom-center.Y)<1 && output.Tools!=null,"anchor");
                double before=output.ActualHeight;
                output.ScrollToVerticalOffset(140);
                Tests.Pump(300);DemoPreview("read-moving-"+z);Tests.Pump(320);DemoPreview("read-folded-"+z);
                Tests.Check(sourceMode==1 && sourcePreview.Visibility==Visibility.Visible && output.ActualHeight>before+60,"scroll collapse");
                Click(sourcePreview);Tests.Pump(300);DemoPreview("read-open-"+z);
                Tests.Check(sourceMode==0 && input.Text==original && output.VerticalOffset>0,"tap to reopen");
                Click(Tests.FindButton(output.Tools,"双语对照"));Tests.Pump(350);
                DemoPreview("read-parallel-"+z);
                Tests.Check(sourceMode==2 && centerGrid.Opacity<.01 && !centerGrid.IsHitTestVisible && output.ActualHeight>before+95,"parallel hides source");
                var pos=output.Tools.TranslatePoint(new Point(),controls);
                output.ScrollToVerticalOffset(140);
                Tests.Pump(200);DemoPreview("read-scrolled-"+z);
                Tests.Check(output.VerticalOffset>0 && pos==output.Tools.TranslatePoint(new Point(),controls),"toolbar pinned");
                Click(Tests.FindButton(output.Tools,"只看译文"));Tests.Pump(300);
                Tests.Check(sourceMode==0 && input.Text==original && !parallel,"source restored");
                Click(Tests.FindButton(output.Tools,"双语对照"));
                ShowTranslation(ManualActions());Tests.Pump(320);
                Tests.Check(sourceMode==0 && !parallel && input.Text==original,"restore source after cancellation");
                ShowTranslation(Translated(translation,false));Tests.Pump(410);DemoPreview("read-again-"+z);
                output.ScrollToVerticalOffset(140);Tests.Pump(100);DemoPreview("read-down-"+z);Tests.Pump(300);
                Tests.Check(sourceMode==1 && output.VerticalOffset>0 && HasAction(output.Tools,"双语对照"),"folded reading before back");
                CheckReadingReturn(z,false);
                input.Text=original;Morph(true);ShowTranslation(Translated(translation,false));Tests.Pump(450);
                Click(Tests.FindButton(output.Tools,"双语对照"));Tests.Pump(360);
                CheckReadingReturn(z,true);
                Fold();Tests.Pump(360);
                Tests.Check(!HasReadingSpace,"release reading reserve once folded");
                Console.WriteLine("READ PASS "+z);
            }finally{Cleanup();Close();}
        }
    }
}
