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
        const double ExpandedSidebarWidth = 240;
        const double CompactSidebarWidth = 72;
        const double CompactSidebarThreshold = 1120;
        static readonly int[] SidebarOrder = { 4, 1, 0, 2, 3 };
        // Components (page 0) lives in Settings and Alt+2; its sidebar item stays in the radio group but is hidden.
        static readonly int[] SidebarKeyboardOrder = { 4, 1, 2, 3 };
        static readonly string[] SidebarLabels = { "Components", "Install a game", "Configuration", "Activity logs", "Installed games" };
        static readonly string[] SidebarGlyphs = { "\uE896", "\uE710", "\uE70F", "\uE9D9", "\uE8F1" };
        static readonly string[] SidebarShortcuts = { "Alt+2", "Alt+3", "Alt+4", "Alt+5", "Alt+1" };
        static readonly FontFamily SidebarIconFont = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

        readonly StackPanel harborFooter = new StackPanel();
        readonly StackPanel sidebarSections = new StackPanel();
        readonly TextBlock sidebarBrand = new TextBlock();
        readonly TextBlock[] sidebarLabels = new TextBlock[5];
        readonly TextBlock[] sidebarHeadings = new TextBlock[2];
        Button harborCollapse;
        TextBlock sidebarSettingsLabel;
        bool sidebarCollapsed;
        bool? sidebarOverride;

        void BuildSidebar()
        {
            canvas.ColumnDefinitions[0].Width = new GridLength(ExpandedSidebarWidth);
            canvas.ColumnDefinitions.Add(new ColumnDefinition());
            canvas.RowDefinitions[0].Height = new GridLength(0);

            var pane = new Grid { Margin = new Thickness(12, 14, 12, 14) };
            pane.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            pane.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            pane.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 18) };
            harborCollapse = new Button
            {
                Content = SidebarGlyph("\uE700"),
                Style = (Style)FindResource("SidebarAction"),
                Width = 48,
                Height = 44
            };
            harborCollapse.Click += (s,e) => ToggleSidebar();
            DockPanel.SetDock(harborCollapse, Dock.Left);
            header.Children.Add(harborCollapse);
            sidebarBrand.Text = "OptiScaler Tools";
            sidebarBrand.FontSize = 16;
            sidebarBrand.FontWeight = FontWeights.Medium;
            sidebarBrand.VerticalAlignment = VerticalAlignment.Center;
            sidebarBrand.Margin = new Thickness(6,0,0,0);
            sidebarBrand.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            header.Children.Add(sidebarBrand);
            pane.Children.Add(header);

            for (int i = 0; i < SidebarLabels.Length; i++)
            {
                int index = i;
                var item = new RadioButton
                {
                    GroupName = "Navigation",
                    Style = (Style)FindResource("SidebarItem"),
                    ToolTip = SidebarLabels[i] + "  (" + SidebarShortcuts[i] + ")"
                };
                TextBlock label;
                item.Content = SidebarItemContent(SidebarGlyphs[i], SidebarLabels[i], out label);
                sidebarLabels[i] = label;
                AutomationProperties.SetName(item, SidebarLabels[i]);
                AutomationProperties.SetAcceleratorKey(item, SidebarShortcuts[i]);
                item.Checked += (s,e) => SelectPage(index);
                item.Click += (s,e) =>
                {
                    if (index == 4 && gameAction != null && !busy) ShowGameLibrary();
                };
                navigation.Add(item);
            }
            AddSidebarGroup(0, "Games", 0, 2);
            AddSidebarGroup(1, "Tools", 2, 3);
            navigation[0].Visibility = Visibility.Collapsed;
            sidebarSections.PreviewKeyDown += NavigateSidebar;

            var footer = new StackPanel();
            var themeLabel = new TextBlock
            {
                Text = "Theme", FontSize = 12, FontWeight = FontWeights.Medium,
                Margin = new Thickness(12, 0, 0, 6)
            };
            themeLabel.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
            harborFooter.Children.Add(themeLabel);
            harborFooter.Margin = new Thickness(0, 0, 0, 8);
            footer.Children.Add(harborFooter);
            footer.Children.Add(BuildAppUpdateButton());
            var settings = MakeButton("Settings", OpenApplicationSettings, "SidebarAction");
            settings.Content = SidebarItemContent("\uE713", "Settings", out sidebarSettingsLabel);
            settings.Margin = new Thickness(0);
            AutomationProperties.SetName(settings, "Settings");
            footer.Children.Add(settings);
            var scrolling = new ScrollViewer
            {
                Content = sidebarSections,
                Focusable = false,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            Grid.SetRow(scrolling, 1);
            pane.Children.Add(scrolling);
            Grid.SetRow(footer, 2);
            pane.Children.Add(footer);

            var border = new Border { Child = pane, BorderThickness = new Thickness(0, 0, 1, 0) };
            border.SetResourceReference(Border.BackgroundProperty, "BgSidebar");
            border.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");
            Grid.SetRow(border, 1);
            canvas.Children.Add(border);
            SizeChanged += (s,e) => ApplySidebarMode();
            ApplySidebarMode();
        }

        void AddSidebarGroup(int group, string title, int start, int count)
        {
            var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
            var heading = new TextBlock
            {
                Text = title, FontSize = 12, FontWeight = FontWeights.Medium,
                Margin = new Thickness(12, 0, 0, 6)
            };
            heading.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
            sidebarHeadings[group] = heading;
            panel.Children.Add(heading);
            for (int i = start; i < start + count; i++)
                panel.Children.Add(navigation[SidebarOrder[i]]);
            sidebarSections.Children.Add(panel);
        }

        TextBlock SidebarGlyph(string glyph)
        {
            var icon = new TextBlock
            {
                Text = glyph, FontFamily = SidebarIconFont, FontSize = 16,
                TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };
            icon.SetBinding(TextBlock.ForegroundProperty, SidebarForeground());
            return icon;
        }

        static Binding SidebarForeground()
        {
            return new Binding("Foreground")
            {
                RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Control), 1)
            };
        }

        FrameworkElement SidebarItemContent(string glyph, string title, out TextBlock label)
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.Children.Add(SidebarGlyph(glyph));
            label = new TextBlock
            {
                Text = title, FontSize = 14, VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis
            };
            label.SetBinding(TextBlock.ForegroundProperty, SidebarForeground());
            label.SetBinding(TextBlock.FontWeightProperty, new Binding("FontWeight")
            {
                RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Control), 1)
            });
            Grid.SetColumn(label, 1);
            grid.Children.Add(label);
            return grid;
        }

        void ToggleSidebar()
        {
            sidebarOverride = !sidebarCollapsed;
            ApplySidebarMode();
            if (!sidebarCollapsed) foreach (var label in sidebarLabels.Concat(sidebarHeadings).Concat(new[] { sidebarBrand, sidebarSettingsLabel })) Motion.Fade(label, Motion.Normal);
        }

        void ApplySidebarMode()
        {
            sidebarCollapsed = sidebarOverride ?? (ActualWidth > 0 && ActualWidth < CompactSidebarThreshold);
            canvas.ColumnDefinitions[0].Width = new GridLength(sidebarCollapsed ? CompactSidebarWidth : ExpandedSidebarWidth);
            var visibility = sidebarCollapsed ? Visibility.Collapsed : Visibility.Visible;
            sidebarBrand.Visibility = harborFooter.Visibility = sidebarSettingsLabel.Visibility = visibility;
            foreach (var heading in sidebarHeadings) heading.Visibility = visibility;
            foreach (var label in sidebarLabels) label.Visibility = visibility;
            if (sidebarAppUpdateLabel != null) sidebarAppUpdateLabel.Visibility = visibility;
            string action = sidebarCollapsed ? "Expand navigation" : "Collapse navigation";
            harborCollapse.ToolTip = action + "  (Ctrl+B)";
            AutomationProperties.SetName(harborCollapse, action);
            AutomationProperties.SetAcceleratorKey(harborCollapse, "Ctrl+B");
        }

        static int SidebarKeyboardTarget(int current, Key key)
        {
            int offset = Array.IndexOf(SidebarKeyboardOrder, current);
            switch (key)
            {
                case Key.Up: return SidebarKeyboardOrder[(offset + SidebarKeyboardOrder.Length - 1) % SidebarKeyboardOrder.Length];
                case Key.Down: return SidebarKeyboardOrder[(offset + 1) % SidebarKeyboardOrder.Length];
                case Key.Home: return SidebarKeyboardOrder[0];
                case Key.End: return SidebarKeyboardOrder[SidebarKeyboardOrder.Length - 1];
                default: return current;
            }
        }

        void NavigateSidebar(object sender, KeyEventArgs e)
        {
            var item = Keyboard.FocusedElement as RadioButton;
            int index = navigation.IndexOf(item);
            if (index < 0 || Keyboard.Modifiers != ModifierKeys.None) return;
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                if (!busy) SelectPage(index);
            }
            else if (e.Key == Key.Up || e.Key == Key.Down || e.Key == Key.Home || e.Key == Key.End)
            {
                e.Handled = true;
                navigation[SidebarKeyboardTarget(index, e.Key)].Focus();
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
                Check(sidebarHeadings[0].Text == "Games" && sidebarHeadings[1].Text == "Tools"
                    && navigation.Count == 5 && navigation[0].Visibility == Visibility.Collapsed && navigation.Count(x=>x.Visibility==Visibility.Visible) == 4, "Fluent navigation shows four game and tool destinations; Components moved to Settings");
                for (int i = 0; i < navigation.Count; i++)
                {
                    var peer = System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(navigation[i]);
                    Check(peer.GetName() == SidebarLabels[i]
                        && peer.GetAcceleratorKey() == SidebarShortcuts[i], "Automation exposes " + SidebarLabels[i] + " and its shortcut");
                }

                Width = 1440;
                UpdateLayout();
                SelectPage(4);
                Check(harborCollapse.Focus() && harborCollapse.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)) &&
                    navigation[4].IsKeyboardFocused, "Tab moves from the menu button to the active navigation destination");
                var source = PresentationSource.FromVisual(navigation[4]);
                navigation[4].RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.Down)
                { RoutedEvent = Keyboard.PreviewKeyDownEvent });
                Check(navigation[1].IsKeyboardFocused && pageIndex == 4, "Down moves focus in visual order and leaves the current page active");
                navigation[1].RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.Enter)
                { RoutedEvent = Keyboard.PreviewKeyDownEvent });
                Check(pageIndex == 1 && navigation[1].IsChecked == true, "Enter opens the focused destination");
                navigation[1].RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.End)
                { RoutedEvent = Keyboard.PreviewKeyDownEvent });
                Check(navigation[3].IsKeyboardFocused, "End moves keyboard focus to Activity logs");

                Width = MinWidth;
                UpdateLayout();PumpDispatcher();
                Check(sidebarCollapsed && sidebarLabels.All(x=>x.Visibility==Visibility.Collapsed)
                    && navigation.All(x=>x.Focusable), "Narrow windows retain a focusable compact navigation rail");
                ToggleSidebar();
                Width = 1440;
                UpdateLayout();PumpDispatcher();
                Width = MinWidth;
                UpdateLayout();PumpDispatcher();
                Check(!sidebarCollapsed, "An explicit expansion survives resizing within the session");
                sidebarOverride = null;
                ApplySidebarMode();

                Height=MinHeight;
                SelectPage(0);UpdateLayout();PumpDispatcher();
                Check(FitsClient(update)&&FitsClient(releaseNotes)&&FitsClient(activity),
                      "Package actions, notes and activity fit together at the minimum window size");
                SelectPage(1);UpdateLayout();PumpDispatcher();
                Check(FitsClient(packages)&&FitsClient(proxyOptions)&&FitsClient(install),
                      "The installer presents package, proxy and primary action without page scrolling");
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
                        foreach (int page in new[] { 4, 0, 1, 2, 3 })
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
                sidebarOverride = null;ApplySidebarMode();
                SelectPage(4);
            }
        }
    }
}
