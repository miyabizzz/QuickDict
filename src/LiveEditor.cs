using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace QuickDict {
    sealed partial class Floating {
        const string CopyIcon="M9 9 H20 V21 H9 Z M5 15 H4 V3 H15 V5";
        const double FieldInset=63, ToolsWidth=126;
        readonly DispatcherTimer idleModel=new DispatcherTimer {Interval=TimeSpan.FromSeconds(35)};
        internal const int MaxSourceLength=12000;
        bool live,composing,pastePending,returning;
        readonly TranslateTransform favoriteMotion=new TranslateTransform();
        Grid heading;
        TextBlock editorTitle;
        StackPanel actions;
        Button returnButton,copyInput,clearInput,readInput,pinButton,closeEditor,openFavorites,lookupClear;
        ResultPane output;
        Border rule;
        readonly RectangleGeometry fieldClip=new RectangleGeometry();
        double sourceHeight;
        double PanelTop {get{return barY-PanelRise;}}
        static readonly DependencyProperty SheetProperty=DependencyProperty.Register(
            "SheetProgress",typeof(double),typeof(Floating),new PropertyMetadata(0.0,
            delegate(DependencyObject d,DependencyPropertyChangedEventArgs e) {
                var w=(Floating)d;
                w.DrawFrame((double)w.GetValue(ProgressProperty));
            }));
        double SheetProgress {get{return (double)GetValue(SheetProperty);}}

        void BuildEditor() {
            // Keep the TextBox in its original visual tree, including during reversals.
            heading=new Grid {Height=Bar-2,VerticalAlignment=VerticalAlignment.Top};
            var title=editorTitle=UI.Text("即时翻译",17,UI.Ink,true);
            title.HorizontalAlignment=HorizontalAlignment.Left;
            title.Margin=new Thickness(50,0,0,0);
            title.IsHitTestVisible=false;
            returnButton=UI.ActionIcon(UI.Back,ReturnToLookup,"清空并返回查词");
            returnButton.HorizontalAlignment=HorizontalAlignment.Left;
            returnButton.Margin=new Thickness(5,0,0,0);
            // Match the circular hover of the compact lookup bar; an unclipped
            // rounded-square hover gets cut by the capsule's much larger corner.
            returnButton.Clip=new EllipseGeometry(new Point(22,22),22,22);
            readInput=UI.ActionIcon(UI.Sound,SpeakSource,"朗读原文",20);
            readInput.HorizontalAlignment=HorizontalAlignment.Right;
            readInput.Margin=new Thickness(0,0,ToolsWidth+8,0);
            pinButton=UI.ActionIcon(PinIcon,()=>SetPinned(!pinned),"固定窗口",20,true);
            pinButton.HorizontalAlignment=HorizontalAlignment.Right;
            pinButton.Margin=new Thickness(0,0,ToolsWidth+8+44,0);
            heading.Children.Add(pinButton);
            heading.Children.Add(returnButton);
            heading.Children.Add(title);
            heading.Children.Add(readInput);
            actions=new StackPanel {Orientation=Orientation.Horizontal,Height=Bar-2,
                VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Right};
            copyInput=UI.ActionIcon(CopyIcon,()=>CopyText(input.Text,"原文"),"复制输入内容",19);
            clearInput=UI.ActionIcon("M3 6 H21 M9 6 V3 H15 V6 M5 6 L6 21 H18 L19 6 M10 10 V17 M14 10 V17",ClearSource,"清空输入",19);
            closeEditor=UI.ActionIcon(UI.Close,Fold,"关闭翻译窗口",19);
            lookupClear=UI.ActionIcon(UI.Close,ClearSource,"清空查词内容",19);
            openFavorites=UI.ActionIcon(StarIcon,ShowFavorites,"收藏夹",20);
            openFavorites.RenderTransform=favoriteMotion;
            foreach(var button in new[]{openFavorites,lookupClear,copyInput,clearInput,closeEditor}) {
                button.Width=42;
                button.Clip=new EllipseGeometry(new Point(21,22),21,21);
                button.ToolTip=System.Windows.Automation.AutomationProperties.GetName(button);
                actions.Children.Add(button);
            }
            SetPinned(false);
            rule=UI.Box(UI.Line,0);
            rule.Height=1;rule.VerticalAlignment=VerticalAlignment.Top;
            output=new ResultPane();
            foreach(var item in new FrameworkElement[]{heading,actions,rule,output}) {
                Grid.SetColumnSpan(item,3);
                controls.Children.Add(item);
            }
            BuildTip();
            BuildReadingLayout();
            idleModel.Tick+=delegate {
                idleModel.Stop();
                if(translating==null && translator!=null) translator.Release();
            };
            // Postpone reflow and inference until the IME commits the composed text.
            TextCompositionManager.AddPreviewTextInputStartHandler(input,delegate {
                composing=true;
            });
            input.AddHandler(TextCompositionManager.PreviewTextInputEvent,
                new TextCompositionEventHandler(delegate {
                    if(!composing) return;
                    composing=false;
                    int version=generation;
                    Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate {
                        if(expanded && !ignore && !composing && version==generation) Edited();
                    }));
                }),true);
            // WPF performs the paste itself, retaining caret, undo and replacement semantics.
            DataObject.AddPastingHandler(input,delegate(object sender,DataObjectPastingEventArgs e){
                if(e.CommandCancelled || live || !expanded)return;
                pastePending=true;
                Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(delegate{pastePending=false;}));
            });
            input.TextChanged+=delegate {
                bool pasted=pastePending;
                pastePending=false;
                UpdateTools();
                if(expanded && !ignore) Edited(pasted);
            };
            UpdateTools();
        }
        void SpeakSource() {
            string text=input.Text.Trim();
            if(text.Length>0 && Sentence.Language(text)!="zh_en") speaker.SayText(text,false,Status);
        }
        void CopyText(string text,string label) {
            if(text.Length==0) return;
            try {Clipboard.SetText(text);Status(label+"已复制");}
            catch(System.Runtime.InteropServices.ExternalException) {Status("剪贴板正忙，请重试");}
        }
        double ActionsWidth() {
            return copyInput!=null && copyInput.Visibility==Visibility.Visible ? ToolsWidth : 42;
        }
        void UpdateTools() {
            // Keep the outgoing toolbar until it has faded out. Replacing it with
            // the lookup star at full opacity makes the first closing frame flash.
            if(returning && SheetProgress>.46)return;
            bool empty=input.Text.Length==0;
            placeholder.Visibility=empty?Visibility.Visible:Visibility.Collapsed;
            openFavorites.Visibility=!live && empty?Visibility.Visible:Visibility.Collapsed;
            lookupClear.Visibility=!live && !empty?Visibility.Visible:Visibility.Collapsed;
            closeEditor.Visibility=clearInput.Visibility=copyInput.Visibility=live?Visibility.Visible:Visibility.Collapsed;
            copyInput.IsEnabled=clearInput.IsEnabled=!empty;
            copyInput.Opacity=clearInput.Opacity=empty?.36:1;
            readInput.IsEnabled=!String.IsNullOrWhiteSpace(input.Text) && Sentence.Language(input.Text)!="zh_en";
            readInput.Opacity=Ramp(SheetProgress,.64,.97)*(readInput.IsEnabled?1:.34);
            SetFieldBounds();
        }
        void ArrangeEditor() {
            ArrangeReadingRows();
            SetFieldBounds();
        }
        void SetFieldBounds() {
            bool wide=live || (!returning && SheetProgress>0);
            centerGrid.Height=wide?sourceHeight:Bar-2;
            bool left=layout.OpensLeft && openFavorites.Visibility==Visibility.Visible;
            centerGrid.Margin=wide?new Thickness(17,0,17,0):
                new Thickness(FieldInset+(left?ActionsWidth():0),0,FieldInset+(left?0:ActionsWidth()),0);
        }
        void DrawEditor(double t,double growth,double rise) {
            // Once the outgoing controls are invisible, anchor the incoming
            // lookup row at its final screen position, just like the lens.
            if(returning && SheetProgress<=.46 && closeEditor.Visibility==Visibility.Visible)UpdateTools();
            Canvas.SetTop(controls,barY+1-rise);
            if(toast.Visibility==Visibility.Visible && live)Canvas.SetTop(toast,barY-rise+12);
            DrawSource(t);
            controls.Height=Bar-2+growth;
            double normal=returning?1-Ramp(t,.08,.46):1-Ramp(t,0,.32);
            if(returning){
                centerGrid.Opacity=normal;
                back.Margin=search.Margin=divider.Margin=new Thickness(0,rise,0,growth-rise);
            }
            orb.Opacity=search.Opacity=back.Opacity=normal;
            back.IsHitTestVisible=!live && (!returning || t<.15);
            divider.Opacity*=normal;
            double show=Ramp(t,.46,.94);
            // Fade the text underneath the incoming row first. Keep the
            // opposite edge readable through the handoff in either direction.
            bool rowNearTop=PanelRise<2*Bar;
            foreach(var item in new FrameworkElement[]{heading,rule,output}) {
                item.Visibility=t==0?Visibility.Collapsed:Visibility.Visible;
                item.Opacity=returning && (rowNearTop?item==output:item==heading)?Ramp(t,.12,.91):show;
                item.IsHitTestVisible=live && t>.6;
            }
            bool lookupRow=returning && SheetProgress<=.46;
            actions.Margin=lookupRow?new Thickness(0,rise,52,0):new Thickness(0,0,52-44*Ramp(t,.14,.64),0);
            actions.Opacity=normal+show;
            actions.IsHitTestVisible=t<.15 || (live && t>.7);
            readInput.Opacity=Ramp(t,.64,.97)*(readInput.IsEnabled?1:.34);
            if((t>0 && !returning) || live) {
                double field=Ramp(t,0,.66);
                textMotion.X+=(FieldInset-17)*(1-field);
                textMotion.Y=14+(Bar-16)*Ramp(t,0,.79);
                fieldClip.Rect=new Rect(0,0,
                    Math.Max(1,controls.Width-34-(2*(FieldInset-17)+ActionsWidth())*(1-field)),
                    29+(sourceHeight-29)*Ramp(t,.38,.97));
                centerGrid.Clip=fieldClip;
            } else textMotion.Y=returning?rise:0;
        }
        void UseLookupField(){
            input.TextWrapping=TextWrapping.NoWrap;
            input.VerticalContentAlignment=VerticalAlignment.Center;
            placeholder.Text="输入英文或中文";
            placeholder.VerticalAlignment=VerticalAlignment.Center;
        }
        void Morph(bool toLive) {
            if(live==toLive) return;
            if(toLive && returning)FinishReturn();
            live=toLive;
            if(toLive)UpdateReadingLayout(null);
            else {
                if(!returning)SetSourceMode(0);
                input.OpacityMask=null;
                if(writing){writing=false;UI.Animate(this,WritingProperty,Writing,0,185);}
            }
            editorTitle.Visibility=Visibility.Visible;
            double from=SheetProgress,to=toLive?1:0;
            if(toLive) {
                input.TextWrapping=TextWrapping.Wrap;
                input.VerticalContentAlignment=VerticalAlignment.Top;
                placeholder.Text="输入要翻译的文字";
                placeholder.VerticalAlignment=VerticalAlignment.Top;
            }else if(returning){
                UseLookupField();
                output.BeginAnimation(OpacityProperty,null);
            }
            UpdateTools();
            if(returning)DrawFrame((double)GetValue(ProgressProperty));
            var a=new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(
                Math.Max(80,(toLive?285:215)*Math.Sqrt(Math.Abs(to-from))))) {
                EasingFunction=new SineEase {EasingMode=EasingMode.EaseInOut}
            };
            a.Completed+=delegate {
                if(live!=toLive) return;
                if(!live) {
                    bool restoreHome=returning;
                    if(returning)FinishReturn();
                    else UseLookupField();
                    output.Content=null;
                    ResetReadingSpace(restoreHome);
                    UpdateTools();
                    if(restoreHome && expanded && input.Text.Length==0)LookupHome(null);
                }
            };
            BeginAnimation(SheetProperty,a);
        }
        bool Overflows(string text) {
            if(text.IndexOfAny(new[]{'\r','\n'})>=0) return true;
            double width=controls.Width-2*FieldInset-ActionsWidth()-4;
            var measure=new FormattedText(text,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
                new Typeface(input.FontFamily,input.FontStyle,input.FontWeight,input.FontStretch),
                input.FontSize,input.Foreground,scale);
            return measure.WidthIncludingTrailingWhitespace>width;
        }
        void OpenDraft(){
            HideList();choices.Clear();buttons.Clear();selection=-1;
            Morph(true);
            output.Content=ManualActions();
            output.ScrollToTop();
        }
        void ImportText(string text,bool capture,bool submit){
            if(!expanded || live || input.Text.Length!=0 || String.IsNullOrWhiteSpace(text))return;
            ++generation;++homeTicket;pendingTabs=0;firstSearch=null;
            ResetAi();CancelTranslation();ResetTrail();
            HideList();ignore=true;
            try{input.Text=text;}finally{ignore=false;}
            if(!submit && (capture || Overflows(input.Text)))OpenDraft();
            input.Focus();input.SelectAll();
            if(submit)RunLive();
            // A multi-line selection normally scrolls to its active end.
            // Start at the first line without moving the caret during later edits.
            int version=generation;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(delegate{
                if(expanded && version==generation && input.SelectionLength==input.Text.Length){
                    input.ScrollToHorizontalOffset(0);
                    input.ScrollToVerticalOffset(0);
                }
            }));
        }
        void Edited(bool pasted=false) {
            ++homeTicket;clipSuggestion=null;ResetTrail();ClearReading();
            firstSearch=null;
            ++generation;
            pendingTabs=0;
            ResetAi();
            CancelTranslation();
            speaker.Stop();Status("");
            if(composing) return;
            if(!live) {
                if(pasted && Overflows(input.Text))OpenDraft();
                else Query(false);
                return;
            }
            if(input.Text.Length==0){
                if(!returning)output.Content=null;
                ResetEditor();
                if(!returning)LookupHome(null);
                return;
            }
            UpdateReadingLayout(null);
            if(translator!=null) {idleModel.Stop();idleModel.Start();}
            output.Content=input.Text.Trim().Length>0?ManualActions():null;
            output.ScrollToTop();
        }
        void RunLive() {
            string text=input.Text.Trim();
            if(!expanded || composing || translating!=null || text.Length==0) return;
            if(!live) {
                HideList();choices.Clear();buttons.Clear();selection=-1;
                Morph(true);
            }
            idleModel.Stop();
            if(prefs.AiEnabled && (prefs.PreferAi || !Packs.Offline)) {
                armedText=text;RequestAi(text);
            } else TranslateSentence(text,Sentence.Language(text));
        }
        void ShowTranslation(UIElement content) {
            if(!live) return;
            HideTip();
            savedOutputOffset=0;
            output.Content=content;
            if(content is TranslationPage)UpdateReadingLayout((TranslationPage)content);
            output.ScrollToTop();
            output.IsEnabled=output.IsHitTestVisible=true;
            UI.Animate(output,OpacityProperty,Math.Min(.55,output.Opacity),1,160);
            idleModel.Start();
        }
        void StopTranslation() {
            ResetAi();
            pendingTabs=0;
            idleModel.Stop();
            CancelTranslation();
            if(translator!=null) translator.Release();
        }
        void ResetEditor() {
            ClearReading();
            SetPinned(false);
            temporaryHy=null;
            firstSearch=null;
            composing=false;
            StopTranslation();
            Morph(false);
        }
        void ClearSource() {
            composing=false;
            input.Clear();
            if(IsVisible) input.Focus();
        }
        void ReturnToLookup() {
            // Clear the session immediately, but let the existing result and
            // collapsed summary fade out together instead of reopening the source.
            returning=live && SheetProgress>0 && input.Text.Length!=0;
            ClearSource();
            if(live){ResetEditor();LookupHome(null);}
        }
        void FinishReturn(){
            returning=false;
            back.Margin=search.Margin=divider.Margin=new Thickness(0);
            output.Content=null;
            sourceMode=0;
            previewText.Text="";
            SetValue(SourceFoldProperty,0.0);
            BeginAnimation(SourceFoldProperty,null);
        }
    }
}
