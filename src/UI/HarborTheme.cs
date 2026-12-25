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
        // Content, cards and popups are opaque in every theme. Mica is drawn by Windows and only shows through the title
        // bar and the navigation pane, so text always sits on a known colour.
        static readonly Dictionary<string,string[]> harborSolidPalette=new Dictionary<string,string[]> {
            {"BgSidebar",new[]{"#FF202124","#FFF1F3F6"}},
            {"BgPrimary",new[]{"#FF17181B","#FFFAFBFC"}},
            {"BgSurface",new[]{"#FF202226","#FFFFFFFF"}},
            {"BgElevated",new[]{"#FF2B2E33","#FFECEEF2"}},
            {"BgHover",new[]{"#FF34383E","#FFE2E5EA"}},
            {"BorderSubtle",new[]{"#FF34373D","#FFDADDE3"}},
            {"BgPopup",new[]{"#FF26292E","#FFFFFFFF"}},
            {"TextPrimary",new[]{"#FFF4F5F7","#FF16181C"}},
            {"TextMuted",new[]{"#FFB4BAC4","#FF535963"}},
            {"Transparent",new[]{"#0017181B","#00FAFBFC"}},
            {"NavHover",new[]{"#12FFFFFF","#0C000000"}},
            {"NavSelected",new[]{"#1EFFFFFF","#15000000"}},
            {"Success",new[]{"#FF62D394","#FF1B7743"}},
            {"Warning",new[]{"#FFF0BE55","#FF855500"}},
            {"Error",new[]{"#FFFF8A80","#FFB3261E"}},
            {"Info",new[]{"#FF7CBDF2","#FF1C5C98"}}
        };
        // One accent, taken from Windows (Settings > Personalization > Colors) and adjusted for contrast.
        static Color harborAccent=Color.FromRgb(0x60,0xCD,0xFF),harborAccentText=Color.FromRgb(0x10,0x11,0x12),harborAccentSoft=Color.FromRgb(0x2A,0x3D,0x49);
        static readonly string[] AccentTokens={"Accent","AccentText","AccentSoft"};
        static bool IsHarborToken(string name){return harborSolidPalette.ContainsKey(name)||AccentTokens.Contains(name);}
        static Color SolidColor(string name,bool light){return (Color)ColorConverter.ConvertFromString(harborSolidPalette[name][light?1:0]);}
        static Color Mix(Color from,Color to,double amount){
            Func<byte,byte,byte> channel=(a,b)=>(byte)Math.Round(a+(b-a)*amount);
            return Color.FromRgb(channel(from.R,to.R),channel(from.G,to.G),channel(from.B,to.B));
        }
        static double ContrastRatio(Color a,Color b){
            Func<byte,double> channel=v=>{double c=v/255.0;return c<=0.03928?c/12.92:Math.Pow((c+0.055)/1.055,2.4);};
            Func<Color,double> luminance=c=>0.2126*channel(c.R)+0.7152*channel(c.G)+0.0722*channel(c.B);
            double l1=luminance(a),l2=luminance(b);return (Math.Max(l1,l2)+0.05)/(Math.Min(l1,l2)+0.05);
        }
        // Windows stores eight shades of the accent, lightest first; its own controls use the 2nd in dark mode and the 5th in light mode.
        static Color WindowsAccent(bool light){
            if(!TestMode)try{using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent")){
                var shades=key==null?null:key.GetValue("AccentPalette") as byte[];int at=light?16:4;
                if(shades!=null&&shades.Length>=32)return Color.FromRgb(shades[at],shades[at+1],shades[at+2]);
            }}catch(System.Security.SecurityException){}catch(IOException){}catch(UnauthorizedAccessException){}
            return light?Color.FromRgb(0x00,0x5F,0xB8):Color.FromRgb(0x60,0xCD,0xFF);
        }
        // Any accent the user picks must stay readable as text on every surface and as a button fill.
        static Color ReadableAccent(Color accent,bool light){
            var surfaces=new[]{"BgPrimary","BgSurface","BgElevated","BgHover"}.Select(x=>SolidColor(x,light)).ToArray();
            for(int step=0;step<60&&surfaces.Any(x=>ContrastRatio(accent,x)<4.6);step++)accent=Mix(accent,light?Colors.Black:Colors.White,0.06);
            return accent;
        }
        static void UpdateAccent(Color accent){
            harborAccent=ReadableAccent(accent,harborLight);
            var dark=Color.FromRgb(0x10,0x11,0x12);harborAccentText=ContrastRatio(dark,harborAccent)>=ContrastRatio(Colors.White,harborAccent)?dark:Colors.White;
            harborAccentSoft=Mix(SolidColor("BgSurface",harborLight),harborAccent,harborLight?0.10:0.16);
        }
        static Color HarborTokenColor(string name) {
            if(name=="Accent")return harborAccent;if(name=="AccentText")return harborAccentText;if(name=="AccentSoft")return harborAccentSoft;
            return SolidColor(name,harborLight);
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
            // Shown in Settings only; this control keeps the stored value.
            var picker=new ComboBox{Width=115,Margin=new Thickness(0),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top};
            harborThemePicker=picker;picker.Items.Add("System");picker.Items.Add("Dark");picker.Items.Add("Light");picker.SelectedIndex=harborPreference=="dark"?1:harborPreference=="light"?2:0;
            picker.ToolTip="Application theme";
            System.Windows.Automation.AutomationProperties.SetName(picker,"Application theme");
            picker.SelectionChanged+=(s,e)=>{harborPreference=picker.SelectedIndex==1?"dark":picker.SelectedIndex==2?"light":"system";try{Directory.CreateDirectory(Path.GetDirectoryName(HarborPreferencePath));File.WriteAllText(HarborPreferencePath,harborPreference);}catch(IOException){}catch(UnauthorizedAccessException){}ApplyHarborTheme();};
            SystemEvents.UserPreferenceChanged+=HarborSystemChanged;
            Closed+=(s,e)=>SystemEvents.UserPreferenceChanged-=HarborSystemChanged;
            ApplyHarborTheme();
        }
        void HarborSystemChanged(object sender,UserPreferenceChangedEventArgs args){if(args.Category==UserPreferenceCategory.General||args.Category==UserPreferenceCategory.Color||args.Category==UserPreferenceCategory.VisualStyle)Dispatcher.BeginInvoke(new Action(ApplyHarborTheme));}
        void ApplyHarborTheme(){
            bool systemLight=true;
            try{using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")){if(key!=null)systemLight=Convert.ToInt32(key.GetValue("AppsUseLightTheme",1))!=0;}}catch(System.Security.SecurityException){}
            harborLight=harborPreference=="light"||(harborPreference=="system"&&systemLight);
            UpdateAccent(WindowsAccent(harborLight));
            harborMica=ApplyWindowChrome(this);
            foreach(string key in harborTokenBrushes.Keys.ToArray()){var brush=harborTokenBrushes[key];var color=HarborTokenColor(key);if(!brush.IsFrozen)brush.Color=color;else harborTokenBrushes[key]=new SolidColorBrush(color);}
            foreach(string key in harborBrushes.Keys.ToArray()){var brush=harborBrushes[key];var color=HarborColor(key);if(!brush.IsFrozen)brush.Color=color;else harborBrushes[key]=new SolidColorBrush(color);}
            foreach(ResourceDictionary dictionary in Resources.MergedDictionaries){
                foreach(object key in new System.Collections.ArrayList(dictionary.Keys)){
                    var brush=dictionary[key] as SolidColorBrush;
                    if(brush==null)continue;
                    var name=key as string;
                    if(name!=null && IsHarborToken(name)){
                        var color=HarborTokenColor(name);
                        if(!brush.IsFrozen)brush.Color=color;else dictionary[key]=new SolidColorBrush(color);
                    }else if(name==null || name=="Ink" || name=="Muted"){
                        string source;
                        string identity=key.ToString();if(!harborSources.TryGetValue(identity,out source)){source=brush.Color.ToString();harborSources[identity]=source;}
                        var color=name=="Muted"?HarborTokenColor("TextMuted"):name=="Ink"?HarborTokenColor("TextPrimary"):HarborColor(source);
                        if(!brush.IsFrozen)brush.Color=color;else dictionary[key]=new SolidColorBrush(color);
                    }
                }
            }
            Resources["HarborPrimaryForeground"]=new SolidColorBrush(harborAccentText);
            // Mica shows wherever nothing is painted: the title bar and the navigation pane around the opaque content layer.
            canvas.Background=harborMica?Brushes.Transparent:Token("BgSidebar");
            if(Application.Current!=null)foreach(Window child in Application.Current.Windows)if(child!=this)ApplyWindowChrome(child);
        }
        readonly Dictionary<string,string> harborSources=new Dictionary<string,string>();
        internal void TestHarborThemes(){
            ToggleSidebar();UpdateLayout();
            Check(harborCollapse.ActualWidth>=44&&System.Windows.Automation.AutomationProperties.GetName(harborCollapse)=="Expand navigation"&&sidebarSettingsLabel.Visibility==Visibility.Collapsed,"Compact navigation keeps a named expand button");
            Capture(Path.Combine(CaptureDir,"interface-sidebar-collapsed.png"));
            Check(canvas.ColumnDefinitions[0].Width.Value==CompactSidebarWidth&&sidebarLabels.All(x=>x.Visibility==Visibility.Collapsed),"Compact navigation retains icons only");
            ToggleSidebar();
            Check(canvas.ColumnDefinitions[0].Width.Value==ExpandedSidebarWidth&&sidebarLabels.All(x=>x.Visibility==Visibility.Visible),"Expanded navigation shows labels");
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
                Check(new[]{primary,surface,elevated,popup}.All(x=>x.A==255)&&((SolidColorBrush)contentLayer.Background).Color==primary,"Content, cards and popups stay opaque in "+mode);
                if(harborMica) Check(Background==Brushes.Transparent&&canvas.Background==Brushes.Transparent&&navigationPane.Background==null&&contentLayer.CornerRadius.TopLeft>0,"Mica shows only through the title bar and the navigation pane in "+mode);
                foreach(string accent in new[]{"#FF0078D4","#FFFFB900","#FFE81123","#FF000000","#FFFFFFFF","#FF636FAA"}){
                    UpdateAccent((Color)ColorConverter.ConvertFromString(accent));
                    Check(new[]{"BgPrimary","BgSurface","BgElevated","BgHover"}.All(x=>ContrastRatio(harborAccent,SolidColor(x,harborLight))>=4.5)&&ContrastRatio(harborAccentText,harborAccent)>=4.5&&ContrastRatio(harborAccent,harborAccentSoft)>=4,"Windows accent "+accent+" stays readable in "+mode);
                }
                ApplyHarborTheme();
                string folder=Path.Combine(CaptureDir,"harbor-"+mode);Directory.CreateDirectory(folder);CapturePages(folder);
            }
            harborPreference=previous;ApplyHarborTheme();
        }
    }
}
