using System;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

internal static partial class Program
{
    sealed partial class MainWindow
    {
        const string RayRegenerationSection = "FSR-RR";
        static readonly string RayRegenerationLogPath = Path.Combine("OptiScaler", "log", "OptiScaler-FSR-RR.log");
        readonly CheckBox rayRegenerationEnabled = new CheckBox { Content = "Enable FSR Ray Regeneration" };
        readonly CheckBox rayRegenerationDiagnostics = new CheckBox { Content = "Record detailed RR diagnostics" };
        readonly TextBlock rayRegenerationStatus = new TextBlock();
        Button openRayRegenerationLog;

        UIElement BuildRayRegenerationCard()
        {
            var body = Column();
            var title=SectionHeading("Ray Reconstruction","\uE945");
            title.ToolTip="Cyberpunk 2077 · DLSS Ray Reconstruction maps to FSR Ray Regeneration on supported AMD GPUs.";
            body.Children.Add(title);
            rayRegenerationStatus.Margin=new Thickness(0,6,0,0);
            rayRegenerationStatus.FontSize=14;
            body.Children.Add(rayRegenerationStatus);

            foreach (var control in new[] { rayRegenerationEnabled, rayRegenerationDiagnostics })
            {
                AutomationProperties.SetName(control, (string)control.Content);
                body.Children.Add(control);
                Watch(control);
            }
            RoutedEventHandler stageEnabled = (s,e) => StageRayRegenerationValue("Enabled", rayRegenerationEnabled);
            RoutedEventHandler stageDiagnostics = (s,e) => StageRayRegenerationValue("Diagnostics", rayRegenerationDiagnostics);
            rayRegenerationEnabled.Checked += stageEnabled;
            rayRegenerationEnabled.Unchecked += stageEnabled;
            rayRegenerationDiagnostics.Checked += stageDiagnostics;
            rayRegenerationDiagnostics.Unchecked += stageDiagnostics;
            AutomationProperties.SetHelpText(rayRegenerationDiagnostics,
                "Writes a sampled log under OptiScaler/log after restart.");

            openRayRegenerationLog = IconCommand("Open RR log","\uE9D9", () =>
            {
                string log = SelectedRayRegenerationLog();
                if (File.Exists(log)) Shell(log);
                else RefreshRayRegenerationControls(!busy && File.Exists(editedIni));
            });
            openRayRegenerationLog.HorizontalAlignment = HorizontalAlignment.Left;
            body.Children.Add(openRayRegenerationLog);
            return Card(body,new Thickness(12));
        }

        void StageRayRegenerationValue(string key, CheckBox control)
        {
            string id = IniId(RayRegenerationSection, key);
            if (loadingIni || !rawValues.ContainsKey(id)) return;
            string value = control.IsChecked == true ? "true" : "false";
            rawValues[id] = value;
            dirty.Add("raw:" + id);
            TextBox box;
            if (rawEditors.TryGetValue(id, out box))
            {
                loadingIni = true;
                try { box.Text = value; }
                finally { loadingIni = false; }
            }
            UpdateDirty();
        }

        string SelectedRayRegenerationLog()
        {
            return iniTarget.SelectedIndex == 1 && File.Exists(editedIni)
                ? Path.Combine(Path.GetDirectoryName(editedIni), RayRegenerationLogPath)
                : null;
        }

        void RefreshRayRegenerationControls(bool active)
        {
            if (openRayRegenerationLog == null) return;
            string value;
            bool hasToggle = rawValues.TryGetValue(IniId(RayRegenerationSection, "Enabled"), out value);
            bool enabled = string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
            bool hasDiagnostics = rawValues.TryGetValue(IniId(RayRegenerationSection, "Diagnostics"), out value);
            bool wasLoading = loadingIni;
            loadingIni = true;
            try
            {
                rayRegenerationEnabled.IsChecked = enabled;
                rayRegenerationDiagnostics.IsChecked = string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
            }
            finally { loadingIni = wasLoading; }
            rayRegenerationEnabled.Visibility = hasToggle ? Visibility.Visible : Visibility.Collapsed;
            rayRegenerationDiagnostics.Visibility = hasToggle && hasDiagnostics ? Visibility.Visible : Visibility.Collapsed;
            rayRegenerationEnabled.IsEnabled = active;
            rayRegenerationDiagnostics.IsEnabled = active;
            rayRegenerationStatus.Text = !hasToggle
                ? "Cyberpunk RR package required"
                : hasDiagnostics ? "Cyberpunk 2077 · FSR-RR" : "Diagnostics unavailable";
            rayRegenerationStatus.ToolTip = hasToggle
                ? "Enable DLSS Ray Reconstruction in Cyberpunk. Save changes and restart the game. Diagnostics are written to OptiScaler/log/OptiScaler-FSR-RR.log."
                : "Select a Cyberpunk RR package or its installed INI.";
            string log = SelectedRayRegenerationLog();
            openRayRegenerationLog.Visibility = log != null ? Visibility.Visible : Visibility.Collapsed;
            bool logExists = File.Exists(log);
            openRayRegenerationLog.IsEnabled = active && logExists;
            openRayRegenerationLog.ToolTip = logExists ? log : "Run the game with diagnostics enabled, then refresh this INI.";
        }

        void AddRayRegenerationPackages()
        {
            string folder = Path.Combine(Root, "cp2077_rrfork", "output");
            if (!Directory.Exists(folder)) return;
            foreach (string package in Directory.GetDirectories(folder, "nightly-*-cp2077-*"))
            {
                string ini = Path.Combine(package, "OptiScaler.ini");
                if (File.Exists(ini) && File.Exists(Path.Combine(package, "instalacao.json")) &&
                    File.Exists(Path.Combine(package, "OptiScaler.dll")))
                    iniSubject.Items.Add(new Choice(ini, "Cyberpunk RR fork · " + Path.GetFileName(package)));
            }
        }
    }
}
