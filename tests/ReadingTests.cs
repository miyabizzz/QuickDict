using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace QuickDict {
    sealed partial class Floating {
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
                ReturnToLookup();Tests.Pump(430);Tests.Render(stage,Width,Height,"read-return-"+z);
                Tests.Check(!live && !HasReadingSpace && !IsVisible && Math.Abs(Top+orbY*zoom-center.Y)<1,"restored");
                Console.WriteLine("READ PASS "+z);
            }finally{Cleanup();Close();}
        }
    }
}
