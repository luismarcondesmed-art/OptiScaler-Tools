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
        internal readonly List<string> confirmations=new List<string>();

        // A short, themed confirmation for actions that change game files or the library.
        bool ConfirmAction(string title,string message,string confirmLabel,bool destructive=false)
        {
            if(TestMode){confirmations.Add(title);return confirmAnswer==null||confirmAnswer(title);}
            bool accepted=false;
            var dialog=BuildConfirmDialog(title,message,confirmLabel,destructive,result=>accepted=result);
            dialog.ShowDialog();
            return accepted;
        }

        internal Window BuildConfirmDialog(string title,string message,string confirmLabel,bool destructive,Action<bool> done)
        {
            var dialog=new Window{Owner=IsLoaded?this:null,Title=title,Width=480,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,
                ShowInTaskbar=false,WindowStartupLocation=IsLoaded?WindowStartupLocation.CenterOwner:WindowStartupLocation.CenterScreen,
                Background=Token("BgPrimary"),Foreground=Token("TextPrimary"),FontFamily=FontFamily,FontSize=14,Resources=Resources};
            System.Windows.Media.TextOptions.SetTextFormattingMode(dialog,System.Windows.Media.TextFormattingMode.Ideal);
            dialog.SourceInitialized+=(s,e)=>ApplyWindowChrome(dialog);
            var body=Column();
            var heading=SectionHeading(title,destructive?"":"",17);heading.Margin=new Thickness(0,0,0,10);body.Children.Add(heading);
            var text=MutedText(message,14);text.Margin=new Thickness(0,0,0,20);AutomationProperties.SetName(text,message);body.Children.Add(text);
            var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
            var cancel=new Button{Content="Cancel",Style=(Style)FindResource("Quiet"),IsCancel=true,Padding=new Thickness(16,8,16,8),Margin=new Thickness(0,0,8,0),MinWidth=96};
            var confirm=new Button{Content=confirmLabel,Style=(Style)FindResource("Primary"),Padding=new Thickness(16,8,16,8),MinWidth=120,
                IsDefault=!destructive};
            AutomationProperties.SetName(cancel,"Cancel");AutomationProperties.SetName(confirm,confirmLabel);
            bool answered=false;
            cancel.Click+=(s,e)=>{answered=true;done(false);dialog.Close();};
            confirm.Click+=(s,e)=>{answered=true;done(true);dialog.Close();};
            dialog.Closed+=(s,e)=>{if(!answered)done(false);};
            // Destructive actions start on Cancel so Enter does not remove anything by accident.
            dialog.Loaded+=(s,e)=>(destructive?cancel:confirm).Focus();
            buttons.Children.Add(cancel);buttons.Children.Add(confirm);body.Children.Add(buttons);
            var frame=new Border{Padding=new Thickness(24,20,24,20),Child=body};
            frame.SetResourceReference(Border.BackgroundProperty,"BgPrimary");
            dialog.Content=frame;
            return dialog;
        }
    }
}
