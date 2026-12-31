using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

internal static partial class Program
{
    sealed partial class MainWindow
    {
        const double TopBarHeight = 48;
        // Room Windows needs for its own minimise, maximise and close buttons.
        const double CaptionButtonsWidth = 146;
        // Components (page 0) opens from Settings and Add a game (page 1) from the game list. Their items stay in the
        // radio group, hidden, so SelectPage treats every page alike.
        static readonly int[] NavigationOrder = { 4, 5, 2, 3 };
        static readonly string[] PageLabels = { "Components", "Add a game", "INI editor", "Activity", "Games", "Changelog" };
        static readonly string[] PageGlyphs = { "\uE74C", "\uE710", "\uE9E9", "\uE81C", "\uE7FC", "\uE789" };
        static readonly string[] PageShortcuts = { "Alt+2", "Alt+3", "Alt+4", "Alt+5", "Alt+1", "Alt+6" };
        static readonly FontFamily IconFont = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

        readonly DockPanel topBar = new DockPanel { Height = TopBarHeight, LastChildFill = false };
        readonly StackPanel navigationItems = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        FrameworkElement gamePane;
        GridSplitter gamePaneDivider;
        Button paneToggle;
        Image appMark;
        double gamePaneWidth = 304;
        bool gamePaneHidden;

        // The top bar is the window's title bar: pages on the left, app-wide commands on the right.
        void BuildTopBar()
        {
            canvas.ColumnDefinitions[0].Width = new GridLength(0);
            canvas.ColumnDefinitions.Add(new ColumnDefinition());
            canvas.RowDefinitions[0].Height = GridLength.Auto;
            Grid.SetColumnSpan(topBar, 2);

            // One slot: the list button on the library, the app's icon elsewhere, so the pages never shift.
            var lead = new Grid { Width = 44, Margin = new Thickness(8, 0, 4, 0) };
            paneToggle = new Button { Content = IconGlyph("\uE700"), Style = (Style)FindResource("IconCommand"), Width = 40, VerticalAlignment = VerticalAlignment.Center };
            paneToggle.Click += (s,e) => ToggleGamePane();
            AutomationProperties.SetAcceleratorKey(paneToggle, "Ctrl+B");
            appMark = new Image { Source = Icon, Width = 18, Height = 18, Visibility = Visibility.Collapsed };
            lead.Children.Add(paneToggle);
            lead.Children.Add(appMark);
            topBar.Children.Add(lead);

            for (int i = 0; i < PageLabels.Length; i++)
            {
                int index = i;
                var item = new RadioButton
                {
                    GroupName = "Navigation",
                    Style = (Style)FindResource("TopNavItem"),
                    ToolTip = PageLabels[i] + "  (" + PageShortcuts[i] + ")"
                };
                TextBlock label;
                item.Content = NavigationContent(PageGlyphs[i], PageLabels[i], out label);
                AutomationProperties.SetName(item, PageLabels[i]);
                AutomationProperties.SetAcceleratorKey(item, PageShortcuts[i]);
                item.Checked += (s,e) => SelectPage(index);
                item.Click += (s,e) =>
                {
                    if (index == 4 && gameAction != null && !busy) ShowGameLibrary();
                    if (index == 2 && !busy) OpenEditorForSelectedGame();
                };
                navigation.Add(item);
            }
            foreach (int page in NavigationOrder.Concat(new[] { 0, 1 }))
            {
                if (!NavigationOrder.Contains(page)) navigation[page].Visibility = Visibility.Collapsed;
                navigationItems.Children.Add(navigation[page]);
            }
            navigationItems.PreviewKeyDown += NavigateTopBar;
            AutomationProperties.SetName(navigationItems, "Pages");

            var commands = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            commands.Children.Add(BuildAppUpdateButton());
            TextBlock settingsLabel;
            var settings = MakeButton("Settings", OpenApplicationSettings, "TopBarAction");
            settings.Content = NavigationContent("\uE713", "Settings", out settingsLabel);
            settings.Margin = new Thickness(0);
            AutomationProperties.SetName(settings, "Settings");
            commands.Children.Add(settings);
            DockPanel.SetDock(commands, Dock.Right);
            // In this order Tab goes from the list button to the pages, then to the commands.
            topBar.Children.Add(navigationItems);
            topBar.Children.Add(commands);

            // Everything else in the bar drags the window.
            foreach (var control in new UIElement[] { paneToggle, navigationItems, commands })
                System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(control, true);
            canvas.Children.Add(topBar);
            StateChanged += (s,e) => FitMaximizedWindow();
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern int GetSystemMetrics(int index);

        // Windows draws its caption buttons under the content, so they only show where nothing is painted. Without the
        // window material the canvas is solid: then the regular title bar stays and the pages sit right below it.
        void ApplyTopBar(bool overMaterial)
        {
            bool joined = System.Windows.Shell.WindowChrome.GetWindowChrome(this) != null;
            if (overMaterial != joined)
                System.Windows.Shell.WindowChrome.SetWindowChrome(this, overMaterial ? new System.Windows.Shell.WindowChrome
                {
                    CaptionHeight = TopBarHeight, GlassFrameThickness = new Thickness(-1), CornerRadius = new CornerRadius(0),
                    ResizeBorderThickness = new Thickness(6), UseAeroCaptionButtons = true
                } : null);
            topBar.Margin = new Thickness(0, 0, overMaterial ? CaptionButtonsWidth : 8, 0);
            FitMaximizedWindow();
        }

        // A maximised window reaches past the screen by its frame; with the frame gone, the content has to give that back.
        void FitMaximizedWindow()
        {
            bool over = WindowState == WindowState.Maximized && System.Windows.Shell.WindowChrome.GetWindowChrome(this) != null;
            var source = PresentationSource.FromVisual(this);
            double scale = source == null || source.CompositionTarget == null ? 1 : source.CompositionTarget.TransformFromDevice.M11;
            canvas.Margin = new Thickness(over ? (GetSystemMetrics(32) + GetSystemMetrics(92)) * scale : 0);
        }

        TextBlock IconGlyph(string glyph)
        {
            var icon = new TextBlock
            {
                Text = glyph, FontFamily = IconFont, FontSize = 16,
                TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };
            icon.SetBinding(TextBlock.ForegroundProperty, ControlForeground());
            return icon;
        }

        static Binding ControlForeground()
        {
            return new Binding("Foreground")
            {
                RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Control), 1)
            };
        }

