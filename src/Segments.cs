using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace QuickDict {
    static class Segments {
        public static string[] Split(string text){
            var result=new List<string>();
            foreach(string line in Regex.Split(text,@"\r\n?|\n")){
                string part=line.Trim();
                while(part.Length>320){
                    int cut=part.LastIndexOfAny("。！？!?；;".ToCharArray(),319);
                    int period=part.LastIndexOf(". ",319,StringComparison.Ordinal);
                    cut=Math.Max(cut,period);
                    if(cut<100)cut=part.LastIndexOfAny(" ，,、".ToCharArray(),319);
                    if(cut<100)cut=319;
                    if(Char.IsHighSurrogate(part[cut]))cut--;
                    result.Add(part.Substring(0,cut+1).TrimEnd());
                    part=part.Substring(cut+1).TrimStart();
                }
                if(part.Length!=0)result.Add(part);
            }
            return result.ToArray();
        }
    }

    sealed partial class Floating {
        CancellationTokenSource waitingFor;
        Action finishWait;
        void EndTranslationWait(CancellationTokenSource job) {
            if(job==null || job!=waitingFor)return;
            waitingFor=null;
            finishWait();
            finishWait=null;
        }
        // Keep the scrolling document intact. Only the retry slot changes during a request.
        Action<int,int> BeginTranslationWait(TranslationPage previous,bool chinese,bool ai,CancellationTokenSource job) {
            EndTranslationWait(waitingFor);
            var page=previous??BuildTranslationPage(chinese,ai,false);
            var label=ai?page.OnlineLabel:page.OfflineLabel;
            string original=label==null?null:label.Text;
            var tools=page.Tools;
            var turn=new RotateTransform();
            var icon=new Grid {Width=20,Height=20};
            icon.Children.Add(new System.Windows.Shapes.Ellipse {Stroke=UI.Ink,Opacity=.18,StrokeThickness=1.7});
            icon.Children.Add(new System.Windows.Shapes.Ellipse {
                Stroke=UI.Ink,StrokeThickness=1.7,StrokeDashArray=new DoubleCollection {21,20},
                StrokeDashCap=PenLineCap.Round,RenderTransform=turn,RenderTransformOrigin=new Point(.5,.5)});
            icon.Children.Add(new Border {Background=UI.Ink,Width=7,Height=7,CornerRadius=new CornerRadius(1.5)});
            var stop=UI.Button(icon,delegate {
                if(job!=waitingFor)return;
                ++generation;
                Status("");
                if(ai)CancelAi();else CancelTranslation();
                if(previous==null){ResetAi();ShowTranslation(ManualActions());}
            },"取消翻译");
            System.Windows.Automation.AutomationProperties.SetHelpText(stop,ai?"取消在线翻译":"取消离线翻译");
            stop.Clip=new EllipseGeometry(new Point(22,22),22,22);
            int slot=page.Retry==null?tools.Children.Count:tools.Children.IndexOf(page.Retry);
            if(page.Retry!=null)tools.Children.RemoveAt(slot);
            Grid.SetColumn(stop,RetryColumn);
            tools.Children.Insert(slot,stop);
            if(SystemParameters.ClientAreaAnimation)
                turn.BeginAnimation(RotateTransform.AngleProperty,new DoubleAnimation(0,360,TimeSpan.FromMilliseconds(900)){
                    RepeatBehavior=RepeatBehavior.Forever});
            waitingFor=job;
            finishWait=delegate {
                turn.BeginAnimation(RotateTransform.AngleProperty,null);
                tools.Children.Remove(stop);
                if(page.Retry!=null)tools.Children.Insert(slot,page.Retry);
                if(label!=null)label.Text=original;
            };
            if(previous==null)ShowTranslation(page);
            return (index,count)=>{
                if(job!=waitingFor || label==null)return;
                label.Text=count<100?index+"/"+count:((index-1)*100/count)+"%";
            };
        }
        async Task<string> RunParts(string source,string direction,bool ai,bool hy,bool retry,CancellationToken token,Action<int,int> report=null){
            var parts=Segments.Split(source);
            var results=new List<string>();
            var seen=new Dictionary<string,string>();
            bool chinese=direction=="en_zh";
            for(int i=0;i<parts.Length;i++){
                token.ThrowIfCancellationRequested();
                string part=parts[i],answer;
                if(parts.Length>1 && report!=null)report(i+1,parts.Length);
                if(!seen.TryGetValue(part,out answer)){
                    if(ai){
                        if(!prefs.AiEnabled)throw new OperationCanceledException();
                        string key=AiKey(part,chinese);
                        answer=retry?null:prefs.AiResults.Get(key);
                        if(answer==null){
                            answer=await aiClient.Translate(prefs.Ai,part,chinese,token);
                            token.ThrowIfCancellationRequested();
                            prefs.AiResults.Put(key,answer);
                        }
                    }else if(hy){
                        answer=retry?null:prefs.HyResults.Get(part);
                        if(answer==null){
                            answer=await prefs.Hy.Translate(part,direction,token);
                            token.ThrowIfCancellationRequested();
                            prefs.HyResults.Put(part,answer);
                        }
                    }else answer=await translator.Translate(part,direction,token,retry);
                    seen[part]=answer;
                }
                if(parts.Length>1 && answer.Length==0)answer=part;
                results.Add(answer.Replace("\r","").Replace("\n"," "));
            }
            token.ThrowIfCancellationRequested();
            return String.Join("\n",results);
        }
    }
}
