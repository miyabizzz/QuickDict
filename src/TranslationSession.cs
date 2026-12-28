using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Threading;

namespace QuickDict {
    sealed partial class Floating {
        const string PinIcon="M14 3 L21 10 M15 4 L9 9 L5 9 L15 19 L15 15 L20 9 M10 14 L3 21";
        bool pinned,parked;
        double savedOutputOffset,savedInputOffset;
        int parkedAt;
        readonly DispatcherTimer sessionTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(60)};
        void SetPinned(bool value){
            bool changed=pinned!=value;
            pinned=value;
            if(pinButton==null)return;
            var icon=UI.Icon(PinIcon,20,UI.Ink);
            if(pinned){
                ((System.Windows.Controls.Canvas)icon.Child).Children.Add(new System.Windows.Shapes.Path{
                    Data=System.Windows.Media.Geometry.Parse("M15 4 L9 9 L5 9 L15 19 L15 15 L20 9 Z"),Fill=UI.Ink});
            }
            pinButton.Content=icon;
            string label=pinned?"取消固定":"固定窗口";
            pinButton.ToolTip=label;AutomationProperties.SetName(pinButton,label);
            if(changed)UpdatePin();
        }
        void LostWindowFocus(){
            if(!expanded || (live && pinned))return;
            ParkAndFold();
        }
        void StartSessionTimer(){
            parkedAt=Environment.TickCount;
            sessionTimer.Start();
        }
        void ParkAndFold(){
            if(live && input.Text.Length!=0){
                // Retain this editor and its request ID. No second translation on resume.
                savedInputOffset=input.VerticalOffset;
                savedOutputOffset=output.VerticalOffset;
                parked=true;
                if(!(orbWindow??this).capturing)StartSessionTimer();
            }
            Fold();
        }
        void ResumeSession(){
            if(!parked)return;
            if(sessionTimer.IsEnabled && unchecked((uint)(Environment.TickCount-parkedAt))>=60000){DiscardSession();return;}
            parked=false;
            sessionTimer.Stop();
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(delegate{
                if(!expanded || !live || closed)return;
                input.ScrollToVerticalOffset(savedInputOffset);
                output.ScrollToVerticalOffset(savedOutputOffset);
            }));
        }
        void DiscardSession(){
            if(!parked)return;
            parked=false;sessionTimer.Stop();
            ++generation;
            ResetEditor();
            ignore=true;
            try{input.Clear();output.Content=null;}finally{ignore=false;}
            UpdateTools();
        }
    }
}
