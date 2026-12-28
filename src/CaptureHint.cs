using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using W=System.Windows;

namespace QuickDict {
    // CaptureSheet uses physical pixels. Lay out the hint in DIPs on the monitor
    // where capture starts, then cache it as an image for the WinForms overlay.
    static class CaptureHint {
        const int Width=278,Height=60,Gap=22;
        [DllImport("user32.dll")]static extern IntPtr MonitorFromPoint(Point point,uint flags);
        [DllImport("shcore.dll")]static extern int GetDpiForMonitor(IntPtr monitor,int kind,out uint x,out uint y);

        internal static double Scale(Point cursor){
            try{
                uint x,y;
                if(GetDpiForMonitor(MonitorFromPoint(cursor,2),0,out x,out y)==0 && x>0)return x/96.0;
            }catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
            return 1;
        }
        internal static Rectangle Bounds(Rectangle work,Rectangle desktop,double scale){
            scale=Math.Min(scale,Math.Min(work.Width/(Width+24.0),work.Height/(Height+2.0*Gap)));
            int w=(int)Math.Round(Width*scale),h=(int)Math.Round(Height*scale);
            return new Rectangle(work.Left-desktop.Left+(work.Width-w)/2,
                work.Bottom-desktop.Top-h-(int)Math.Round(Gap*scale),w,h);
        }
        internal static Rectangle CancelBounds(Rectangle hint){
            // The whole 60-DIP end cap accepts a tap, including the padding.
            return new Rectangle(hint.Right-hint.Height,hint.Top,hint.Height,hint.Height);
        }
        internal static Bitmap Render(Size size,bool hot){
            var row=UI.Columns(50,83,40,45,60);
            var icon=UI.Icon("M3 8 V5 Q3 3 5 3 H8 M16 3 H19 Q21 3 21 5 V8 M21 16 V19 Q21 21 19 21 H16 M8 21 H5 Q3 21 3 19 V16 M8 8 H16 M12 8 V16",21,UI.Ink,1.8);
            icon.Margin=new W.Thickness(9,0,0,0);
            UI.Add(row,icon);
            UI.Add(row,UI.Text("框选翻译",16,UI.Ink,true),1);
            var key=UI.Text("Esc",13,UI.Ink,true);
            key.HorizontalAlignment=W.HorizontalAlignment.Center;
            var cap=UI.Box(UI.Base,7,key,true);
            cap.Width=38;cap.Height=26;
            UI.Add(row,cap,2);
            var action=UI.Text("取消",14,UI.Muted);
            action.Margin=new W.Thickness(7,0,0,0);
            UI.Add(row,action,3);
            var close=UI.Box(hot?UI.Selected:UI.Hover,21,UI.Icon(UI.Close,21,UI.Ink,2));
            close.Width=close.Height=42;
            UI.Add(row,close,4);
            var pill=UI.Box(UI.Paper,Height/2,row,true);
            pill.Width=Width;pill.Height=Height;
            // The outline is inset. Fit the row inside it without moving the close target.
            row.Margin=new W.Thickness(-1);
            pill.Measure(new W.Size(Width,Height));
            pill.Arrange(new W.Rect(0,0,Width,Height));
            pill.UpdateLayout();
            var pixels=new RenderTargetBitmap(size.Width,size.Height,96.0*size.Width/Width,96.0*size.Height/Height,
                System.Windows.Media.PixelFormats.Pbgra32);
            pixels.Render(pill);
            var bitmap=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
            try{
                var bits=bitmap.LockBits(new Rectangle(Point.Empty,size),ImageLockMode.WriteOnly,bitmap.PixelFormat);
                try{pixels.CopyPixels(W.Int32Rect.Empty,bits.Scan0,bits.Stride*size.Height,bits.Stride);}
                finally{bitmap.UnlockBits(bits);}
                return bitmap;
            }catch{bitmap.Dispose();throw;}
        }
    }
}
