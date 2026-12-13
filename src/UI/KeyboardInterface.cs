using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

internal static partial class Program {
    sealed partial class MainWindow {
        void ConfigureKeyboard(){
            PreviewKeyDown+=HandleKeyboard;
            status.ToolTip="Tab / Shift+Tab: move focus · Enter / Space: activate · Ctrl+F: search · Ctrl+S: save INI · Alt+1–5: pages · Ctrl+B: navigation pane · Esc: back · F1: shortcuts";
            gameList.KeyDown+=(s,e)=>{
                if(e.Key==Key.Enter&&!busy&&e.OriginalSource is ListBoxItem&&gameList.SelectedItem!=null){
                    e.Handled=true;OpenGameAction(SelectedGame(),"update");
                }
            };
        }
        void HandleKeyboard(object sender,KeyEventArgs e){
            Key key=e.Key==Key.System?e.SystemKey:e.Key;
            ModifierKeys modifiers=Keyboard.Modifiers;
            if(key==Key.F1){
                e.Handled=true;
                MessageBox.Show(this,"Tab / Shift+Tab — Move between controls\nArrow keys — Select games and options\nEnter / Space — Activate the focused button\nEnter in SteamGridDB search — Search games\nCtrl+F — Focus the current page's search\nCtrl+S — Save INI changes in the editor\nAlt+1 — Library\nAlt+2 — Components (packages)\nAlt+3 — Install\nAlt+4 — Configuration\nAlt+5 — Activity logs\nEsc — Return from a game action\nCtrl+B — Expand or collapse navigation\nAlt+F4 — Close the application","Keyboard shortcuts",MessageBoxButton.OK,MessageBoxImage.Information);return;
            }
            if(modifiers==ModifierKeys.Control&&key==Key.B){
                e.Handled=true;ToggleSidebar();return;
            }
            if(busy)return;
            if(modifiers==ModifierKeys.Alt&&key>=Key.D1&&key<=Key.D5){
                e.Handled=true;int[] order={4,0,1,2,3};int target=order[(int)key-(int)Key.D1];SelectPage(target);navigation[target].Focus();return;
            }
            if(modifiers==ModifierKeys.Control&&key==Key.S&&pageIndex==2){
                e.Handled=true;if(saveIni.IsEnabled)saveIni.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));return;
            }
            if(modifiers==ModifierKeys.Control&&key==Key.F){
                TextBox target=null;
                if(pageIndex==4&&gameAction==null)target=gameSearch;
                else if(pageIndex==2){fullView.IsChecked=true;target=iniSearch;}
                else if(pageIndex==3)target=search;
                if(target!=null){e.Handled=true;target.Focus();target.SelectAll();}return;
            }
            if(key==Key.Escape&&modifiers==ModifierKeys.None&&pageIndex==4&&gameAction!=null){
                var combo=Keyboard.FocusedElement as ComboBox;
                if(combo!=null&&combo.IsDropDownOpen)return;
                e.Handled=true;ShowGameLibrary();gameList.Focus();
            }
        }
    }
}
