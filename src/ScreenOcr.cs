using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Globalization;
using Forms=System.Windows.Forms;

namespace QuickDict {
    sealed partial class Floating {
        readonly DispatcherTimer holdOcr=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(560)};
        bool OrbOcrEnabled {get{return prefs.OcrEnabled && prefs.OcrHold;}}
        bool capturing,pickingArea;
        CancellationTokenSource captureCancel;
        // Hide both HWNDs before freezing the desktop. Stage opacity alone leaves
        // the native glass backdrop visible and the pin timer can raise it again.
        async Task<Bitmap> PickOcrArea(int ticket,CancellationToken token,Func<Bitmap> pick){
            bool restore=IsVisible;
            pickingArea=true;
            try{
                StopLighting();
                if(restore)Hide();
                UpdateGlass();
                await Task.Delay(55,token);
                if(ticket!=shortcutEpoch || closed || !prefs.OcrEnabled)return null;
                return pick();
            }finally{
                pickingArea=false;
                if(!closed && restore && prefs.ShowOrb){
                    Show(); // ShowActivated is false. IsVisibleChanged restores pinning and glass.
                    StartLighting();
                    if(backdrop==null)InitializeGlass();
                }else if(!closed)SyncOrb();
            }
        }
        internal async void StartOcr(bool fromOrb){
            await CaptureText(fromOrb,CaptureSheet.Pick,ScreenOcr.Read);
        }
        async Task CaptureText(bool fromOrb,Func<Bitmap> pick,Func<Bitmap,bool,CancellationToken,string> read){
            if(capturing || closed || pointerDown || !prefs.OcrEnabled || (fromOrb && !OrbOcrEnabled) || Packs.Busy)return;
            capturing=true;
            int ticket=++shortcutEpoch;
            var source=captureCancel=new CancellationTokenSource();
            try{
                var active=expanded?this:fixedBar!=null && fixedBar.expanded?fixedBar:null;
                if(active!=null)active.ParkAndFold();
                // Pause expiry during both selection and recognition.
                var saved=ParkedEditor;
                if(saved!=null)saved.sessionTimer.Stop();
                for(int i=0;moving && i<45;i++)await Task.Delay(16,source.Token);
                if(closed || ticket!=shortcutEpoch || moving)return;
                var crop=await PickOcrArea(ticket,source.Token,pick);
                if(crop==null){
                    if(saved!=null && saved==active && saved.parked && !closed && ticket==shortcutEpoch)
                        SummonText(null,fromOrb,true);
                    return;
                }
                using(crop){
                    if(closed || ticket!=shortcutEpoch || !prefs.OcrEnabled || Packs.Busy)return;
                    SummonText(null,fromOrb,true);
                    var target=fixedBar!=null && fixedBar.expanded?fixedBar:this;
                    if(!target.expanded || (target!=saved && target.input.Text.Length!=0))return;
                    int before=target.generation;
                    target.Status("正在识别…");
                    bool enhanced=prefs.OcrEnhanced && Packs.Ocr;
                    string text;
                    try{
                        text=await Task.Run(()=>read(crop,enhanced,source.Token));
                    }catch(Exception ex){
                        if(!target.closed && target.expanded && before==target.generation && ticket==shortcutEpoch && !source.IsCancellationRequested)
                            target.Status(ex is NotSupportedException?"缺少 Windows 语言包，可改用 RapidOCR":enhanced?"RapidOCR 识别失败，请检查组件":"Windows OCR 识别失败，可改用 RapidOCR");
                        return;
                    }
                    if(target.closed || !target.expanded || before!=target.generation ||
                        ticket!=shortcutEpoch || !prefs.OcrEnabled || source.IsCancellationRequested)return;
                    bool truncated=text!=null && text.Length>target.input.MaxLength;
                    if(truncated){
                        int limit=target.input.MaxLength;
                        if(char.IsHighSurrogate(text[limit-1]))--limit;
                        text=text.Substring(0,limit).TrimEnd();
                    }
                    if(String.IsNullOrWhiteSpace(text)){target.Status("未识别到文字");return;}
                    if(target.live)target.ReturnToLookup();
                    target.ImportText(text,true,false);
                    target.Status(truncated?"内容过长，已截取前 12000 个字符":"");
                }
            }catch(OperationCanceledException){}
            catch(Exception){
                if(!closed && ticket==shortcutEpoch){
                    SummonText(null,fromOrb,true);
                    (fixedBar!=null && fixedBar.expanded?fixedBar:this).Status("无法截取该区域");
                }
            }finally{
                source.Dispose();captureCancel=null;capturing=false;
                var saved=ParkedEditor;
                if(!closed && saved!=null)saved.StartSessionTimer();
            }
        }
    }

    // Freeze once on the virtual desktop, then select in physical pixels throughout.
    sealed partial class CaptureSheet : Forms.Form {
        [DllImport("user32.dll")]static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")]static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")]static extern IntPtr GetMessageExtraInfo();
        // Windows promotes the primary touch contact to mouse messages. The
        // signature and touch bit distinguish a finger from a mouse or pen.
        internal static bool FromTouch(long extra){
            return (extra & 0xFFFFFF80L)==0xFF515780L;
        }
        readonly Bitmap frame;
        readonly Rectangle hint;
        readonly Rectangle cancel;
        Bitmap pill,hoverPill;
        bool cancelPressed,hover,touchPending;
        Point anchor;
        Rectangle area;
        bool drawing;
        CaptureSheet(Bitmap pixels,Rectangle bounds,Rectangle placement){
            frame=pixels;
            hint=placement;
            cancel=CaptureHint.CancelBounds(hint);
            pill=CaptureHint.Render(hint.Size,false);
            AutoScaleMode=Forms.AutoScaleMode.None;
            FormBorderStyle=Forms.FormBorderStyle.None;StartPosition=Forms.FormStartPosition.Manual;
            ShowInTaskbar=false;TopMost=true;DoubleBuffered=true;Cursor=Forms.Cursors.Cross;
            Bounds=bounds;
            Shown+=delegate{Bounds=bounds;Activate();};
            KeyDown+=delegate(object sender,Forms.KeyEventArgs e){
                if(e.KeyCode==Forms.Keys.Escape){e.Handled=true;DialogResult=Forms.DialogResult.Cancel;}
            };
            Deactivate+=delegate{if(Visible)Close();};
            MouseDown+=delegate(object sender,Forms.MouseEventArgs e){
                if(e.Button!=Forms.MouseButtons.Left){DialogResult=Forms.DialogResult.Cancel;return;}
                BeginGesture(e.Location,FromTouch(GetMessageExtraInfo().ToInt64()));
                Capture=true;
            };
            MouseMove+=delegate(object sender,Forms.MouseEventArgs e){
                MoveGesture(e.Location);
            };
            MouseUp+=delegate(object sender,Forms.MouseEventArgs e){
                if(e.Button!=Forms.MouseButtons.Left)return;
                var result=EndGesture(e.Location);
                Capture=false;
                if(result!=Forms.DialogResult.None)DialogResult=result;
            };
        }
        void SetHover(bool hot){
            if(hover==hot)return;
            hover=hot;
            Cursor=hot?Forms.Cursors.Hand:Forms.Cursors.Cross;
            Invalidate(hint);
        }
        void BeginGesture(Point point,bool touch){
            cancelPressed=cancel.Contains(point);
            touchPending=touch;
            drawing=!cancelPressed && !touchPending;
            anchor=point;
            area=Rectangle.Empty;
            SetHover(cancelPressed);
            Invalidate(hint);
        }
        void MoveGesture(Point point){
            if(touchPending){
                int tolerance=Math.Max(4,hint.Height/6);
                if(Math.Abs(point.X-anchor.X)<=tolerance && Math.Abs(point.Y-anchor.Y)<=tolerance)return;
                touchPending=false;
                drawing=!cancelPressed;
            }
            if(drawing)SelectArea(point);
            else SetHover(cancel.Contains(point));
        }
        Forms.DialogResult EndGesture(Point point){
            // A quick swipe can reach MouseUp without an intermediate MouseMove.
            if(touchPending){
                MoveGesture(point);
                if(touchPending){
                    touchPending=cancelPressed=false;
                    return Forms.DialogResult.Cancel;
                }
            }
            if(cancelPressed){
                cancelPressed=false;
                return cancel.Contains(point)?Forms.DialogResult.Cancel:Forms.DialogResult.None;
            }
            if(!drawing)return Forms.DialogResult.None;
            SelectArea(point);
            drawing=false;
            if(area.Width>=4 && area.Height>=4)return Forms.DialogResult.OK;
            area=Rectangle.Empty;
            SetHover(cancel.Contains(point));
            Invalidate();
            return Forms.DialogResult.None;
        }
        protected override void Dispose(bool disposing){
            if(disposing){
                if(pill!=null){pill.Dispose();pill=null;}
                if(hoverPill!=null){hoverPill.Dispose();hoverPill=null;}
            }
            base.Dispose(disposing);
        }
        void SelectArea(Point point){
            area=Rectangle.Intersect(ClientRectangle,Rectangle.FromLTRB(Math.Min(anchor.X,point.X),Math.Min(anchor.Y,point.Y),
                Math.Max(anchor.X,point.X),Math.Max(anchor.Y,point.Y)));
            Invalidate();
        }
        protected override void OnPaint(Forms.PaintEventArgs e){
            var g=e.Graphics;
            g.DrawImageUnscaled(frame,0,0);
            using(var shade=new SolidBrush(Color.FromArgb(108,0,0,0))){
                g.ExcludeClip(area);g.FillRectangle(shade,ClientRectangle);g.ResetClip();
                if(drawing){
                    using(var pen=new Pen(Color.FromArgb(81,169,255),2))g.DrawRectangle(pen,area);
                }else{
                    if(hover && hoverPill==null)hoverPill=CaptureHint.Render(hint.Size,true);
                    g.DrawImageUnscaled(hover?hoverPill:pill,hint.Location);
                }
            }
        }
        internal static Bitmap Pick(){
            IntPtr old=IntPtr.Zero;
            try{
                try{old=SetThreadDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){}
                var screen=new Rectangle(GetSystemMetrics(76),GetSystemMetrics(77),GetSystemMetrics(78),GetSystemMetrics(79));
                using(var pixels=new Bitmap(screen.Width,screen.Height,PixelFormat.Format32bppArgb)){
                    using(var g=Graphics.FromImage(pixels))g.CopyFromScreen(screen.Location,Point.Empty,screen.Size);
                    var cursor=Forms.Cursor.Position;
                    var work=Forms.Screen.FromPoint(cursor).WorkingArea;
                    using(var sheet=new CaptureSheet(pixels,screen,CaptureHint.Bounds(work,screen,CaptureHint.Scale(cursor)))){
                        if(sheet.ShowDialog()!=Forms.DialogResult.OK)return null;
                        return pixels.Clone(sheet.area,PixelFormat.Format32bppArgb);
                    }
                }
            }finally{if(old!=IntPtr.Zero)SetThreadDpiAwarenessContext(old);}
        }
    }

    static class ScreenOcr {
        internal static string Read(Bitmap crop,bool enhanced,CancellationToken token){
            token.ThrowIfCancellationRequested();
            string text=enhanced?Enhanced(crop,token):SystemRead(crop,token);
            text=Regex.Replace(text.Trim(),@"\s+"," ");
            return Regex.Replace(text,@"(?<=[\u3400-\u9fff]) (?=[\u3400-\u9fff，。？！])|(?<=[，。？！]) (?=[\u3400-\u9fff])","");
        }
        static byte[] Pixels(Bitmap image){
            var rect=new Rectangle(0,0,image.Width,image.Height);
            var data=image.LockBits(rect,ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            try{
                byte[] bytes=new byte[checked(rect.Width*rect.Height*4)];
                for(int i=0;i<rect.Height;i++)Marshal.Copy(IntPtr.Add(data.Scan0,i*data.Stride),bytes,i*rect.Width*4,rect.Width*4);
                return bytes;
            }finally{image.UnlockBits(data);}
        }
        static string Enhanced(Bitmap crop,CancellationToken token){
            string dir=Path.Combine(Packs.Root,"ocr");
            if(crop.Width*(long)crop.Height>32000000)throw new InvalidDataException();
            using(var proc=Process.Start(new ProcessStartInfo(Path.Combine(dir,"ocr.exe")){
                UseShellExecute=false,WorkingDirectory=dir,CreateNoWindow=true,RedirectStandardInput=true,
                RedirectStandardOutput=true,StandardOutputEncoding=Encoding.UTF8
            }))
            using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(token)){
                timeout.CancelAfter(30000);
                using(timeout.Token.Register(()=>{try{proc.Kill();proc.WaitForExit(500);}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}})){
                    using(var output=new BinaryWriter(proc.StandardInput.BaseStream)){
                        output.Write(crop.Width);output.Write(crop.Height);output.Write(Pixels(crop));
                    }
                    string result=proc.StandardOutput.ReadToEnd();
                    proc.WaitForExit();
                    timeout.Token.ThrowIfCancellationRequested();
                    if(proc.ExitCode!=0)throw new IOException();
                    return result;
                }
            }
        }
        static string SystemRead(Bitmap crop,CancellationToken token){
            var en=OcrEngine.TryCreateFromLanguage(new Language("en-US"));
            var zh=OcrEngine.TryCreateFromLanguage(new Language("zh-Hans-CN"));
            if(en==null && zh==null)throw new NotSupportedException();
            double scale=Math.Min(2.0,(OcrEngine.MaxImageDimension-32.0)/Math.Max(crop.Width,crop.Height));
            int w=Math.Max(1,(int)(crop.Width*scale)),h=Math.Max(1,(int)(crop.Height*scale));
            using(var resized=new Bitmap(w+32,h+32,PixelFormat.Format32bppArgb))
            using(var stream=new Windows.Storage.Streams.DataWriter()){
                using(var g=Graphics.FromImage(resized)){
                    g.Clear(crop.GetPixel(0,0));g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                    g.DrawImage(crop,16,16,w,h);
                }
                stream.WriteBytes(Pixels(resized));
                using(var bitmap=SoftwareBitmap.CreateCopyFromBuffer(stream.DetachBuffer(),BitmapPixelFormat.Bgra8,w+32,h+32,BitmapAlphaMode.Ignore)){
                    string chinese=zh==null?"":Recognize(zh,bitmap,token);
                    if(en==null || Regex.IsMatch(chinese,@"[\u3400-\u9fff]"))return chinese;
                    var english=Recognize(en,bitmap,token);
                    return english.Length>0?english:chinese;
                }
            }
        }
        static string Recognize(OcrEngine engine,SoftwareBitmap bitmap,CancellationToken token){
            token.ThrowIfCancellationRequested();
            var read=engine.RecognizeAsync(bitmap);
            var ready=new TaskCompletionSource<bool>();
            read.Completed=(operation,state)=>ready.TrySetResult(true);
            if(!ready.Task.Wait(TimeSpan.FromSeconds(12))){read.Cancel();throw new TimeoutException();}
            token.ThrowIfCancellationRequested();
            return String.Join(" ",read.GetResults().Lines.Select(line=>line.Text));
        }
    }
}
