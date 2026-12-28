using System;
using System.Drawing;
using System.Drawing.Imaging;
using Forms=System.Windows.Forms;

namespace QuickDict {
    sealed partial class CaptureSheet {
        internal static void CheckHintBounds(){
            Tests.Check(FromTouch(0xff515780) && FromTouch(unchecked((int)0xff5157d3)) &&
                !FromTouch(0xff515712) && !FromTouch(0),"finger, pen and mouse messages");
            var desktop=new Rectangle(-1600,-200,3520,1280);
            foreach(var work in new[]{new Rectangle(-1600,-200,1600,852),new Rectangle(48,0,1872,1080),new Rectangle(0,48,1920,1032)})
                foreach(double scale in new[]{1,1.25,1.5,2}){
                    var hint=CaptureHint.Bounds(work,desktop,scale);
                    var close=CaptureHint.CancelBounds(hint);
                    Tests.Check(close.Height>=48*scale && close.Width>=48*scale && hint.Contains(close),"touch target");
                    hint.Offset(desktop.Location);
                    Tests.Check(work.Contains(hint) && Math.Abs(hint.Left+hint.Width*.5-work.Left-work.Width*.5)<=.5 &&
                        Math.Abs(work.Bottom-hint.Bottom-22*scale)<=.5,"taskbar and secondary monitor placement");
                }
        }
        internal static void CheckHint(int theme){
            var desktop=new Rectangle(0,0,780,300);
            var work=new Rectangle(0,0,780,250);
            using(var frame=new Bitmap(desktop.Width,desktop.Height))
            using(var preview=new Bitmap(desktop.Width,desktop.Height))
            using(var g=Graphics.FromImage(preview)){
                using(var bg=Graphics.FromImage(frame)){
                    bg.Clear(Color.FromArgb(156,161,184));
                    bg.FillRectangle(Brushes.LightGray,0,work.Bottom,work.Width,50);
                }
                foreach(double scale in new[]{1,1.25,1.5,2}){
                    var hint=CaptureHint.Bounds(work,desktop,scale);
                    using(var sheet=new CaptureSheet(frame,desktop,hint)){
                        Tests.Check(!sheet.Visible && !sheet.IsHandleCreated,"no foreground window");
                        sheet.OnPaint(new Forms.PaintEventArgs(g,desktop));
                        preview.Save(".cache/hint-"+theme+"-"+(int)(scale*100)+".png",ImageFormat.Png);
                        Tests.Check(sheet.pill.GetPixel(0,0).A==0 && sheet.pill.GetPixel(20,20).A>240,"rounded pill");
                        var cancel=sheet.cancel;
                        var center=new Point(cancel.Left+cancel.Width/2,cancel.Top+cancel.Height/2);
                        sheet.BeginGesture(center,true);
                        Tests.Check(!sheet.drawing && sheet.EndGesture(new Point(center.X+12,center.Y+10))==Forms.DialogResult.Cancel &&
                            sheet.area==Rectangle.Empty,"touch drift cancels without capture");
                        sheet.BeginGesture(center,true);
                        Tests.Check(sheet.EndGesture(new Point(80,80))==Forms.DialogResult.None && sheet.area==Rectangle.Empty,"drag off aborts cancel");
                        sheet.BeginGesture(center,false);
                        Tests.Check(sheet.EndGesture(center)==Forms.DialogResult.Cancel,"mouse close target");
                        var tap=new Point(125,95);
                        sheet.BeginGesture(tap,true);
                        sheet.MoveGesture(new Point(tap.X+6,tap.Y-5));
                        Tests.Check(!sheet.drawing && sheet.EndGesture(new Point(131,100))==Forms.DialogResult.Cancel &&
                            sheet.area==Rectangle.Empty,"tap anywhere cancels despite small touch jitter");
                        sheet.BeginGesture(tap,false);
                        Tests.Check(sheet.EndGesture(tap)==Forms.DialogResult.None,"ordinary mouse click is unchanged");
                        sheet.BeginGesture(tap,true);
                        sheet.MoveGesture(new Point(80,50));
                        Tests.Check(sheet.drawing && sheet.EndGesture(new Point(78,47))==Forms.DialogResult.OK &&
                            sheet.area==Rectangle.FromLTRB(78,47,125,95),"touch drag uses original anchor");
                        sheet.BeginGesture(tap,true);
                        Tests.Check(sheet.EndGesture(new Point(220,180))==Forms.DialogResult.OK,"fast touch drag");
                        sheet.BeginGesture(tap,true);
                        sheet.MoveGesture(new Point(240,110));
                        Tests.Check(sheet.EndGesture(tap)==Forms.DialogResult.None,"returning drag is not a tap");
                        sheet.BeginGesture(new Point(80,40),false);
                        Tests.Check(sheet.EndGesture(center)==Forms.DialogResult.OK && sheet.area==Rectangle.FromLTRB(80,40,center.X,center.Y),"drawing across the button");
                        sheet.OnKeyDown(new Forms.KeyEventArgs(Forms.Keys.Escape));
                        Tests.Check(sheet.DialogResult==Forms.DialogResult.Cancel && !sheet.Visible,"Escape");
                    }
                }
            }
            Console.WriteLine("HINT PASS "+theme);
        }
    }
}
