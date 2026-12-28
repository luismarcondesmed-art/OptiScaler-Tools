using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

internal static partial class Program
{
    sealed partial class MainWindow
    {
        // Automated runs never block on a dialog: they record the request and use this answer.
        internal Func<string,bool> confirmAnswer;
        internal Func<string,int> choiceAnswer;
        internal readonly List<string> confirmations=new List<string>();
        internal readonly List<string> notices=new List<string>();

        internal sealed class DialogButton
        {
            internal string Label;internal int Result;internal string Style="Quiet";internal bool IsDefault,IsCancel,Focused;internal Action Run;
        }

        static string DialogGlyph(string kind)
        {
            return kind=="error"?"":kind=="warning"?"":kind=="destructive"?"":kind=="info"?"":"";
        }

        static string DialogToken(string kind)
        {
            return kind=="error"||kind=="destructive"?"Error":kind=="warning"?"Warning":kind=="info"?"Info":"TextMuted";
        }

        // A short, themed confirmation for actions that change game files or the library.
        bool ConfirmAction(string title,string message,string confirmLabel,bool destructive=false)
        {
            if(TestMode){confirmations.Add(title);return confirmAnswer==null||confirmAnswer(title);}
            bool accepted=false;
            var dialog=BuildConfirmDialog(title,message,confirmLabel,destructive,result=>accepted=result);
            dialog.ShowDialog();
            return accepted;
        }

        // Three-way question: 1 = primary, 2 = secondary, 0 = cancel (Esc or closing the window).
        int AskChoice(string title,string message,string primaryLabel,string secondaryLabel,string kind="question")
        {
            if(TestMode){confirmations.Add(title);return choiceAnswer==null?0:choiceAnswer(title);}
            int answer=0;
            var dialog=BuildDialog(title,message,kind,new[]{
                new DialogButton{Label="Cancel",Result=0,IsCancel=true},
                new DialogButton{Label=secondaryLabel,Result=2},
                new DialogButton{Label=primaryLabel,Result=1,Style="Primary",IsDefault=true,Focused=true}
            },result=>answer=result);
            dialog.ShowDialog();
            return answer;
        }

        // Themed replacement for an information or error message box.
        void ShowNotice(string title,string message,string kind="info",string details=null,bool offerLogs=false)
        {
            if(TestMode){notices.Add(title);return;}
            var buttons=new List<DialogButton>();
            if(details!=null)buttons.Add(new DialogButton{Label="Copy details",Result=-1,Run=()=>{try{Clipboard.SetText(title+Environment.NewLine+message+Environment.NewLine+details);}catch(System.Runtime.InteropServices.ExternalException){}}});
            if(offerLogs)buttons.Add(new DialogButton{Label="Open logs",Result=-1,Run=()=>{try{System.IO.Directory.CreateDirectory(LogsRoot);Shell(LogsRoot);}catch(Exception){}}});
            buttons.Add(new DialogButton{Label="Close",Result=0,Style="Primary",IsDefault=true,IsCancel=true,Focused=true});
            BuildDialog(title,details==null?message:message+"\n\n"+details,kind,buttons.ToArray(),result=>{}).ShowDialog();
        }

        internal Window BuildConfirmDialog(string title,string message,string confirmLabel,bool destructive,Action<bool> done)
        {
            // Destructive actions start on Cancel so Enter does not remove anything by accident.
            return BuildDialog(title,message,destructive?"destructive":"question",new[]{
                new DialogButton{Label="Cancel",Result=0,IsCancel=true,Focused=destructive},
                new DialogButton{Label=confirmLabel,Result=1,Style=destructive?"Destructive":"Primary",IsDefault=!destructive,Focused=!destructive}
            },result=>done(result==1));
        }

        internal Window BuildDialog(string title,string message,string kind,DialogButton[] buttons,Action<int> done)
        {
            // A dialog opened from another dialog (for example Settings) stays above it.
            Window owner=null;if(Application.Current!=null)foreach(Window open in Application.Current.Windows)if(open.IsActive&&open.IsVisible)owner=open;
            if(owner==null&&IsLoaded)owner=this;
            var dialog=new Window{Owner=owner,Title=title,Width=500,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,
                ShowInTaskbar=false,WindowStartupLocation=owner!=null?WindowStartupLocation.CenterOwner:WindowStartupLocation.CenterScreen,
                Background=Token("BgPrimary"),Foreground=Token("TextPrimary"),FontFamily=FontFamily,FontSize=14,Resources=Resources};
            System.Windows.Media.TextOptions.SetTextFormattingMode(dialog,System.Windows.Media.TextFormattingMode.Ideal);
            dialog.SourceInitialized+=(s,e)=>ApplyWindowChrome(dialog);
            var body=Column();
            var heading=new DockPanel{Margin=new Thickness(0,0,0,12)};
            // The icon carries the message's meaning in shape and in its semantic colour.
            var icon=new TextBlock{Text=DialogGlyph(kind),FontFamily=SidebarIconFont,FontSize=20,Margin=new Thickness(0,0,12,0),VerticalAlignment=VerticalAlignment.Center};
            icon.SetResourceReference(TextBlock.ForegroundProperty,DialogToken(kind));AutomationProperties.SetName(icon,kind=="error"?"Error":kind=="warning"||kind=="destructive"?"Warning":kind=="info"?"Information":"Question");
            heading.Children.Add(icon);heading.Children.Add(StrongText(title,18));body.Children.Add(heading);
            var text=MutedText(message,14);text.Margin=new Thickness(32,0,0,20);AutomationProperties.SetName(text,message);body.Children.Add(text);
            var row=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};
            bool answered=false;Button focus=null;
            foreach(var spec in buttons)
            {
                var button=new Button{Content=spec.Label,Style=(Style)FindResource(spec.Style),IsCancel=spec.IsCancel,IsDefault=spec.IsDefault,
                    Padding=new Thickness(16,8,16,8),Margin=new Thickness(8,0,0,0),MinWidth=spec.Style=="Quiet"?96:120};
                AutomationProperties.SetName(button,spec.Label);
                var current=spec;
                button.Click+=(s,e)=>{if(current.Run!=null){current.Run();if(current.Result<0)return;}answered=true;done(current.Result);dialog.Close();};
                if(spec.Focused)focus=button;
                row.Children.Add(button);
            }
            dialog.Closed+=(s,e)=>{if(!answered)done(0);};
            dialog.Loaded+=(s,e)=>{if(focus!=null)focus.Focus();};
            body.Children.Add(row);
            var frame=new Border{Padding=new Thickness(24,20,24,20),Child=body};
            frame.SetResourceReference(Border.BackgroundProperty,"BgPrimary");
            dialog.Content=frame;AnimateDialog(dialog,body);
            return dialog;
        }
    }
}
