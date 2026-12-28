using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace QuickDict {
    sealed partial class Lexicon {
        const int PhraseLimit=6;
        static readonly Regex ReadingWord=new Regex(@"[A-Za-z]+(?:['’-][A-Za-z]+)*");
        static bool WordChar(char c){
            return (c>='A' && c<='Z') || (c>='a' && c<='z') || "'’-".IndexOf(c)>=0;
        }
        static bool Gap(char c){
            return c=='\t' || Char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.SpaceSeparator;
        }

        // Take only adjoining words on this line. Soft wrapping has no effect.
        // A comma, sentence boundary or another script ends the candidate span.
        internal Entry ReadAt(string text,int index){
            if(index<0 || index>=text.Length || !WordChar(text[index]))return null;
            // Bound the scan even when the tap is near the end of a long document.
            int start=index;
            for(int n=0;n<PhraseLimit;n++){
                while(start>0 && WordChar(text[start-1]))--start;
                if(start==0 || !Gap(text[start-1]) || n==PhraseLimit-1)break;
                while(start>0 && Gap(text[start-1]))--start;
            }
            int stop=index;
            for(int n=0;n<PhraseLimit;n++){
                while(stop<text.Length && WordChar(text[stop]))++stop;
                if(stop==text.Length || !Gap(text[stop]) || n==PhraseLimit-1)break;
                while(stop<text.Length && Gap(text[stop]))++stop;
            }
            var words=new List<string>();
            int tap=-1,end=start;
            for(var m=ReadingWord.Match(text,start,stop-start);m.Success;m=m.NextMatch()){
                while(end<m.Index && Gap(text[end]))++end;
                if(end<m.Index){
                    if(tap>=0)break;
                    words.Clear();
                }
                end=m.Index+m.Length;
                if(m.Index<=index && index<end)tap=words.Count;
                words.Add(m.Value.Replace('’','\'').ToLowerInvariant());
                if(tap>=0 && words.Count-tap==PhraseLimit)break;
            }
            if(tap<0)return null;
            return PhraseAt(words.ToArray(),tap)??Lookup(words[tap],true,false).FirstOrDefault();
        }

        Entry PhraseAt(string[] words,int tap){
            // Longest span wins. For the same length prefer the original wording
            // over a verb root, e.g. "used to" before trying "use to".
            var roots=new Dictionary<int,string>();
            for(int size=Math.Min(PhraseLimit,words.Length);size>=2;--size){
                int first=Math.Max(0,tap-size+1),last=Math.Min(tap,words.Length-size);
                for(int start=first;start<=last;start++){
                    var phrase=Find(String.Join(" ",words,start,size),true).FirstOrDefault();
                    if(phrase!=null)return phrase;
                }
                for(int start=first;start<=last;start++){
                    string root;
                    if(!roots.TryGetValue(start,out root)){
                        var entry=Lookup(words[start],true,false).FirstOrDefault();
                        root=entry!=null && entry.Root!=null && Regex.IsMatch(entry.Form,"过去|现在|第三人称")
                            ?entry.Root.Word:null;
                        roots[start]=root;
                    }
                    if(root==null)continue;
                    var phrase=Find(root+" "+String.Join(" ",words,start+1,size-1),true).FirstOrDefault();
                    if(phrase!=null)return phrase;
                }
            }
            return null;
        }
    }
}
