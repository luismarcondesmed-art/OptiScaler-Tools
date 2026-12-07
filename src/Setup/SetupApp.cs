using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

[assembly: AssemblyTitle("OptiScaler Tools 2.0 Setup")]
[assembly: AssemblyVersion("2.0.0.0")]
[assembly: AssemblyFileVersion("2.0.0.0")]

internal static class SetupApp
{
    const string AppName = "OptiScaler Tools";
    const string AppVersion = "2.0.0";
    const string UninstallRegKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\OptiScalerTools";

    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            foreach (string arg in args)
            {
                if (string.Equals(arg, "--self-test", StringComparison.OrdinalIgnoreCase))
                {
                    RunSelfTest();
                    return 0;
                }
                if (string.Equals(arg, "--uninstall", StringComparison.OrdinalIgnoreCase))
                {
                    RunUninstall();
                    return 0;
                }
            }
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            app.Run(new SetupWindow());
            return 0;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, AppName + " Setup", MessageBoxButton.OK, MessageBoxImage.Error);
            return 1;
        }
    }

    static string DefaultInstallDir()
    {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppName);
    }

    static string StartMenuShortcutPath()
    {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppName, AppName + ".lnk");
    }

    static string DesktopShortcutPath()
    {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), AppName + ".lnk");
    }

    static void ExtractResource(string resourceName, string destinationPath, bool overwrite)
    {
        if (!overwrite && File.Exists(destinationPath)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(destinationPath));
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
        {
            if (stream == null) throw new InvalidOperationException("Embedded setup payload missing: " + resourceName);
            string temp = destinationPath + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                using (var output = File.Create(temp)) stream.CopyTo(output);
                if (File.Exists(destinationPath)) File.Delete(destinationPath);
                File.Move(temp, destinationPath);
            }
            finally
            {
                if (File.Exists(temp)) try { File.Delete(temp); } catch { }
            }
        }
    }

    static void InstallFiles(string targetDir, bool createStartMenu, bool createDesktop, bool registerWindows, string customStartMenuPath = null, string customDesktopPath = null)
    {
        if (string.IsNullOrWhiteSpace(targetDir))
            throw new InvalidOperationException("Choose an installation folder.");
        targetDir = Path.GetFullPath(targetDir.Trim());
        Directory.CreateDirectory(targetDir);

        string exePath = Path.Combine(targetDir, "OptiScaler-Tools.exe");
        ExtractResource("OptiScaler-Tools.exe", exePath, true);
        ExtractResource("OptiScaler-Tools.example.toml", Path.Combine(targetDir, "OptiScaler-Tools.toml"), false);
        ExtractResource("README.md", Path.Combine(targetDir, "README.md"), true);
        ExtractResource("THIRD-PARTY-NOTICES.md", Path.Combine(targetDir, "THIRD-PARTY-NOTICES.md"), true);

        foreach (string sub in new[] { "dlssenabler", "streamline", "amd_files", "asi_loader" })
            Directory.CreateDirectory(Path.Combine(targetDir, "source", sub));

        string uninstallerPath = Path.Combine(targetDir, "Uninstall-OptiScaler-Tools.exe");
        string selfPath = Assembly.GetExecutingAssembly().Location;
        if (!string.IsNullOrEmpty(selfPath) && File.Exists(selfPath) &&
            !string.Equals(Path.GetFullPath(selfPath), Path.GetFullPath(uninstallerPath), StringComparison.OrdinalIgnoreCase))
        {
            File.Copy(selfPath, uninstallerPath, true);
        }

        if (createStartMenu)
            CreateShortcut(customStartMenuPath ?? StartMenuShortcutPath(), exePath, targetDir, "OptiScaler Tools");
        if (createDesktop)
            CreateShortcut(customDesktopPath ?? DesktopShortcutPath(), exePath, targetDir, "OptiScaler Tools");

        if (registerWindows)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(UninstallRegKey))
            {
                if (key != null)
                {
                    key.SetValue("DisplayName", AppName);
                    key.SetValue("DisplayVersion", AppVersion);
                    key.SetValue("Publisher", "OptiScaler Tools");
                    key.SetValue("InstallLocation", targetDir);
                    key.SetValue("DisplayIcon", exePath + ",0");
                    key.SetValue("UninstallString", "\"" + uninstallerPath + "\" --uninstall");
                    key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                }
            }
        }
    }

    static void RunUninstall()
    {
        string installDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        try
        {
            using (var key = Registry.CurrentUser.OpenSubKey(UninstallRegKey))
            {
                if (key != null)
                {
                    string regDir = key.GetValue("InstallLocation") as string;
                    if (!string.IsNullOrWhiteSpace(regDir) && Directory.Exists(regDir)) installDir = regDir;
                }
            }
        }
        catch { }

        if (MessageBox.Show(
            "Uninstall " + AppName + " from:\n" + installDir + "\n\nYour source/ components, prepared packages and game installations will be kept.",
            "Uninstall " + AppName,
            MessageBoxButton.YesNo,
            MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        TryDeleteFile(DesktopShortcutPath());
        string startShortcut = StartMenuShortcutPath();
        TryDeleteFile(startShortcut);
        TryDeleteEmptyDir(Path.GetDirectoryName(startShortcut));

        if (!string.IsNullOrWhiteSpace(installDir) && Directory.Exists(installDir))
        {
            foreach (string name in new[] { "OptiScaler-Tools.exe", "README.md", "THIRD-PARTY-NOTICES.md" })
                TryDeleteFile(Path.Combine(installDir, name));
        }

        try { Registry.CurrentUser.DeleteSubKeyTree(UninstallRegKey, false); } catch { }

        string selfPath = Assembly.GetExecutingAssembly().Location;
        if (!string.IsNullOrEmpty(selfPath) && File.Exists(selfPath))
        {
            try
            {
                Process.Start(new ProcessStartInfo("cmd.exe", "/C ping 127.0.0.1 -n 3 > nul & del /f /q \"" + selfPath + "\"")
                {
                    WindowStyle = ProcessWindowStyle.Hidden,
                    CreateNoWindow = true
                });
            }
            catch { }
        }

        MessageBox.Show(AppName + " has been uninstalled.", "Uninstall " + AppName, MessageBoxButton.OK, MessageBoxImage.Information);
    }

    static void TryDeleteFile(string path)
    {
        try { if (!string.IsNullOrEmpty(path) && File.Exists(path)) File.Delete(path); } catch { }
    }

    static void TryDeleteEmptyDir(string path)
    {
        try
        {
            if (!string.IsNullOrEmpty(path) && Directory.Exists(path) && Directory.GetFileSystemEntries(path).Length == 0)
                Directory.Delete(path, false);
        }
        catch { }
    }

    static void RunSelfTest()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), "ot-setup-test-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        string installDir = Path.Combine(tempRoot, "install");
        string startLnk = Path.Combine(tempRoot, "start", AppName + ".lnk");
        string desktopLnk = Path.Combine(tempRoot, "desktop", AppName + ".lnk");
        try
        {
            InstallFiles(installDir, true, true, false, startLnk, desktopLnk);
            if (!File.Exists(Path.Combine(installDir, "OptiScaler-Tools.exe"))) throw new Exception("Missing OptiScaler-Tools.exe");
            if (!File.Exists(Path.Combine(installDir, "OptiScaler-Tools.toml"))) throw new Exception("Missing OptiScaler-Tools.toml");
            if (!File.Exists(Path.Combine(installDir, "README.md"))) throw new Exception("Missing README.md");
            if (!File.Exists(Path.Combine(installDir, "THIRD-PARTY-NOTICES.md"))) throw new Exception("Missing THIRD-PARTY-NOTICES.md");
            if (!File.Exists(Path.Combine(installDir, "Uninstall-OptiScaler-Tools.exe"))) throw new Exception("Missing uninstaller");
            if (!Directory.Exists(Path.Combine(installDir, "source", "dlssenabler"))) throw new Exception("Missing source/dlssenabler");
            if (!Directory.Exists(Path.Combine(installDir, "source", "streamline"))) throw new Exception("Missing source/streamline");
            if (!File.Exists(startLnk) || new FileInfo(startLnk).Length == 0) throw new Exception("Missing Start Menu shortcut");
            if (!File.Exists(desktopLnk) || new FileInfo(desktopLnk).Length == 0) throw new Exception("Missing Desktop shortcut");

            // Reinstalling must preserve an existing OptiScaler-Tools.toml.
            string toml = Path.Combine(installDir, "OptiScaler-Tools.toml");
            File.WriteAllText(toml, "# user-preserved\n");
            InstallFiles(installDir, false, false, false);
            if (File.ReadAllText(toml) != "# user-preserved\n") throw new Exception("Existing OptiScaler-Tools.toml was overwritten");
            Console.WriteLine("OK: Setup installer self-test passed.");
        }
        finally
        {
            try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true); } catch { }
        }
    }

    static void CreateShortcut(string shortcutPath, string targetPath, string workingDir, string description)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(shortcutPath));
        var link = (IShellLinkW)new ShellLink();
        link.SetPath(targetPath);
        link.SetWorkingDirectory(workingDir);
        link.SetDescription(description);
        link.SetIconLocation(targetPath, 0);
        ((IPersistFile)link).Save(shortcutPath, false);
    }

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    class ShellLink { }

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
    interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cchMaxPath, IntPtr pfd, int fFlags);
        void GetIDList(out IntPtr ppidl);
        void SetIDList(IntPtr pidl);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cchMaxName);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cchMaxPath);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cchMaxPath);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
        void GetHotkey(out short pwHotkey);
        void SetHotkey(short wHotkey);
        void GetShowCmd(out int piShowCmd);
        void SetShowCmd(int iShowCmd);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cchIconPath, out int piIcon);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, int dwReserved);
        void Resolve(IntPtr hwnd, int fFlags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
    }

    sealed class SetupWindow : Window
    {
        readonly TextBox pathBox = new TextBox();
        readonly CheckBox startMenuBox = new CheckBox { Content = "Create Start Menu shortcut", IsChecked = true, Margin = new Thickness(0, 6, 0, 0) };
        readonly CheckBox desktopBox = new CheckBox { Content = "Create Desktop shortcut", IsChecked = true, Margin = new Thickness(0, 6, 0, 0) };
        readonly CheckBox launchBox = new CheckBox { Content = "Launch OptiScaler Tools after installation", IsChecked = true, Margin = new Thickness(0, 6, 0, 0) };
        readonly TextBlock statusText = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12.5, Margin = new Thickness(0, 12, 0, 0) };
        readonly ProgressBar progress = new ProgressBar { Height = 4, IsIndeterminate = true, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 10, 0, 0) };
        readonly Button browseBtn = new Button { Content = "Browse…", Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(8, 0, 0, 0) };
        readonly Button installBtn = new Button { Content = "Install", Padding = new Thickness(20, 8, 20, 8), FontWeight = FontWeights.SemiBold };
        readonly Button closeBtn = new Button { Content = "Cancel", Padding = new Thickness(14, 8, 14, 8), Margin = new Thickness(8, 0, 0, 0) };
        bool installed;

        public SetupWindow()
        {
            Title = AppName + " " + AppVersion + " Setup";
            Width = 560;
            Height = 440;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            bool dark = IsWindowsDark();
            var bg = Brush(dark ? "#16171B" : "#F5F6F8");
            var surface = Brush(dark ? "#1F2127" : "#FFFFFF");
            var border = Brush(dark ? "#2E313A" : "#DCDFE6");
            var fg = Brush(dark ? "#F2F4F8" : "#16181D");
            var muted = Brush(dark ? "#A4A8B4" : "#5B606E");
            var primaryBg = Brush(dark ? "#F2F4F8" : "#181A1F");
            var primaryFg = Brush(dark ? "#16171B" : "#FFFFFF");

            Background = bg;
            Foreground = fg;
            FontFamily = new FontFamily("Segoe UI");
            FontSize = 13.5;

            var root = new DockPanel { Margin = new Thickness(24) };

            var header = new StackPanel { Margin = new Thickness(0, 0, 0, 16) };
            header.Children.Add(new TextBlock { Text = AppName + " " + AppVersion, FontSize = 22, FontWeight = FontWeights.SemiBold, Foreground = fg });
            header.Children.Add(new TextBlock { Text = "Choose where to install OptiScaler Tools and optional shortcuts.", FontSize = 13, Foreground = muted, Margin = new Thickness(0, 4, 0, 0) });
            DockPanel.SetDock(header, Dock.Top);
            root.Children.Add(header);

            var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
            installBtn.Background = primaryBg;
            installBtn.Foreground = primaryFg;
            installBtn.BorderThickness = new Thickness(0);
            closeBtn.Background = surface;
            closeBtn.Foreground = fg;
            closeBtn.BorderBrush = border;
            closeBtn.BorderThickness = new Thickness(1);
            footer.Children.Add(installBtn);
            footer.Children.Add(closeBtn);
            DockPanel.SetDock(footer, Dock.Bottom);
            root.Children.Add(footer);

            var body = new StackPanel();
            var card = new Border { Background = surface, BorderBrush = border, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(16) };
            var cardStack = new StackPanel();

            cardStack.Children.Add(new TextBlock { Text = "Installation folder", FontWeight = FontWeights.Medium, Foreground = fg });
            var pathRow = new Grid { Margin = new Thickness(0, 6, 0, 12) };
            pathRow.ColumnDefinitions.Add(new ColumnDefinition());
            pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            pathBox.Text = DefaultInstallDir();
            pathBox.Padding = new Thickness(8, 6, 8, 6);
            pathBox.Background = bg;
            pathBox.Foreground = fg;
            pathBox.BorderBrush = border;
            AutomationProperties.SetName(pathBox, "Installation folder");
            browseBtn.Background = bg;
            browseBtn.Foreground = fg;
            browseBtn.BorderBrush = border;
            browseBtn.BorderThickness = new Thickness(1);
            pathRow.Children.Add(pathBox);
            Grid.SetColumn(browseBtn, 1);
            pathRow.Children.Add(browseBtn);
            cardStack.Children.Add(pathRow);

            startMenuBox.Foreground = fg;
            desktopBox.Foreground = fg;
            launchBox.Foreground = fg;
            cardStack.Children.Add(startMenuBox);
            cardStack.Children.Add(desktopBox);
            cardStack.Children.Add(launchBox);
            card.Child = cardStack;
            body.Children.Add(card);

            var note = new Border { Background = surface, BorderBrush = border, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(12), Margin = new Thickness(0, 12, 0, 0) };
            note.Child = new TextBlock
            {
                Text = "Note: Third-party DLLs (DLSS Enabler and NVIDIA Streamline) are not bundled. Download Streamline inside the app (Update Streamline) and select your downloaded DLSS Enabler version.dll via Update DLSS Enabler.",
                TextWrapping = TextWrapping.Wrap,
                FontSize = 12,
                Foreground = muted
            };
            body.Children.Add(note);

            statusText.Foreground = muted;
            body.Children.Add(progress);
            body.Children.Add(statusText);
            root.Children.Add(body);
            Content = root;

            browseBtn.Click += (s, e) => BrowseFolder();
            closeBtn.Click += (s, e) => Close();
            installBtn.Click += async (s, e) => await RunInstallAsync();
        }

        void BrowseFolder()
        {
            using (var dlg = new System.Windows.Forms.FolderBrowserDialog())
            {
                dlg.Description = "Select installation folder for " + AppName;
                if (Directory.Exists(pathBox.Text)) dlg.SelectedPath = pathBox.Text;
                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    string selected = dlg.SelectedPath;
                    if (!selected.TrimEnd('\\').EndsWith(AppName, StringComparison.OrdinalIgnoreCase) &&
                        Directory.GetFileSystemEntries(selected).Length > 0)
                    {
                        selected = Path.Combine(selected, AppName);
                    }
                    pathBox.Text = selected;
                }
            }
        }

        async Task RunInstallAsync()
        {
            if (installed) { Close(); return; }
            string dir = pathBox.Text;
            bool startMenu = startMenuBox.IsChecked == true;
            bool desktop = desktopBox.IsChecked == true;
            bool launch = launchBox.IsChecked == true;

            installBtn.IsEnabled = false;
            browseBtn.IsEnabled = false;
            pathBox.IsEnabled = false;
            startMenuBox.IsEnabled = false;
            desktopBox.IsEnabled = false;
            progress.Visibility = Visibility.Visible;
            statusText.Text = "Installing " + AppName + "…";

            try
            {
                await Task.Run(() => InstallFiles(dir, startMenu, desktop, true));
                installed = true;
                progress.Visibility = Visibility.Collapsed;
                statusText.Text = "Installed successfully to " + Path.GetFullPath(dir) + ".";
                installBtn.Content = "Finish";
                installBtn.IsEnabled = true;
                closeBtn.Visibility = Visibility.Collapsed;
                if (launch)
                {
                    string exe = Path.Combine(Path.GetFullPath(dir), "OptiScaler-Tools.exe");
                    Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = Path.GetFullPath(dir), UseShellExecute = true });
                    Close();
                }
            }
            catch (Exception ex)
            {
                progress.Visibility = Visibility.Collapsed;
                statusText.Text = "Installation failed: " + ex.Message;
                installBtn.IsEnabled = true;
                browseBtn.IsEnabled = true;
                pathBox.IsEnabled = true;
                startMenuBox.IsEnabled = true;
                desktopBox.IsEnabled = true;
            }
        }

        static bool IsWindowsDark()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    object val = key == null ? null : key.GetValue("AppsUseLightTheme");
                    if (val is int) return ((int)val) == 0;
                }
            }
            catch { }
            return true;
        }

        static SolidColorBrush Brush(string hex)
        {
            var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
            b.Freeze();
            return b;
        }
    }
}