        FrameworkElement NavigationContent(string glyph, string title, out TextBlock label)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var icon = IconGlyph(glyph);
            icon.Margin = new Thickness(0, 0, 8, 0);
            row.Children.Add(icon);
            label = new TextBlock { Text = title, FontSize = 14, VerticalAlignment = VerticalAlignment.Center };
            label.SetBinding(TextBlock.ForegroundProperty, ControlForeground());
            row.Children.Add(label);
            return row;
        }

        bool OnGameLibrary { get { return pageIndex == 4 && (libraryHome == null || libraryHome.Visibility == Visibility.Visible); } }

        void ToggleGamePane()
        {
            if (!OnGameLibrary) return;
            gamePaneHidden = !gamePaneHidden;
            ArrangeGamePane();
            UpdateContentBackdrop();
            if (!gamePaneHidden) Motion.Fade(gamePane, Motion.Normal);
            else if (gameList.IsKeyboardFocusWithin || gameSearch.IsKeyboardFocusWithin) paneToggle.Focus();
        }

        // The game list belongs to the library. Every other page uses the full width.
        void ArrangeGamePane()
        {
            if (gamePane == null) return;
            bool library = OnGameLibrary, show = library && !gamePaneHidden;
            var column = canvas.ColumnDefinitions[0];
            if (gamePane.Visibility == Visibility.Visible && column.Width.Value > 0) gamePaneWidth = column.Width.Value;
            column.MinWidth = show ? 264 : 0;
            column.MaxWidth = show ? 480 : double.PositiveInfinity;
            column.Width = new GridLength(show ? gamePaneWidth : 0);
            gamePane.Visibility = gamePaneDivider.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            contentLayer.CornerRadius = new CornerRadius(show ? 10 : 0, 0, 0, 0);
            contentLayer.BorderThickness = new Thickness(show ? 1 : 0, 1, 0, 0);
            paneToggle.Visibility = library ? Visibility.Visible : Visibility.Collapsed;
            appMark.Visibility = library ? Visibility.Collapsed : Visibility.Visible;
            string action = gamePaneHidden ? "Show game list" : "Hide game list";
            paneToggle.ToolTip = action + "  (Ctrl+B)";
            AutomationProperties.SetName(paneToggle, action);
        }

        static int NavigationTarget(int current, Key key)
        {
            int count = NavigationOrder.Length, offset = Array.IndexOf(NavigationOrder, current);
            switch (key)
            {
                case Key.Left: return NavigationOrder[(offset + count - 1) % count];
                case Key.Right: return NavigationOrder[(offset + 1) % count];
                case Key.Home: return NavigationOrder[0];
                case Key.End: return NavigationOrder[count - 1];
                default: return current;
            }
        }

        void NavigateTopBar(object sender, KeyEventArgs e)
        {
            int index = navigation.IndexOf(Keyboard.FocusedElement as RadioButton);
            if (index < 0 || Keyboard.Modifiers != ModifierKeys.None) return;
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                if (!busy) SelectPage(index);
            }
            else if (e.Key == Key.Left || e.Key == Key.Right || e.Key == Key.Home || e.Key == Key.End)
            {
                e.Handled = true;
                navigation[NavigationTarget(index, e.Key)].Focus();
            }
        }

        bool FitsClient(FrameworkElement element)
        {
            if(!element.IsVisible||element.ActualHeight<=0||element.ActualWidth<=0)return false;
            var position=element.TranslatePoint(new Point(),canvas);
            return position.X>=0&&position.Y>=0&&position.X+element.ActualWidth<=canvas.ActualWidth+1
                && position.Y+element.ActualHeight<=canvas.ActualHeight+1;
        }

        internal void TestFluentNavigation()
        {
            double originalWidth = Width, originalHeight = Height;
            string originalTheme = harborPreference;
            try
            {
                var visible = navigationItems.Children.OfType<RadioButton>().Where(x=>x.Visibility==Visibility.Visible).Select(AutomationProperties.GetName).ToArray();
                Check(visible.SequenceEqual(new[]{"Games","Changelog","INI editor","Activity"}) && navigation.Count == 6,
                      "The top bar shows four pages; Components opens from Settings and Add a game from the game list");
                for (int i = 0; i < navigation.Count; i++)
                {
                    var peer = System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(navigation[i]);
                    Check(peer.GetName() == PageLabels[i]
                        && peer.GetAcceleratorKey() == PageShortcuts[i], "Automation exposes " + PageLabels[i] + " and its shortcut");
                }
                var chrome = System.Windows.Shell.WindowChrome.GetWindowChrome(this);
                Check((chrome != null) == harborMica && (chrome == null || (chrome.UseAeroCaptionButtons && chrome.CaptionHeight == TopBarHeight && topBar.Margin.Right >= 138))
                    && System.Windows.Shell.WindowChrome.GetIsHitTestVisibleInChrome(navigationItems), "The top bar joins the title bar, keeps the Windows buttons clear and stays clickable");

                Width = 1440;
                UpdateLayout();
                SelectPage(4);
                Check(paneToggle.Focus() && paneToggle.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)) &&
                    navigation[4].IsKeyboardFocused, "Tab moves from the list button to the active page");
                var source = PresentationSource.FromVisual(navigation[4]);
                Action<int,Key> press = (page,key) => navigation[page].RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
                press(4, Key.Right);
                Check(navigation[5].IsKeyboardFocused && pageIndex == 4, "Right moves focus in visual order and leaves the current page active");
                press(5, Key.Enter);
                Check(pageIndex == 5 && navigation[5].IsChecked == true, "Enter opens the focused page");
                press(5, Key.End);
                Check(navigation[3].IsKeyboardFocused, "End moves keyboard focus to Activity");
                press(3, Key.Right);
                Check(navigation[4].IsKeyboardFocused, "Right wraps from the last page to the first");

                Width = MinWidth;
                appUpdateButton.Visibility = Visibility.Visible;appUpdateLabel.Text = "Update to 99.99.99";
                UpdateLayout();PumpDispatcher();
                double rightmost = navigation[3].TranslatePoint(new Point(navigation[3].ActualWidth, 0), canvas).X;
                Check(NavigationOrder.All(x=>FitsClient(navigation[x])) && rightmost <= appUpdateButton.TranslatePoint(new Point(), canvas).X,
                      "Pages, the app update and Settings fit side by side at the minimum width");
                appUpdateButton.Visibility = Visibility.Collapsed;

                SelectPage(4);UpdateLayout();
                Check(gamePane.IsVisible && gamePane.ActualWidth >= 264 && host.ActualWidth > 600, "The library shows the game list beside the selected game, also at the minimum width");
                ToggleGamePane();UpdateLayout();
                Check(!gamePane.IsVisible && canvas.ColumnDefinitions[0].ActualWidth < 1 && AutomationProperties.GetName(paneToggle) == "Show game list", "Hiding the game list gives its width to the game and names the way back");
                Capture(System.IO.Path.Combine(CaptureDir, "interface-game-list-hidden.png"));
                SelectPage(3);SelectPage(4);UpdateLayout();
                Check(!gamePane.IsVisible, "The hidden game list stays hidden while changing pages");
                Check(FocusPageSearch() && gamePane.IsVisible && gameSearch.IsKeyboardFocused, "Searching brings the game list back");
                SelectPage(3);UpdateLayout();
                Check(!gamePane.IsVisible && Math.Abs(host.ActualWidth - canvas.ActualWidth) < 2 && appMark.IsVisible, "Other pages use the full width");

                Height=MinHeight;
                SelectPage(0);UpdateLayout();PumpDispatcher();
                Check(FitsClient(update)&&FitsClient(activity),
                      "Package actions and activity fit together at the minimum window size");
                SelectPage(ChangelogPage);UpdateLayout();
                Check(changelogList.ActualWidth>500,"The changelog has its full width the first time it opens");
                SelectPage(1);UpdateLayout();PumpDispatcher();
                Check(FitsClient(gamePath)&&FitsClient(install)&&!packages.IsVisible&&!proxyOptions.IsVisible,
                      "Adding a game asks only for the game; the other choices have defaults");
                ShowInstallOptions(true);UpdateLayout();PumpDispatcher();
                Check(FitsClient(packages)&&FitsClient(proxyOptions)&&FitsClient(install),
                      "Advanced options show package and load method without page scrolling");
                ShowInstallOptions(false);
                SelectPage(2);quickView.IsChecked=true;UpdateLayout();PumpDispatcher();
                Check(quickPane.ScrollableHeight<1&&FitsClient(saveIni)&&FitsClient(iniSubject),
                      "Quick configuration and its fixed actions fit at the minimum window size");
                modelsView.IsChecked=true;UpdateLayout();
                Check(VisualChildren<Button>(pages[2]).Any(x=>x.IsVisible&&Convert.ToString(x.Content)=="Save profile"),
                      "Models and profiles remain directly accessible in their own tab");
                quickView.IsChecked=true;
                SelectPage(3);UpdateLayout();PumpDispatcher();
                Check(FitsClient(logFiles)&&FitsClient(loadLogSession)&&FitsClient(search)&&
                    Math.Abs(search.TranslatePoint(new Point(),canvas).Y-logFiles.TranslatePoint(new Point(),canvas).Y)<2,
                      "Log sessions, severity and search share one fixed command row");
                var loadPeer=System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(loadLogSession);
                var logsPeer=System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(logs);
                Check(loadPeer.GetName()=="Load log session"&&loadLogSession.Focusable&&logsPeer.GetName()=="Activity log events",
                      "The icon-only log command and event table expose accessible names");

                Keyboard.ClearFocus();
                string folder = CaptureDir;
                foreach (string theme in new[] { "dark", "light" })
                {
                    harborPreference = theme;
                    ApplyHarborTheme();
                    foreach (var size in new[] { new Size(3440,1440), new Size(1920,1080), new Size(1440,900), new Size(1024,768) })
                    {
                        Width = size.Width;Height = size.Height;
                        foreach (int page in new[] { 4, 0, 1, 2, 3, 5 })
                        {
                            SelectPage(page);
                            UpdateLayout();PumpDispatcher();
                            Capture(System.IO.Path.Combine(folder, "fluent-" + page + "-" + theme + "-" + size.Width + ".png"));
                        }
                    }
                    OpenApplicationSettings();PumpDispatcher();
                    var settingsRoot=(FrameworkElement)settingsDialog.Content;
                    var scroll=VisualChildren<ScrollViewer>(settingsRoot).First();
                    var secretBox=VisualChildren<PasswordBox>(settingsRoot).First();
                    var storageButtons=VisualChildren<Button>(settingsRoot).Select(AutomationProperties.GetName).ToArray();
                    Check(scroll.ScrollableHeight<1&&secretBox.Template!=null&&secretBox.CaretBrush!=null
                        &&storageButtons.Contains("Optimize storage")&&storageButtons.Contains("Clear cache")&&storageButtons.Contains("Delete old files"),
                        "Application settings fit without scrolling and expose themed password and storage controls in the "+theme+" dialog");
                    CaptureVisual(settingsRoot,System.IO.Path.Combine(folder,"compact-settings-"+theme+".png"));
                    settingsDialog.Close();
                }
            }
            finally
            {
                Width = originalWidth;Height = originalHeight;
                harborPreference = originalTheme;ApplyHarborTheme();
                gamePaneHidden = false;ArrangeGamePane();
                SelectPage(4);
            }
        }
    }
}
