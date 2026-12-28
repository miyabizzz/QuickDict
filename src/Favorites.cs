using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace QuickDict {
    sealed class FavoriteWords {
        readonly string path;
        public FavoriteWords(string file){path=file;}
        internal static string Normalize(string word){
            return Regex.Replace((word??"").Trim(),@"[\p{Zs}\t]+"," ").Replace('’','\'');
        }
        public static bool Valid(string word){
            if(String.IsNullOrWhiteSpace(word) || word.IndexOfAny(new[]{'\r','\n'})>=0)return false;
            word=Normalize(word);
            return IsWord(word) || (word.Contains(" ") && Regex.IsMatch(word,@"[A-Za-z]") &&
                Regex.IsMatch(word,@"\A[A-Za-z0-9 '&+.,/()‐‑–—-]+\z"));
        }
        public static bool IsWord(string word){
            return !String.IsNullOrEmpty(word) && Regex.IsMatch(word,@"\A[A-Za-z]+(?:[-'’][A-Za-z]+)*\z");
        }
        HashSet<string> saved;
        // Old rows contain only the headword. A translated phrase may also
        // carry the explicitly saved Chinese meaning after a tab.
        readonly Dictionary<string,string> meanings=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        internal Entry Fallback(string word){
            string meaning;
            if(!meanings.TryGetValue(word,out meaning))meaning="词库暂无释义";
            return new Entry{Word=word,Summary=Entry.Brief(meaning),Meaning=meaning};
        }
        readonly HashSet<string> pending=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public bool MarkRemoval(string word){
            word=Normalize(word);
            if(pending.Remove(word))return true;
            pending.Add(word);
            return false;
        }
        public void CommitRemovals(){
            if(pending.Count==0)return;
            var words=Read();
            words.RemoveAll(pending.Contains);
            Write(words);
            pending.Clear();
        }
        public bool Contains(string word){
            word=Normalize(word);
            if(saved==null)saved=new HashSet<string>(Read(),StringComparer.OrdinalIgnoreCase);
            return saved.Contains(word) && !pending.Contains(word);
        }
        public List<string> Read(){
            meanings.Clear();
            var words=new List<string>();
            if(!File.Exists(path))return words;
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(string line in File.ReadLines(path)){
                int tab=line.IndexOf('\t');
                var word=Normalize(tab<0?line:line.Substring(0,tab));
                if(!Valid(word) || !seen.Add(word))continue;
                words.Add(word);
                if(tab>=0 && tab+1<line.Length)meanings[word]=line.Substring(tab+1);
            }
            return words;
        }
        public bool Toggle(string word,string meaning=null){
            if(!Valid(word))return false;
            word=Normalize(word);
            if(pending.Remove(word))return true;
            var words=Read();
            bool adding=words.RemoveAll(x=>String.Equals(x,word,StringComparison.OrdinalIgnoreCase))==0;
            if(adding){
                words.Insert(0,word);
                if(word.Contains(" ") && !String.IsNullOrWhiteSpace(meaning))
                    meanings[word]=Regex.Replace(meaning.Trim(),@"\s+"," ");
            }
            Write(words);
            return adding;
        }
        void Write(List<string> words){
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                File.WriteAllLines(tmp,words.Select(w=>meanings.ContainsKey(w)?w+"\t"+meanings[w]:w));
                if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
            saved=new HashSet<string>(words,StringComparer.OrdinalIgnoreCase);
        }
    }
    sealed partial class Floating {
        internal const string StarIcon="M12 2.5 L15 8.6 L21.8 9.6 L16.9 14.4 L18 21 L12 17.8 L6 21 L7.1 14.4 L2.2 9.6 L9 8.6 Z";
        FavoriteWords favorites=new FavoriteWords(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"QuickDict","favorites.txt"));
        internal static void PaintStar(Button button,string word,bool saved,bool tooltip=true){
            button.Content=saved?SavedStar():UI.Icon(StarIcon,20,UI.Ink,1.7);
            string name=(saved?"取消收藏 ":"收藏 ")+word;
            if(tooltip)button.ToolTip=name;
            System.Windows.Automation.AutomationProperties.SetName(button,name);
        }
        FavoriteWindow favoritePage;
        FavoriteWords SavedWords {get{return (orbWindow??this).favorites;}}
        Button FavoriteButton(string word,string meaning=null){
            Button button=null;
            button=UI.ActionIcon(StarIcon,delegate{
                try{
                    bool added=SavedWords.Toggle(word,meaning);
                    PaintStar(button,word,added);
                    var page=output.Content as TranslationPage;
                    if(page!=null && page.PhraseStar!=null && String.Equals(page.Phrase,word,StringComparison.OrdinalIgnoreCase))
                        PaintStar(page.PhraseStar,page.Phrase,added);
                    var owner=orbWindow??this;
                    if(owner.favoritePage!=null)owner.favoritePage.Refresh();
                }catch(IOException){Status("无法保存收藏夹");}
                 catch(UnauthorizedAccessException){Status("无法保存收藏夹");}
            },"收藏词条",20);
            try{PaintStar(button,word,SavedWords.Contains(word));}
            catch(IOException){button.IsEnabled=false;}
            catch(UnauthorizedAccessException){button.IsEnabled=false;}
            if(!button.IsEnabled)button.Opacity=.34;
            return button;
        }
        internal void ShowFavorites(){
            if(orbWindow!=null){orbWindow.ShowFavorites();return;}
            if(started)UI.SyncTheme(prefs.Theme);
            if(favoritePage==null){
                favoritePage=new FavoriteWindow(favorites,prefs);
                favoritePage.Closed+=delegate{favoritePage=null;};
            }
            favoritePage.Refresh();
            if(!started)return;
            if(!favoritePage.IsVisible)favoritePage.Show();
            if(favoritePage.WindowState==WindowState.Minimized)favoritePage.WindowState=WindowState.Normal;
            favoritePage.Activate();
        }
        internal static FrameworkElement SavedStar(){
            var icon=UI.Icon(StarIcon,20,UI.Ink,1.7);
            ((System.Windows.Shapes.Path)((Canvas)icon.Child).Children[0]).Fill=UI.Ink;
            return icon;
        }
    }

    sealed class FavoriteWindow : Window {
        readonly FavoriteWords store;
        readonly Preferences prefs;
        readonly Speaker speaker=new Speaker();
        readonly SettingsScroll scroll=Scroller();
        readonly Grid host=new Grid{ClipToBounds=true};
        readonly DockPanel library=new DockPanel();
        readonly Border libraryPage;
        Border activePage,leavingPage;
        int transition;
        static Border WrapPage(DockPanel content){
            return new Border{Child=content,Background=UI.Base,Padding=new Thickness(22,16,22,18)};
        }
        readonly StackPanel list=new StackPanel();
        readonly TextBlock count=UI.Text("",14,UI.Muted,true);
        internal readonly TextBox filter=new TextBox();
        readonly List<Entry> entries=new List<Entry>();
        readonly Stack<string> trail=new Stack<string>();
        List<Entry> matches=new List<Entry>();
        string current;
        double savedOffset;
        int limit=40;
        bool alphabetical;
        readonly TextBlock feedback=UI.Text("",13,UI.Muted);
        static SettingsScroll Scroller(){
            return new SettingsScroll{Focusable=false,FocusVisualStyle=null,
                VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
                PanningMode=PanningMode.VerticalOnly};
        }
        static void DockTop(DockPanel parent,FrameworkElement child){
            DockPanel.SetDock(child,Dock.Top);parent.Children.Add(child);
        }
        Grid Heading(bool detail){
            var head=UI.Columns(42,-1,0,44);
            if(detail)UI.Add(head,UI.ActionIcon(UI.Back,Back,"返回收藏夹",19));
            else{
                var mark=UI.Box(UI.Ink,12,UI.Icon(Floating.StarIcon,21,UI.Paper));
                mark.Height=mark.Width=34;mark.HorizontalAlignment=HorizontalAlignment.Left;
                UI.Add(head,mark);
            }
            var label=UI.Text(detail?(current.Contains(" ")?"短语详情":"单词详情"):Title,20,UI.Ink,true);
            var drag=new Border{Background=Brushes.Transparent,Child=label};
            label.VerticalAlignment=VerticalAlignment.Center;
            drag.MouseLeftButtonDown+=(s,e)=>{if(e.LeftButton==System.Windows.Input.MouseButtonState.Pressed)DragMove();};
            UI.Add(head,drag,1);
            if(!detail)UI.Add(head,Settings.GuideButton("收藏指南",Settings.FavoritesGuide,Status,40),2);
            UI.Add(head,UI.ActionIcon(UI.Close,Close,"关闭收藏夹",19),3);
            return head;
        }
        public FavoriteWindow(FavoriteWords words,Preferences preferences){
            store=words;prefs=preferences;
            Title="收藏夹";Icon=UI.Logo;FontFamily=UI.Font;
            Width=Math.Min(488,SystemParameters.WorkArea.Width);
            Height=Math.Min(666,SystemParameters.WorkArea.Height);
            WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
            AllowsTransparency=true;Background=Brushes.Transparent;UseLayoutRounding=true;
            WindowStartupLocation=WindowStartupLocation.CenterScreen;FocusVisualStyle=null;
            var body=new DockPanel();
            host.SizeChanged+=delegate{
                host.Clip=new RectangleGeometry(new Rect(1,1,Math.Max(0,host.ActualWidth-2),
                    Math.Max(0,host.ActualHeight-2)),23,23);
            };
            feedback.Margin=new Thickness(22,0,22,18);
            feedback.HorizontalAlignment=HorizontalAlignment.Center;
            feedback.Visibility=Visibility.Collapsed;
            DockPanel.SetDock(feedback,Dock.Bottom);body.Children.Add(feedback);body.Children.Add(host);
            Content=new SettingsFrame{Margin=new Thickness(14),Padding=new Thickness(1),Child=body};
            DockTop(library,Heading(false));
            var search=UI.Columns(44,-1,44);search.Height=44;
            UI.Add(search,UI.Icon(UI.Search,18,UI.Muted));
            var hint=UI.Text("搜索单词、短语或中文释义",14,UI.Muted);hint.IsHitTestVisible=false;
            UI.Add(search,hint,1);
            // Use only the text host. The surrounding rounded field draws its own focus state.
            var textHost=new FrameworkElementFactory(typeof(ScrollViewer),"PART_ContentHost");
            textHost.SetValue(FocusableProperty,false);
            textHost.SetValue(FocusVisualStyleProperty,null);
            textHost.SetValue(BorderThicknessProperty,new Thickness(0));
            filter.Template=new ControlTemplate(typeof(TextBox)){VisualTree=textHost};
            filter.FocusVisualStyle=null;filter.ContextMenu=null;
            filter.Background=Brushes.Transparent;filter.BorderThickness=new Thickness(0);
            filter.Foreground=filter.CaretBrush=UI.Ink;filter.FontFamily=UI.Font;filter.FontSize=15;
            filter.VerticalContentAlignment=VerticalAlignment.Center;
            filter.SelectionBrush=UI.Muted;filter.SelectionOpacity=.22;
            System.Windows.Automation.AutomationProperties.SetName(filter,"搜索收藏夹");
            UI.Add(search,filter,1);
            var clear=UI.ActionIcon(UI.Close,()=>{filter.Clear();filter.Focus();},"清空搜索",16);
            clear.Visibility=Visibility.Hidden;UI.Add(search,clear,2);
            var field=UI.Box(UI.Paper,15,search,true);field.Margin=new Thickness(0,14,0,12);
            filter.GotKeyboardFocus+=delegate{field.BorderBrush=UI.Muted;};
            filter.LostKeyboardFocus+=delegate{field.BorderBrush=UI.Line;};
            field.PreviewMouseLeftButtonDown+=(s,e)=>{if(!clear.IsMouseOver)filter.Focus();};
            DockTop(library,field);
            var tools=UI.Columns(-1,184);
            tools.Margin=new Thickness(4,0,0,10);
            UI.Add(tools,count);
            var sort=Settings.Segments(new[]{"最近收藏","字母顺序"},0,i=>{
                alphabetical=i==1;limit=40;scroll.ScrollToTop();RenderList();
            },false);
            UI.Add(tools,sort,1);DockTop(library,tools);
            scroll.Content=list;library.Children.Add(scroll);
            libraryPage=activePage=WrapPage(library);
            host.Children.Add(activePage);
            filter.TextChanged+=delegate{
                hint.Visibility=filter.Text.Length==0?Visibility.Visible:Visibility.Hidden;
                clear.Visibility=filter.Text.Length==0?Visibility.Hidden:Visibility.Visible;
                limit=40;scroll.ScrollToTop();RenderList();
            };
            PreviewKeyDown+=(s,e)=>{
                if(e.Key==System.Windows.Input.Key.Escape){
                    if(current!=null)Back();else if(filter.Text.Length>0)filter.Clear();else Close();
                    e.Handled=true;
                }else if(e.Key==System.Windows.Input.Key.Enter && current==null && matches.Count>0){
                    Open(matches[0].Word);e.Handled=true;
                }
            };
            Closing+=(s,e)=>{
                try{store.CommitRemovals();}
                catch(IOException){e.Cancel=true;}
                catch(UnauthorizedAccessException){e.Cancel=true;}
                if(e.Cancel)Status("无法保存收藏夹，请检查文件权限后重试");
            };
            Closed+=delegate{speaker.Stop();};
            Loaded+=delegate{UI.Animate(body,OpacityProperty,0,1,155);};
        }
        void Status(string text){
            feedback.Text=text;
            feedback.Visibility=String.IsNullOrEmpty(text)?Visibility.Collapsed:Visibility.Visible;
        }
        void Navigate(Border page,bool back,bool animate=true){
            speaker.Stop();Status("");
            int ticket=++transition;
            var outgoing=activePage;
            bool reverse=leavingPage==page;
            if(leavingPage!=null && !reverse)host.Children.Remove(leavingPage);
            leavingPage=null;
            activePage=page;
            if(!reverse)host.Children.Insert(0,page);
            if(!animate || host.ActualWidth<=0){
                host.Children.Remove(outgoing);
                page.RenderTransform=Transform.Identity;
                page.BeginAnimation(OpacityProperty,null);
                page.Opacity=1;page.IsHitTestVisible=true;
                return;
            }
            leavingPage=outgoing;
            UI.SlidePages(outgoing,page,host.ActualWidth,back,delegate{
                if(ticket!=transition)return;
                host.Children.Remove(outgoing);
                leavingPage=null;
            },reverse);
        }
        void Back(){
            if(trail.Count>0){Open(trail.Pop(),true);return;}
            current=null;
            RenderList();Navigate(libraryPage,true);
            scroll.ScrollToVerticalOffset(savedOffset);
        }
        static Lexicon Dictionary(){
            return new Lexicon(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","words.qd"));
        }
        internal void Refresh(){
            entries.Clear();
            try{
                using(var dict=Dictionary()){
                    foreach(var word in store.Read())
                        entries.Add(dict.Find(word,true).FirstOrDefault()??dict.Lookup(word,true,false).FirstOrDefault()??store.Fallback(word));
                }
                RenderList();
                if(current!=null)Open(current,true,replace:true,animate:false);
            }catch(IOException){list.Children.Clear();Status("无法读取收藏夹或词库");}
             catch(UnauthorizedAccessException){list.Children.Clear();Status("无法读取收藏夹或词库");}
        }
        Button Star(string word){
            Button star=null;
            star=UI.ActionIcon(Floating.StarIcon,delegate{
                try{
                    bool known=entries.Any(e=>String.Equals(e.Word,word,StringComparison.OrdinalIgnoreCase));
                    bool selected=known?store.MarkRemoval(word):store.Toggle(word);
                    Floating.PaintStar(star,word,selected,false);
                    if(!known)Refresh();
                }catch(IOException){Status("无法保存收藏夹");}
                 catch(UnauthorizedAccessException){Status("无法保存收藏夹");}
            },"收藏词条",20);
            Floating.PaintStar(star,word,store.Contains(word),false);return star;
        }
        void RenderList(){
            list.Children.Clear();
            string q=FavoriteWords.Normalize(filter.Text);
            var found=entries.Where(e=>e.Word.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0 ||
                (e.Meaning??"").Contains(q) || (e.Summary??"").Contains(q));
            matches=(alphabetical?found.OrderBy(e=>e.Word,StringComparer.OrdinalIgnoreCase):found).ToList();
            count.Text=(q.Length==0?"共 ":"找到 ")+matches.Count+" 个词条";
            if(matches.Count==0){
                var empty=new StackPanel{Margin=new Thickness(0,72,0,0)};
                var icon=UI.Box(UI.Paper,22,UI.Icon(q.Length==0?Floating.StarIcon:UI.Search,30,UI.Muted),true);
                icon.Width=icon.Height=68;empty.Children.Add(icon);
                var title=UI.Text(q.Length==0?"还没有收藏":"没有匹配的词条",17,UI.Ink,true);
                title.HorizontalAlignment=HorizontalAlignment.Center;title.Margin=new Thickness(0,16,0,6);
                empty.Children.Add(title);
                var tip=UI.Text(q.Length==0?"点单词或短语旁的星标即可收藏":"试试其他单词、短语或中文释义",14,UI.Muted);
                tip.HorizontalAlignment=HorizontalAlignment.Center;empty.Children.Add(tip);
                list.Children.Add(empty);return;
            }
            var rows=new StackPanel();
            foreach(var e in matches.Take(limit)){
                if(rows.Children.Count>0)rows.Children.Add(new Border{Background=UI.Line,Height=1,Margin=new Thickness(14,0,14,0)});
                var row=UI.Columns(-1,44,44);
                var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,8,0)};
                var line=UI.Columns(0,-1);
                var word=UI.Text(e.Word,18,UI.Ink,true);word.MaxWidth=200;UI.Add(line,word);
                string ipa=Phonetics.Display(e);
                if(ipa.Length>0){
                    var phonetic=UI.Text("/"+ipa+"/",13,UI.Muted);
                    phonetic.Margin=new Thickness(9,2,0,0);UI.Add(line,phonetic,1);
                }
                text.Children.Add(line);
                var summary=UI.Text(e.Summary,14,UI.Muted);summary.Margin=new Thickness(0,4,0,0);text.Children.Add(summary);
                UI.Add(row,UI.Button(text,()=>Open(e.Word),e.Word,68));
                UI.Add(row,UI.ActionIcon(UI.Sound,()=>speaker.Say(e,prefs,Status),"朗读 "+e.Word,19),1);
                UI.Add(row,Star(e.Word),2);
                rows.Children.Add(row);
            }
            var card=UI.Box(UI.Paper,18,rows,true);card.Padding=new Thickness(5);
            list.Children.Add(card);
            if(matches.Count>limit)list.Children.Add(UI.Button(UI.Text("加载更多",14,UI.Link),()=>{limit+=40;RenderList();},"加载更多",44));
        }
        void Open(string word,bool back=false,bool replace=false,bool animate=true){
            Entry entry;
            try{
                using(var dict=Dictionary())entry=dict.Lookup(word,true,false).FirstOrDefault();
            }catch(IOException){Status("无法读取词库");return;}
             catch(UnauthorizedAccessException){Status("无法读取词库");return;}
            if(entry==null)entry=entries.FirstOrDefault(e=>String.Equals(e.Word,word,StringComparison.OrdinalIgnoreCase));
            if(entry==null){Status("词库暂无此词");return;}
            if(current==null){scroll.StopMotion();savedOffset=scroll.VerticalOffset;}
            else if(!back && !replace)trail.Push(current);
            current=entry.Word;
            var page=new DockPanel();
            var heading=Heading(true);heading.Margin=new Thickness(0,0,0,12);
            DockTop(page,heading);
            var detail=new StackPanel();
            var card=UI.Box(UI.Paper,18,detail,true);
            card.Padding=new Thickness(16,12,10,16);
            var line=UI.Columns(-1,44,44);
            var title=UI.Text(entry.Word,26,UI.Ink,true);title.TextWrapping=TextWrapping.Wrap;title.TextTrimming=TextTrimming.None;
            UI.Add(line,title);
            UI.Add(line,UI.ActionIcon(UI.Sound,()=>speaker.Say(entry,prefs,Status),"朗读 "+entry.Word,21),1);
            if(FavoriteWords.Valid(entry.Word))UI.Add(line,Star(entry.Word),2);
            detail.Children.Add(line);
            string ipa=Phonetics.Display(entry);
            if(ipa.Length>0)detail.Children.Add(Floating.StudyLine("/"+ipa+"/",true));
            var fields=Study.Find(word);
            if(fields!=null && fields[1]!="")detail.Children.Add(Floating.StudyLine(fields[1],true));
            detail.Children.Add(new Border{Height=1,Background=UI.Line,Margin=new Thickness(0,12,6,8)});
            if(!String.IsNullOrEmpty(entry.Meaning))detail.Children.Add(Floating.StudyLine(entry.Meaning));
            if(entry.Root!=null)detail.Children.Add(Floating.SmallAction("原形  "+entry.Root.Word,()=>Open(entry.Root.Word)));
            if(!String.IsNullOrEmpty(entry.Variants))detail.Children.Add(Floating.StudyLine(entry.Variants,true));
            if(fields!=null)Floating.AddExtras(detail,fields,speaker,Status,w=>Open(w),true,true);
            var contents=Scroller();contents.Content=card;
            int at=matches.FindIndex(e=>String.Equals(e.Word,word,StringComparison.OrdinalIgnoreCase));
            if(at>=0 && matches.Count>1){
                var pager=UI.Columns(90,-1,90);pager.Margin=new Thickness(0,10,0,0);
                var previous=Floating.SmallAction("上一词",()=>Open(matches[at-1].Word,true));
                var next=Floating.SmallAction("下一词",()=>Open(matches[at+1].Word,replace:true));
                previous.IsEnabled=at>0;next.IsEnabled=at+1<matches.Count;
                previous.Opacity=previous.IsEnabled?1:.35;next.Opacity=next.IsEnabled?1:.35;
                next.HorizontalAlignment=HorizontalAlignment.Right;
                var index=UI.Text((at+1)+" / "+matches.Count,14,UI.Muted);index.HorizontalAlignment=HorizontalAlignment.Center;
                UI.Add(pager,previous);UI.Add(pager,index,1);UI.Add(pager,next,2);
                DockPanel.SetDock(pager,Dock.Bottom);page.Children.Add(pager);
            }
            page.Children.Add(contents);Navigate(WrapPage(page),back,animate);
        }
    }
}
