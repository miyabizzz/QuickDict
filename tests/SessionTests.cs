using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;

namespace QuickDict {
    sealed partial class Floating {
        static void FinishCapture(Task task){
            for(int i=0;i<200 && !task.IsCompleted;i++)Tests.Pump(20);
            Tests.Check(task.IsCompleted,"mock capture completed");
            task.GetAwaiter().GetResult();
            Tests.Pump(480);
        }
        public void CheckSessions(bool useFixed){
            try{
                prefs.FixedLookup=useFixed;
                PrepareOrb();SummonText("previous",false,true);Tests.Pump(500);
                var editor=useFixed?fixedBar:this;
                editor.LostWindowFocus();
                // Deliver the selection while the orb is still folding.
                SummonText("new selection");Tests.Pump(900);
                Tests.Check(editor.expanded && !editor.parked && !editor.live &&
                    editor.input.SelectedText=="new selection","new selection wins over parked text");
                editor.ClearSource();editor.ImportText("saved",true,false);
                editor.ShowTranslation(editor.Translated("已保存",true));Tests.Pump(380);
                var page=editor.output.Content;
                editor.LostWindowFocus();SummonShortcut();Tests.Pump(900);
                Tests.Check(editor.expanded && editor.input.Text=="saved" && editor.output.Content==page,
                    "no selection resumes the previous result");
                prefs.SelectionLookup=false;
                editor.LostWindowFocus();SummonText("ignored");Tests.Pump(900);
                Tests.Check(editor.expanded && editor.output.Content==page,"disabled selection keeps session");
                prefs.SelectionLookup=true;
                editor.LostWindowFocus();Tests.Pump(340);
                FinishCapture(CaptureText(false,delegate{
                    editor.parkedAt-=61000;
                    return null;
                },null));
                Tests.Check(editor.parked && !editor.expanded && editor.sessionTimer.IsEnabled && editor.output.Content==page,
                    "cancel during long selection preserves a hidden session");
                SummonShortcut();Tests.Pump(490);
                editor.SetPinned(true);
                FinishCapture(CaptureText(false,()=>null,null));
                Tests.Check(editor.expanded && editor.pinned && editor.output.Content==page,"cancel restores pinned editor");
                Func<Bitmap> pick=()=>new Bitmap(2,2);
                FinishCapture(CaptureText(false,pick,delegate{throw new InvalidOperationException();}));
                Tests.Check(editor.expanded && editor.output.Content==page && editor.input.Text=="saved","failed OCR keeps result");
                FinishCapture(CaptureText(false,pick,delegate{return " \r\n ";}));
                Tests.Check(editor.output.Content==page && editor.input.Text=="saved","blank OCR keeps result");
                FinishCapture(CaptureText(false,pick,delegate{return "new text";}));
                Tests.Check(editor.expanded && editor.live && editor.input.SelectedText=="new text" &&
                    editor.output.Content!=page && editor.aiJob==null && editor.translating==null,
                    "successful capture replaces the session with an unsent draft");
                using(var release=new ManualResetEventSlim()){
                    var capture=CaptureText(false,pick,delegate{release.Wait(4000);return "";});
                    try{
                        for(int i=0;i<100 && !editor.expanded;i++)Tests.Pump(20);
                        editor.LostWindowFocus();editor.parkedAt-=61000;
                        Tests.Check(editor.parked && !editor.sessionTimer.IsEnabled,"pause expiry while OCR is running");
                    }finally{release.Set();}
                    FinishCapture(capture);
                    Tests.Check(editor.sessionTimer.IsEnabled,"resume expiry after recognition");
                    SummonShortcut();Tests.Pump(480);
                    Tests.Check(editor.input.Text=="new text","slow OCR keeps previous draft");
                }
                foreach(bool close in new[]{false,true}){
                    using(var release=new ManualResetEventSlim()){
                        var capture=CaptureText(false,pick,delegate{
                            release.Wait(4000);return "obsolete";
                        });
                        try{
                            for(int i=0;i<100 && !editor.expanded;i++)Tests.Pump(20);
                            Tests.Check(editor.expanded && capturing,"OCR pending in original editor");
                            if(close)editor.Fold();else editor.input.Text="manual edit";
                        }finally{release.Set();}
                        FinishCapture(capture);
                        Tests.Check(close?!editor.expanded && !editor.parked:editor.input.Text=="manual edit",
                            "late result cannot override a user edit or close");
                    }
                }
                Tests.Check(!IsVisible && !editor.IsVisible,"no desktop windows shown");
                Console.WriteLine("SESSIONS PASS fixed="+useFixed);
            }finally{Cleanup();Close();}
        }
    }
}
