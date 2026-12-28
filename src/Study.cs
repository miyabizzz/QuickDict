using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace QuickDict {
    static class Study {
        // Sorted ASCII headwords; read a few short blocks, never unpack the corpus at startup.
        internal static string[] Find(string word){
            if(!FavoriteWords.IsWord(word))return null;
            word=word.ToLowerInvariant();
            try{
                using(var f=File.OpenRead(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","study.tsv"))){
                    long lo=0,hi=f.Length;
                    using(var reader=new StreamReader(f,Encoding.UTF8,false,1024)){
                        while(lo<hi){
                            long mid=(lo+hi)/2;
                            f.Position=mid;
                            reader.DiscardBufferedData();
                            if(mid!=0)reader.ReadLine();
                            string row=reader.ReadLine();
                            if(row==null){hi=mid;continue;}
                            var fields=row.Split('\t');
                            int cmp=String.CompareOrdinal(fields[0],word);
                            if(cmp==0)return fields.Length==7?fields:null;
                            if(cmp<0)lo=mid+1;else hi=mid;
                        }
                    }
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}
            return null;
        }
        static readonly string[] Phones="AA AE AH AO AW AY B CH D DH EH ER EY F G HH IH IY JH K L M N NG OW OY P R S SH T TH UH UW V W Y Z ZH".Split();
        static readonly string[] Symbols="ɑ æ ʌ ɔ aʊ aɪ b tʃ d ð ɛ ɝ eɪ f ɡ h ɪ i dʒ k l m n ŋ oʊ ɔɪ p ɹ s ʃ t θ ʊ u v w j z ʒ".Split();
        internal static string Ipa(string syllable){
            string ipa="";
            foreach(var token in syllable.Split(' ')){
                int i=Array.IndexOf(Phones,token.TrimEnd('0','1','2'));
                if(i<0)return "";
                ipa+=token=="AH0"?"ə":token=="ER0"?"ɚ":Symbols[i];
            }
            return ipa;
        }
    }
    sealed partial class Floating {
        internal static TextBlock StudyLine(string text,bool muted=false){
            var line=UI.Text(text,muted?14:16,muted?UI.Muted:UI.Ink);
            line.TextWrapping=TextWrapping.Wrap;line.TextTrimming=TextTrimming.None;
            line.Margin=new Thickness(0,4,6,3);return line;
        }
        internal static void StudyChip(WrapPanel panel,string label,Action click){
            var button=SmallAction(label,click);button.Margin=new Thickness(0,3,6,3);
            panel.Children.Add(button);
        }
        static void Related(StackPanel page,string title,string data,Action<string> jump){
            if(data.Length==0)return;
            var words=data.Split(' ');
            var wrap=new WrapPanel();
            wrap.Children.Add(StudyLine(title+" · "+words[0]+".",true));
            foreach(string word in words.Skip(1)) StudyChip(wrap,word,()=>jump(word));
            page.Children.Add(wrap);
        }
        async void AddStudy(StackPanel page,Entry entry,int ticket){
            var fields=await Task.Run(()=>Study.Find(entry.Word));
            if(fields==null || ticket!=generation || !expanded || closed || live || listScroll.Content!=page)return;
            if(fields[1]!="")page.Children.Insert(trail.Count==0?1:2,StudyLine(fields[1],true));
            AddExtras(page,fields,speaker,Status,JumpWord,prefs.ShowExamples,prefs.ShowRelated);
            double offset=listScroll.VerticalOffset;
            ShowList(page,true);
            if(offset>0)listScroll.ScrollToVerticalOffset(offset);
        }
        internal static void AddExtras(StackPanel page,string[] fields,Speaker speaker,Action<string> status,
            Action<string> jump,bool examples,bool related){
            if(fields[4]!=""){
                var sounds=new WrapPanel();
                sounds.Children.Add(StudyLine("音节",true));
                foreach(string piece in fields[4].Split('|')){
                    string ipa=Study.Ipa(piece);
                    if(ipa.Length!=0)StudyChip(sounds,(piece.Contains("1")?"ˈ":"")+ipa,()=>speaker.Syllable(ipa,status));
                }
                page.Children.Add(sounds);
            }
            if(examples && fields[5]!=""){
                var row=UI.Columns(-1,44);
                var pair=new StackPanel();
                pair.Children.Add(StudyLine(fields[5]));
                pair.Children.Add(StudyLine(fields[6],true));
                UI.Add(row,pair);
                UI.Add(row,UI.ActionIcon(UI.Sound,()=>speaker.SayText(fields[5],false,status),"朗读例句",18),1);
                var card=UI.Box(UI.Base,12,row);
                card.Padding=new Thickness(10,6,0,6);card.Margin=new Thickness(0,6,6,6);
                page.Children.Add(card);
            }
            if(related){Related(page,"近义",fields[2],jump);Related(page,"反义",fields[3],jump);}
        }
    }
}
