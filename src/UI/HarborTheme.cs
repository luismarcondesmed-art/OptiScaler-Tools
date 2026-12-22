using System.Linq;
using System;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

internal static partial class Program {
    sealed partial class MainWindow {
        static readonly Dictionary<string,SolidColorBrush> harborBrushes=new Dictionary<string,SolidColorBrush>();
        static readonly Dictionary<string,SolidColorBrush> harborTokenBrushes=new Dictionary<string,SolidColorBrush>();
        static FontFamily appUiFont;
        static bool harborLight;
        static bool harborMica;
        string harborPreference="system";
        string HarborPreferencePath { get { return TestMode ? Path.Combine(Root,"theme-test.txt") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"optiscaler_tool","theme.txt"); } }
        static FontFamily AppUiFont {
            get {
                if(appUiFont==null) {
                    string scheme=System.IO.Packaging.PackUriHelper.UriSchemePack;
                    if(!string.IsNullOrEmpty(scheme)) {
                        try { appUiFont=new FontFamily(new Uri("pack://application:,,,/"),"./assets/fonts/#Google Sans, Segoe UI Variable Text, Segoe UI"); }
                        catch { appUiFont=new FontFamily("Segoe UI Variable Text, Segoe UI"); }
                    }
                }
                return appUiFont;
            }
        }
        static readonly Dictionary<string,string[]> harborMicaPalette=new Dictionary<string,string[]> {
            {"BgSidebar",new[]{"#4A0D0E10","#4CEAEAE6"}},
            {"BgPrimary",new[]{"#28101114","#26F7F7F5"}},
            {"BgSurface",new[]{"#9E1A1C20","#BCFFFFFF"}},
            {"BgElevated",new[]{"#BD272A30","#D4E5E5E0"}},
            {"BgHover",new[]{"#B32D3033","#CCDCDCD8"}},
            {"BorderSubtle",new[]{"#26FFFFFF","#1E000000"}},
            {"BgPopup",new[]{"#F21E2025","#F7FFFFFF"}},
            {"TextPrimary",new[]{"#FFF5F5F5","#FF141516"}},
            {"TextMuted",new[]{"#FFB0B5BC","#FF52565C"}},
            {"Transparent",new[]{"#00101114","#00F7F7F5"}},
            {"Success",new[]{"#FF5CC98A","#FF1E7A46"}},
            {"Warning",new[]{"#FFE5B449","#FF8A5A00"}},
            {"Error",new[]{"#FFF0716B","#FFB3261E"}},
            {"Info",new[]{"#FF6FB1E8","#FF1F5F99"}}
        };
        static readonly Dictionary<string,string[]> harborSolidPalette=new Dictionary<string,string[]> {
            {"BgSidebar",new[]{"#FF0E0F10","#FFEFEFEC"}},
            {"BgPrimary",new[]{"#FF101112","#FFF7F7F5"}},
            {"BgSurface",new[]{"#FF191B1D","#FFFFFFFF"}},
            {"BgElevated",new[]{"#FF242628","#FFE6E6E2"}},
            {"BgHover",new[]{"#FF2D3033","#FFDCDCD8"}},
            {"BorderSubtle",new[]{"#FF2A2D31","#FFD8D8D4"}},
            {"BgPopup",new[]{"#FF1E2024","#FFFFFFFF"}},
            {"TextPrimary",new[]{"#FFF5F5F5","#FF141516"}},
            {"TextMuted",new[]{"#FFA8ADB5","#FF52565C"}},
            {"Transparent",new[]{"#00101112","#00F7F7F5"}},
            {"Success",new[]{"#FF5CC98A","#FF1E7A46"}},
            {"Warning",new[]{"#FFE5B449","#FF8A5A00"}},
            {"Error",new[]{"#FFF0716B","#FFB3261E"}},
            {"Info",new[]{"#FF6FB1E8","#FF1F5F99"}}
        };
        static Color HarborTokenColor(string name) {
            var palette=harborMica?harborMicaPalette:harborSolidPalette;
            return (Color)ColorConverter.ConvertFromString(palette[name][harborLight?1:0]);
        }
        static SolidColorBrush Token(string name) {
            SolidColorBrush brush;
            if(!harborTokenBrushes.TryGetValue(name,out brush)||brush.IsFrozen) {
                brush=new SolidColorBrush(HarborTokenColor(name));
                harborTokenBrushes[name]=brush;
            }
            return brush;
        }
        static Color HarborColor(string value) {
            var c=(Color)ColorConverter.ConvertFromString(value);
            foreach(var entry in harborMicaPalette)if(c==(Color)ColorConverter.ConvertFromString(entry.Value[0]))return HarborTokenColor(entry.Key);
            foreach(var entry in harborSolidPalette)if(c==(Color)ColorConverter.ConvertFromString(entry.Value[0]))return HarborTokenColor(entry.Key);
            if(c.A==0)return c;
            double level=(c.R*.2126+c.G*.7152+c.B*.0722)/255;
            if(Math.Max(c.R,Math.Max(c.G,c.B))-Math.Min(c.R,Math.Min(c.G,c.B))>55 && c.R>150 && c.G<110) return HarborTokenColor("TextPrimary");
            if(level<.10)return HarborTokenColor("BgPrimary");
            if(level<.17)return HarborTokenColor("BgSurface");
            if(level<.30)return HarborTokenColor("BgElevated");
            if(level<.66)return HarborTokenColor("TextMuted");
            return HarborTokenColor("TextPrimary");
        }
        static SolidColorBrush HarborBrush(string value) {
            SolidColorBrush brush;
            if(!harborBrushes.TryGetValue(value,out brush)||brush.IsFrozen){brush=new SolidColorBrush(HarborColor(value));harborBrushes[value]=brush;}
            return brush;
        }
        void InitializeHarborTheme() {
            try { var p=File.ReadAllText(HarborPreferencePath).Trim();if(p=="dark"||p=="light"||p=="system")harborPreference=p; }catch(IOException){}catch(UnauthorizedAccessException){}
            var picker=new ComboBox{Width=115,Margin=new Thickness(0),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top};
            harborThemePicker=picker;picker.Items.Add("System");picker.Items.Add("Dark");picker.Items.Add("Light");picker.SelectedIndex=harborPreference=="dark"?1:harborPreference=="light"?2:0;
            picker.ToolTip="Application theme";
            System.Windows.Automation.AutomationProperties.SetName(picker,"Application theme");
            picker.SelectionChanged+=(s,e)=>{harborPreference=picker.SelectedIndex==1?"dark":picker.SelectedIndex==2?"light":"system";try{Directory.CreateDirectory(Path.GetDirectoryName(HarborPreferencePath));File.WriteAllText(HarborPreferencePath,harborPreference);}catch(IOException){}catch(UnauthorizedAccessException){}ApplyHarborTheme();};
            picker.HorizontalAlignment=HorizontalAlignment.Stretch;picker.Width=double.NaN;harborFooter.Children.Add(picker);
            SystemEvents.UserPreferenceChanged+=HarborSystemChanged;
            Closed+=(s,e)=>SystemEvents.UserPreferenceChanged-=HarborSystemChanged;
            ApplyHarborTheme();
        }
        void HarborSystemChanged(object sender,UserPreferenceChangedEventArgs args){if(harborPreference=="system")Dispatcher.BeginInvoke(new Action(ApplyHarborTheme));}
        void ApplyHarborTheme(){
            bool systemLight=true;
            try{using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")){if(key!=null)systemLight=Convert.ToInt32(key.GetValue("AppsUseLightTheme",1))!=0;}}catch(System.Security.SecurityException){}
            harborLight=harborPreference=="light"||(harborPreference=="system"&&systemLight);
            harborMica=ApplyHarborBackdrop();
            foreach(string key in harborTokenBrushes.Keys.ToArray()){var brush=harborTokenBrushes[key];var color=HarborTokenColor(key);if(!brush.IsFrozen)brush.Color=color;else harborTokenBrushes[key]=new SolidColorBrush(color);}
            foreach(string key in harborBrushes.Keys.ToArray()){var brush=harborBrushes[key];var color=HarborColor(key);if(!brush.IsFrozen)brush.Color=color;else harborBrushes[key]=new SolidColorBrush(color);}
            foreach(ResourceDictionary dictionary in Resources.MergedDictionaries){
                foreach(object key in new System.Collections.ArrayList(dictionary.Keys)){
                    var brush=dictionary[key] as SolidColorBrush;
                    if(brush==null)continue;
                    var name=key as string;
                    if(name!=null && harborMicaPalette.ContainsKey(name)){
                        var color=HarborTokenColor(name);
                        if(!brush.IsFrozen)brush.Color=color;else dictionary[key]=new SolidColorBrush(color);
                    }else if(name==null || name=="Ink" || name=="Muted" || name=="Accent"){
                        string source;
                        string identity=key.ToString();if(!harborSources.TryGetValue(identity,out source)){source=brush.Color.ToString();harborSources[identity]=source;}
                        var color=name=="Muted"?HarborTokenColor("TextMuted"):name=="Ink"?HarborTokenColor("TextPrimary"):HarborColor(source);
                        if(!brush.IsFrozen)brush.Color=color;else dictionary[key]=new SolidColorBrush(color);
                    }
                }
            }
            Resources["HarborPrimaryForeground"]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(harborLight?"#FFF7F7F5":"#FF101112"));
            Background=harborMica?Brushes.Transparent:Token("BgPrimary");
            canvas.Background=Token("BgPrimary");
            if(Application.Current!=null)foreach(Window child in Application.Current.Windows)if(child!=this)ApplyWindowChrome(child);
        }
        readonly Dictionary<string,string> harborSources=new Dictionary<string,string>();
        internal void TestHarborThemes(){
            ToggleSidebar();UpdateLayout();
            Check(harborCollapse.ActualWidth>=44&&System.Windows.Automation.AutomationProperties.GetName(harborCollapse)=="Expand navigation","Compact navigation keeps a named expand button");
            Capture(Path.Combine(CaptureDir,"interface-sidebar-collapsed.png"));
            Check(canvas.ColumnDefinitions[0].Width.Value==CompactSidebarWidth&&harborFooter.Visibility==Visibility.Collapsed,"Compact navigation retains icons and defers the theme picker to Settings");
            ToggleSidebar();
            Check(canvas.ColumnDefinitions[0].Width.Value==ExpandedSidebarWidth&&harborFooter.Visibility==Visibility.Visible,"Expanded navigation shows labels and the theme picker");
            sidebarOverride=null;
            ApplySidebarMode();
            Check(((Grid)libraryHome).Children.OfType<GridSplitter>().Any(),"Game list divider exposes a draggable splitter");
            var regular=new Typeface(FontFamily,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);
            var medium=new Typeface(FontFamily,FontStyles.Normal,FontWeights.Medium,FontStretches.Normal);
            var bold=new Typeface(FontFamily,FontStyles.Normal,FontWeights.Bold,FontStretches.Normal);
            GlyphTypeface regularFace,mediumFace,boldFace;
            Check(regular.TryGetGlyphTypeface(out regularFace)&&medium.TryGetGlyphTypeface(out mediumFace)&&bold.TryGetGlyphTypeface(out boldFace)
                && regularFace.FamilyNames.Values.Any(x=>x.IndexOf("Google Sans",StringComparison.OrdinalIgnoreCase)>=0)
                && mediumFace.Weight==FontWeights.Medium && boldFace.Weight==FontWeights.Bold
                && regularFace.StyleSimulations==StyleSimulations.None && mediumFace.StyleSimulations==StyleSimulations.None,
                "Embedded Google Sans resolves authentic Regular, Medium and Bold weights without faux simulation");
            string previous=harborPreference;
            foreach(string mode in new[]{"dark","light"}){
                harborPreference=mode;ApplyHarborTheme();UpdateLayout();PumpDispatcher();
                Check(harborLight==(mode=="light"),"Harbor applies "+mode+" preference");
                var surface=((SolidColorBrush)FindResource("BgSurface")).Color;
                var elevated=((SolidColorBrush)FindResource("BgElevated")).Color;
                var sidebar=((SolidColorBrush)FindResource("BgSidebar")).Color;
                var primary=((SolidColorBrush)FindResource("BgPrimary")).Color;
                var popup=((SolidColorBrush)FindResource("BgPopup")).Color;
                Check(Token("TextPrimary").Color!=Token("BgPrimary").Color&&elevated!=surface&&sidebar!=primary,"Harbor preserves distinct semantic surface, border and sidebar tokens in "+mode);
                if(harborMica) Check(Background==Brushes.Transparent&&primary.A<100&&sidebar.A<140&&surface.A>=150&&popup.A>=240,"Windows 11 Mica applies translucent canvas, sidebar and card layers with near-opaque popups in "+mode);
                string folder=Path.Combine(CaptureDir,"harbor-"+mode);Directory.CreateDirectory(folder);CapturePages(folder);
            }
            harborPreference=previous;ApplyHarborTheme();
        }
    }
}
