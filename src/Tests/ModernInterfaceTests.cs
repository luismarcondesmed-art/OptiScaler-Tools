using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

internal static partial class Program
{
    sealed partial class MainWindow
    {
        // Motion, interaction states, search keys and adaptive layout. Runs against the fixture library.
        internal async Task TestModernInterface()
        {
            double width=Width,height=Height;string theme=harborPreference;
            try{await TestMotion();TestInteractionStates();TestSearchKeys();TestAdaptiveLayout();TestChangelogPage();TestInterfacePolish();CaptureModernPages();}
            finally{Motion.Override=null;UpdateMotionResources();Width=width;Height=height;harborPreference=theme;ApplyHarborTheme();gameSearch.Clear();SelectPage(4);UpdateLayout();}
        }

        async Task TestMotion()
        {
            SelectPage(4);SelectPage(1);
            Check(!Motion.Enabled&&!pages[1].HasAnimatedProperties&&pages[1].Opacity==1&&(PopupAnimation)FindResource("HarborPopupAnimation")==PopupAnimation.None,
                  "With reduced motion pages and popups change at once, in their final state");
            Motion.Override=false;ShowProgress(true);UpdateLayout();
            var runner=(FrameworkElement)progress.Template.FindName("Runner",progress);double room=host.ActualHeight;
            Check(runner.IsVisible&&!((Animatable)runner.RenderTransform).HasAnimatedProperties,"Reduced motion shows a still progress indicator");
            ShowProgress(false);UpdateLayout();
            Check(Math.Abs(host.ActualHeight-room)<0.5,"Showing progress does not move the page");

            Motion.Override=true;UpdateMotionResources();
            Check((PopupAnimation)FindResource("HarborPopupAnimation")==PopupAnimation.Fade,"Popups fade when Windows animations are on");
            SelectPage(3);
            Check(pages[3].HasAnimatedProperties&&(double)pages[3].GetAnimationBaseValue(UIElement.OpacityProperty)==1&&pages[3].Visibility==Visibility.Visible,
                  "Opening a page animates towards its final state and never owns that state");
            ShowProgress(true);
            Check(((Animatable)runner.RenderTransform).HasAnimatedProperties,"Progress runs while an operation is active");
            ShowProgress(false);
            await Task.Delay(500);PumpDispatcher();
            Check(pages[3].Opacity==1&&((TranslateTransform)pages[3].RenderTransform).Y==0,"A finished page transition leaves no offset or transparency behind");

            SelectPage(1);ShowInstallOptions(true);UpdateLayout();
            var card=proxyOptions.Children.OfType<RadioButton>().First();var press=(UIElement)card.Template.FindName("Press",card);
            card.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,0,MouseButton.Left){RoutedEvent=UIElement.PreviewMouseLeftButtonDownEvent});
            await Task.Delay(300);PumpDispatcher();
            Check(Math.Abs(((ScaleTransform)press.RenderTransform).ScaleX-0.98)<0.001,"Pressing a control scales it to 0.98");
            card.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,0,MouseButton.Left){RoutedEvent=UIElement.PreviewMouseLeftButtonUpEvent});
            await Task.Delay(300);PumpDispatcher();
            Check(((ScaleTransform)press.RenderTransform).ScaleX==1,"Releasing it returns to full size");
            Motion.Override=null;UpdateMotionResources();
        }

        void TestInteractionStates()
        {
            SelectPage(1);UpdateLayout();
            SetChoice(proxies,"dxgi");
            var cards=proxyOptions.Children.OfType<RadioButton>().ToList();
            Check(cards.Count==4&&cards.Single(x=>x.IsChecked==true).Tag.Equals("dxgi")&&cards.All(x=>AutomationProperties.GetName(x).Length>0&&AutomationProperties.GetHelpText(x).Length>0),
                  "Load method cards follow the stored choice and describe themselves to assistive technology");
            cards.Single(x=>x.Tag.Equals("winmm")).IsChecked=true;
            Check(Selected(proxies)=="winmm"&&cards.Count(x=>x.IsChecked==true)==1,"Selecting a card changes the load method used by Install");
            SetChoice(proxies,"auto");

            SelectPage(2);if(quickView.IsVisible)quickView.IsChecked=true;UpdateLayout();
            foreach(var control in new Control[]{iniTarget,iniBrowse.IsVisible?iniBrowse:(Control)iniSubject,quickView,cards[0],update})
            {
                SelectPage(control==cards[0]?1:control==update?0:2);UpdateLayout();
                control.Focus();UpdateLayout();
                var ring=control.Template.FindName("FocusRing",control) as Border;
                Check(control.IsKeyboardFocusWithin&&ring!=null&&ring.IsVisible&&ring.BorderThickness.Left==2,"Keyboard focus draws a 2 px ring on "+control.GetType().Name+" "+AutomationProperties.GetName(control));
            }

            foreach(string mode in new[]{"dark","light"})
            {
                harborPreference=mode;ApplyHarborTheme();
                foreach(string surface in new[]{"BgSurface","BgElevated","BgHover"})
                    Check(ContrastRatio(HarborSolidColor("TextPrimary"),HarborSolidColor(surface))>=4.5&&ContrastRatio(HarborSolidColor("TextMuted"),HarborSolidColor(surface))>=4.5,
                          "Text keeps 4.5:1 on "+surface+" in "+mode);
                Check(ContrastRatio(((SolidColorBrush)FindResource("HarborPrimaryForeground")).Color,harborAccent)>=4.5&&((SolidColorBrush)FindResource("Accent")).Color==harborAccent&&((SolidColorBrush)FindResource("BgHover")).Color==Token("BgHover").Color,
                      "Primary actions and the hover surface follow the "+mode+" theme");
            }

            SelectPage(4);UpdateLayout();PumpDispatcher();
            var items=gameList.Items.Cast<object>().Select(x=>gameList.ItemContainerGenerator.ContainerFromItem(x) as ListBoxItem).Where(x=>x!=null).ToList();
            Check(items.Count>1&&items.Any(x=>x.IsSelected)&&items.All(x=>Math.Abs(x.ActualHeight-items[0].ActualHeight)<0.5),"Revealing a card's actions does not change its height");
        }

        void TestSearchKeys()
        {
            Action<Key> press=key=>RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(this),0,key){RoutedEvent=Keyboard.PreviewKeyDownEvent});
            Func<IInputElement,bool> slash=target=>{var args=new TextCompositionEventArgs(Keyboard.PrimaryDevice,new TextComposition(InputManager.Current,target,"/")){RoutedEvent=TextCompositionManager.PreviewTextInputEvent};target.RaiseEvent(args);return args.Handled;};
            SelectPage(4);UpdateLayout();navigation[4].Focus();
            Check(slash(navigation[4])&&gameSearch.IsKeyboardFocused,"/ moves focus to the page search");
            Check(!slash(gameSearch),"/ stays a normal character while typing in a field");
            gameSearch.Text="no such game";UpdateLayout();
            Check(gameList.Items.Count==0&&VisualChildren<TextBlock>(gameHero).Any(x=>x.Text=="No matching games")&&heroActions.Count==1&&Convert.ToString(((Button)heroActions[0]).Content)=="Clear search",
                  "A search without results says so and offers to clear it");
            gameSearch.Focus();press(Key.Escape);
            Check(gameSearch.Text.Length==0&&gameList.Items.Count>0,"Esc clears the search and restores the list");
            SelectPage(3);UpdateLayout();navigation[3].Focus();
            Check(slash(navigation[3])&&search.IsKeyboardFocused,"/ reaches the log search too");
        }

        void TestAdaptiveLayout()
        {
            SelectPage(2);Width=3440;Height=1440;UpdateLayout();PumpDispatcher();UpdateLayout();
            Check(layoutLevel==2&&quickPane.IsVisible&&allSettings.IsVisible&&FitsClient(iniSearch)&&!quickView.IsVisible&&quickSettings.Children.Count==6,
                  "Ultrawide shows quick controls, models, profiles and every setting together");
            Check(quickSettings.Children.OfType<FrameworkElement>().All(x=>x.ActualWidth<=720.5&&x.ActualWidth>=379),"Ultrawide adds columns instead of stretching cards");
            Width=1920;Height=1080;UpdateLayout();PumpDispatcher();UpdateLayout();
            Check(layoutLevel==1&&!modelsView.IsVisible&&quickView.IsVisible&&quickSettings.Children.Count==6&&quickPane.ScrollableHeight<1,"Full HD folds models and profiles into Quick controls");
            Width=1024;Height=700;UpdateLayout();PumpDispatcher();UpdateLayout();
            Check(layoutLevel==0&&modelsView.IsVisible&&quickSettings.Children.Count==4&&quickSettings.ColumnsFor(quickSettings.ActualWidth)==2,"The minimum window returns to two columns and separate tabs");
            Check(pageSubtitles.All(x=>x.Visibility==Visibility.Collapsed),"Short windows give the subtitle's row back to the content");
        }

        // Shared edges, button roles and labels that several pages rely on.
        void TestInterfacePolish()
        {
            Width=1440;Height=900;
            foreach(string mode in new[]{"dark","light"})
            {
                harborPreference=mode;ApplyHarborTheme();SelectPage(1);UpdateLayout();
                foreach(string surface in new[]{"BgElevated","BgHover"})
                    Check(ContrastRatio(HarborSolidColor("Error"),HarborSolidColor(surface))>=4.5,"Destructive labels keep 4.5:1 on "+surface+" in "+mode);
                bool enabled=install.IsEnabled;install.IsEnabled=false;UpdateLayout();
                Check(((SolidColorBrush)install.Background).Color==((SolidColorBrush)FindResource("BgElevated")).Color,"An unavailable primary action is neutral in "+mode);
                install.IsEnabled=true;UpdateLayout();
                Check(((SolidColorBrush)install.Background).Color==harborAccent,"An available primary action uses the accent in "+mode);
                install.IsEnabled=enabled;
            }
            SelectPage(1);UpdateLayout();
            Check(VisualChildren<System.Windows.Controls.Primitives.ScrollBar>(this).Where(x=>x.IsVisible&&x.Orientation==Orientation.Vertical).All(x=>x.ActualWidth<=10),"Scroll bars stay thin");
            SelectPage(3);UpdateLayout();
            Check(logsMore.IsVisible&&logsMore.ContextMenu.Items.OfType<MenuItem>().Select(x=>Convert.ToString(x.Header)).SequenceEqual(new[]{"Open logs folder","Open last result","Open usage report"})&&VisualChildren<TextBlock>(loadLogSession).Any(x=>x.Text=="Load"),
                  "Activity commands have visible labels");
        }

        void CaptureModernPages()
        {
            var game=gameList.Items.OfType<InstalledGame>().First(x=>File.Exists(Path.Combine(x.Folder,"OptiScaler.ini")));
            SelectApplicationIni(Path.Combine(game.Folder,"OptiScaler.ini"));if(logRows.Count<20&&logFiles.Items.Count>0){logFiles.SelectedIndex=0;LoadLog();}
            logRows.Add(new UiLogRow{Time="12:00:00",Level="WARN",Code="W_FIXTURE",Message="Fixture warning"});logRows.Add(new UiLogRow{Time="12:00:01",Level="ERROR",Code="E_FIXTURE",Message="Fixture error"});
            foreach(string mode in new[]{"dark","light"})
            {
                harborPreference=mode;ApplyHarborTheme();
                foreach(var size in new[]{new Size(3440,1440),new Size(1440,900),new Size(1024,700)})
                {
                    Width=size.Width;Height=size.Height;UpdateLayout();
                    foreach(int page in new[]{2,3})
                    {
                        SelectPage(page);if(page==2)fullView.IsChecked=true;if(page==3&&visibleRows.Count>0)logs.ScrollIntoView(visibleRows.Last());
                        UpdateLayout();PumpDispatcher();
                        Check(page==2?rawEditors.Values.All(x=>x.ActualWidth>=150):visibleRows.Count>0&&!emptyLogs.IsVisible,(page==2?"All settings":"Activity logs")+" stay readable at "+size.Width+" in "+mode);
                        Capture(Path.Combine(CaptureDir,"modern-"+page+"-"+mode+"-"+size.Width+".png"));
                    }
                    if(size.Width==3440)foreach(string action in new[]{"update","configure","installation"}){OpenGameAction(game,action);UpdateLayout();PumpDispatcher();Capture(Path.Combine(CaptureDir,"modern-game-"+action+"-"+mode+"-3440.png"));}
                    ShowGameLibrary();UpdateLayout();PumpDispatcher();Capture(Path.Combine(CaptureDir,"modern-4-"+mode+"-"+size.Width+".png"));
                }
            }
            quickView.IsChecked=true;
        }
    }
}
