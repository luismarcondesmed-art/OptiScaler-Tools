using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

internal static partial class Program {
    sealed partial class MainWindow {
        void ConfigureKeyboard(){
            PreviewKeyDown+=HandleKeyboard;PreviewTextInput+=(s,e)=>{if(e.Text=="/"&&!busy&&!(Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase)&&!(Keyboard.FocusedElement is PasswordBox)&&FocusPageSearch())e.Handled=true;};
            status.ToolTip="Tab / Shift+Tab: move focus · Enter / Space: activate · / or Ctrl+F: search · Ctrl+S: save INI · Alt+1–6: pages · Ctrl+B: game list · Esc: back · F1: shortcuts";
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
                ShowNotice("Keyboard shortcuts","Tab / Shift+Tab — Move between controls\nArrow keys — Select games and options\nEnter / Space — Activate the focused button\nEnter in SteamGridDB search — Search games\n/ or Ctrl+F — Focus the current page's search\nEsc in a search — Clear it\nCtrl+S — Save INI changes in the editor\nAlt+1 — Games\nAlt+2 — Components (packages)\nAlt+3 — Add a game\nAlt+4 — INI editor\nAlt+5 — Activity\nAlt+6 — OptiScaler changelog\nEsc — Return from a game action\nCtrl+B — Show or hide the game list\nShift+F10 — Commands for the selected game\nAlt+F4 — Close the application");return;
            }
            if(modifiers==ModifierKeys.Control&&key==Key.B){
                e.Handled=true;ToggleGamePane();return;
            }
            if(busy)return;
            if(modifiers==ModifierKeys.Alt&&key>=Key.D1&&key<=Key.D6){
                e.Handled=true;int[] order={4,0,1,2,3,5};int target=order[(int)key-(int)Key.D1];SelectPage(target);
                // Pages without a place in the top bar take the focus themselves.
                if(!navigation[target].Focus()){UpdateLayout();pages[target].MoveFocus(new TraversalRequest(FocusNavigationDirection.First));}return;
            }
            if(modifiers==ModifierKeys.Control&&key==Key.S&&pageIndex==2){
                e.Handled=true;if(saveIni.IsEnabled)saveIni.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));return;
            }
            if(modifiers==ModifierKeys.Control&&key==Key.F){
                if(FocusPageSearch())e.Handled=true;return;
            }
            if(key==Key.Escape&&modifiers==ModifierKeys.None){
                var box=Keyboard.FocusedElement as TextBox;
                if(box!=null&&(box==gameSearch||box==iniSearch||box==search||box==changelogSearch)&&box.Text.Length>0){e.Handled=true;box.Clear();return;}
            }
            if(key==Key.Escape&&modifiers==ModifierKeys.None&&pageIndex==4&&gameAction!=null){
                var combo=Keyboard.FocusedElement as ComboBox;
                if(combo!=null&&combo.IsDropDownOpen)return;
                e.Handled=true;ShowGameLibrary();gameList.Focus();
            }
        }
        // The one search field of the current page, shared by "/" and Ctrl+F.
        bool FocusPageSearch(){
            TextBox target=null;
            if(pageIndex==4&&gameAction==null){if(gamePaneHidden)ToggleGamePane();target=gameSearch;}
            else if(pageIndex==2){fullView.IsChecked=true;target=iniSearch;}
            else if(pageIndex==3)target=search;
            else if(pageIndex==ChangelogPage)target=changelogSearch;
            if(target==null)return false;
            UpdateLayout();target.Focus();target.SelectAll();return true;
        }
    }
}
