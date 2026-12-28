using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace QuickDict {
    sealed class RecentWords {
        internal static readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"QuickDict");
        internal static readonly RecentWords Default=new RecentWords(Path.Combine(Folder,"recent.txt"));
        readonly string path;
        internal RecentWords(string file){path=file;}
        internal List<string> Items(){
            try{return File.ReadLines(path).Where(FavoriteWords.IsWord).Distinct(StringComparer.OrdinalIgnoreCase).Take(50).ToList();}
            catch(IOException){}catch(UnauthorizedAccessException){}
            return new List<string>();
        }
        internal void Record(string word,bool remove=false){
            if(!FavoriteWords.IsWord(word) && word!=null)return;
            var rows=Items();
            if(word==null)rows.Clear();
            else{
                rows.RemoveAll(s=>String.Equals(s,word,StringComparison.OrdinalIgnoreCase));
                if(!remove)rows.Insert(0,word);
            }
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                if(rows.Count==0) File.Delete(path);
                else File.WriteAllLines(path,rows.Take(50));
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        internal static string Preview(string text){
            if(String.IsNullOrWhiteSpace(text) || text.Length>Floating.MaxSourceLength)return null;
            text=text.Trim();
            if(!Regex.IsMatch(text,@"[A-Za-z\u3400-\u9fff]") ||
               Regex.IsMatch(text,@"(?i)[\x00-\x08\x0b\x0c\x0e-\x1f@]|://|[A-Z]:\\|密码|密钥|验证码|口令|账号|银行卡|password|passwd|bearer|token|api[\s_-]?key|private key|sk-|(?:\d[\s-]?){6}|[a-z\d_+/=-]{28}"))return null;
            if(!Regex.IsMatch(text,@"\s") && Regex.IsMatch(text,@"[\d!#$%^&*+=]"))return null;
            return text;
        }
    }

    sealed partial class Floating {
        [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
        uint lastClip;
        string clipSuggestion;
        int homeTicket;
        Entry currentWord;
        readonly Stack<Entry> trail=new Stack<Entry>();
        RecentWords recent=RecentWords.Default;
        string ReadPreview(){
            if(!prefs.ClipboardPreview)return null;
            var owner=orbWindow??this;
            try{
                uint seq=GetClipboardSequenceNumber();
                if(seq==owner.lastClip || !Clipboard.ContainsText())return null;
                var text=RecentWords.Preview(Clipboard.GetText());
                if(seq!=GetClipboardSequenceNumber())return null;
                owner.lastClip=seq;
                return text;
            }catch(ExternalException){return null;}
        }
        internal static Button SmallAction(string text,Action action){
            var label=UI.Text(text,14,UI.Ink,true);
            label.Margin=new Thickness(11,0,11,0);
            label.HorizontalAlignment=HorizontalAlignment.Center;
            var b=UI.Button(label,action,text,36,UI.Base,11);
            b.HorizontalAlignment=HorizontalAlignment.Left;
            return b;
        }
        void FillPreview(string text,bool translate){
            ImportText(text,false,translate);
        }
        void BindHistoryActions(Button button,string word){
            var hold=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(520)};
            Point start=new Point();
            Action manage=delegate{
                hold.Stop();
                if(!expanded || live || input.Text.Length!=0 || !button.IsVisible)return;
                if(button.IsMouseCaptured)button.ReleaseMouseCapture();
                HistoryActions(word,clipSuggestion);
            };
            hold.Tick+=delegate{manage();};
            button.PreviewMouseLeftButtonDown+=(s,e)=>{start=e.GetPosition(button);hold.Start();};
            button.PreviewMouseMove+=(s,e)=>{if(hold.IsEnabled && (start-e.GetPosition(button)).Length>8)hold.Stop();};
            button.PreviewMouseLeftButtonUp+=delegate{hold.Stop();};
            button.LostMouseCapture+=delegate{hold.Stop();};
            button.Unloaded+=delegate{hold.Stop();};
            button.PreviewMouseRightButtonUp+=(s,e)=>{e.Handled=true;manage();};
        }
        void HistoryActions(string word,string clip){
            var actions=UI.Columns(-1,-1,-1);
            actions.Margin=new Thickness(4,2,4,2);
            var title=UI.Text("移除",14,UI.Ink,true);
            title.HorizontalAlignment=HorizontalAlignment.Center;
            UI.Add(actions,UI.Button(title,()=>{recent.Record(word,true);LookupHome(clip);},"删除 "+word,44));
            var clear=UI.Text("清空历史",14,UI.Ink,true);
            clear.HorizontalAlignment=HorizontalAlignment.Center;
            UI.Add(actions,UI.Button(clear,delegate{
                if(clear.Text=="清空历史"){clear.Text="确认清空";return;}
                recent.Record(null);LookupHome(clip);
            },"清空历史",44),1);
            var cancel=UI.Text("取消",14);
            cancel.HorizontalAlignment=HorizontalAlignment.Center;
            UI.Add(actions,UI.Button(cancel,()=>LookupHome(clip),"取消",44),2);
            var page=new StackPanel();
            page.Children.Add(Message(word));page.Children.Add(actions);
            clipSuggestion=null;
            ShowList(page);
        }
        async void LookupHome(string clip){
            clipSuggestion=null;
            int ticket=++homeTicket;
            if(live || !expanded || input.Text.Length!=0){HideList();return;}
            var owner=orbWindow??this;
            bool show=prefs.RememberWords && (owner.started || recent!=RecentWords.Default);
            if(!prefs.ClipboardPreview)clip=null;
            var entries=new List<Entry>();
            var words=show?recent.Items().Where(w=>!String.Equals(w,clip,StringComparison.OrdinalIgnoreCase))
                .Take(clip==null?5:4).ToList():new List<string>();
            if(words.Count>0){
                try{
                    entries=await Task.Run(delegate{
                        var found=new List<Entry>();
                        lock(owner.sync){
                            if(owner.closed)return found;
                            if(owner.lexicon==null)owner.lexicon=new Lexicon(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","words.qd"));
                            foreach(string word in words){
                                var entry=owner.lexicon.Lookup(word,true,false).FirstOrDefault();
                                if(entry!=null)found.Add(entry);
                            }
                        }
                        return found;
                    });
                }catch(IOException){}catch(UnauthorizedAccessException){}
            }
            if(ticket!=homeTicket || closed || !expanded || live || input.Text.Length!=0)return;
            var page=Candidates(entries,true);
            if(clip!=null){
                clipSuggestion=clip;
                var preview=UI.Columns(-1,62,40);
                var info=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(14,0,8,0)};
                info.Children.Add(UI.Text("剪贴板  ·  Tab 填入",12,UI.Muted));
                info.Children.Add(UI.Text(Regex.Replace(clip,@"\s+"," "),15));
                UI.Add(preview,UI.Button(info,()=>FillPreview(clip,false),"填入剪贴板",50));
                var translate=SmallAction("翻译",()=>FillPreview(clip,true));
                translate.Background=UI.Paper;
                translate.MouseLeave+=delegate{translate.Background=UI.Paper;};
                UI.Add(preview,translate,1);
                var hide=UI.ActionIcon(UI.Close,()=>LookupHome(null),"忽略剪贴板",15);hide.Width=38;
                UI.Add(preview,hide,2);
                var box=UI.Box(UI.Base,15,preview);
                box.Margin=new Thickness(0,entries.Count==0?0:2,0,0);
                page.Children.Add(box);
            }
            if(page.Children.Count==0)HideList();else ShowList(page);
        }
        void ResetTrail(){currentWord=null;trail.Clear();}
        void Follow(Entry next){
            if(currentWord!=null)trail.Push(currentWord);
            Detail(next);
        }
        async Task<T> ReadDictionary<T>(Func<Lexicon,T> read) where T:class {
            var owner=orbWindow??this;
            try{
                return await Task.Run(delegate{
                    lock(owner.sync){
                        if(owner.closed)return null;
                        if(owner.lexicon==null)owner.lexicon=new Lexicon(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","words.qd"));
                        return read(owner.lexicon);
                    }
                });
            }catch(IOException){return null;}
        }
        async void JumpWord(string word){
            int ticket=++generation;
            word=word.Replace('’','\'');
            var next=await ReadDictionary(dict=>dict.Lookup(word,true,false).FirstOrDefault(x=>String.Equals(word,x.Word,StringComparison.OrdinalIgnoreCase)));
            if(ticket!=generation || !expanded || live)return;
            if(next==null){Status("未找到该词条");return;}
            Follow(next);
        }
    }
}
