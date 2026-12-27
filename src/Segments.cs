using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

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
        Grid BusyResult(string message){
            var line=UI.Columns(-1,72);line.Margin=new Thickness(14,5,6,0);
            UI.Add(line,UI.Text(message,14,UI.Muted));
            UI.Add(line,SmallAction("取消",delegate{
                ++generation;CancelTranslation();ResetAi();Status("");
                ShowTranslation(ManualActions());
            }),1);
            return line;
        }
        async Task<string> RunParts(string source,string direction,bool ai,bool hy,bool retry,CancellationToken token){
            var parts=Segments.Split(source);
            var results=new List<string>();
            var seen=new Dictionary<string,string>();
            bool chinese=direction=="en_zh";
            TextBlock progress=null;
            if(parts.Length>1){
                var line=BusyResult("");
                progress=(TextBlock)line.Children[0];
                ShowTranslation(line);
            }
            for(int i=0;i<parts.Length;i++){
                token.ThrowIfCancellationRequested();
                string part=parts[i],answer;
                if(progress!=null)progress.Text=(ai?"在线":"离线")+"翻译中  "+(i+1)+" / "+parts.Length;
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
                results.Add(answer.Replace("\r","").Replace("\n"," "));
            }
            token.ThrowIfCancellationRequested();
            return String.Join("\n",results);
        }
    }
}
