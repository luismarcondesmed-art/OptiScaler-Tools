using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

internal static partial class Program
{
    static string DetectSpoofing(IniDocument doc)
    {
        string[] keys={"StreamlineSpoofing","Dxgi","Vulkan","VulkanExtensionSpoofing","Registry","User32","SpoofHAGS"};
        if(keys.All(x=>doc.Get("Spoofing",x)=="auto"))return "auto";
        if(keys.All(x=>doc.Get("Spoofing",x)=="true"))return "full";
        if(keys.All(x=>doc.Get("Spoofing",x)=="false"))return "off";
        if(doc.Get("Spoofing","StreamlineSpoofing")=="true"&&keys.Where(x=>x!="StreamlineSpoofing"&&x!="SpoofHAGS").All(x=>doc.Get("Spoofing",x)=="false"))return "streamline";
        return "custom";
    }

    static bool ValidFrameGeneration(string input,string output)
    {
        return input!="nvngxfg"||new[]{"auto","nofg","fsrfg"}.Contains(output);
    }

    static string ProxyLabel(string proxy)
    {
        return proxy=="dxgi"?"dxgi.dll":proxy=="asi"?"OptiScaler.asi + version.dll":proxy=="winmm"?"winmm.dll":string.IsNullOrWhiteSpace(proxy)?"Not recorded":proxy;
    }

    sealed partial class MainWindow
    {
        readonly Dictionary<string,ComboBox> gameEditors=new Dictionary<string,ComboBox>();
        readonly HashSet<string> gameDirty=new HashSet<string>();
        ComboBox gameSpoof;
        Button gameSave,gameRevert;
        TextBlock gameSettingsStatus;
        string gameIniPath;
        bool gameSettingsLoading;

        static readonly string[][] GameSettingGroups={
            new[]{"Upscalers","ini.dx11_upscaler","ini.dx12_upscaler","ini.vulkan_upscaler"},
            new[]{"Frame generation","ini.fg_enabled","ini.fg_input","ini.fg_output","ini.fg_replacement"},
            new[]{"FSR","ini.fsr_upscaler_index","ini.fsr_fg_index","ini.fsr4_model"},
            new[]{"DLSS and compatibility","ini.dlss_preset","spoofing"}
        };

        TextBlock MutedText(string value,double size=13)
        {
            var text=new TextBlock{Text=value,FontSize=size,TextWrapping=TextWrapping.Wrap};
            text.SetResourceReference(TextBlock.ForegroundProperty,"TextMuted");
            return text;
        }

        TextBlock StrongText(string value,double size=14)
        {
            var text=new TextBlock{Text=value,FontSize=size,FontWeight=FontWeights.Medium,TextWrapping=TextWrapping.Wrap};
            text.SetResourceReference(TextBlock.ForegroundProperty,"TextPrimary");
            return text;
        }

        // Read-only overview of what is installed in the selected game, with shortcuts to change it.
        FrameworkElement GameSetupSummary(InstalledGame game)
        {
            var manifest=ReadGameManifest(game.Folder);
            var column=Column();
            var heading=SectionHeading("Current setup","");heading.Margin=new Thickness(0,0,0,10);column.Children.Add(heading);
            var facts=new UniformGrid{Columns=3};
            Action<string,string> fact=(label,value)=>{
                var cell=Column();cell.Margin=new Thickness(0,0,16,10);
                cell.Children.Add(MutedText(label,12.5));
                var shown=StrongText(value);AutomationProperties.SetName(shown,label+": "+value);cell.Children.Add(shown);
                facts.Children.Add(cell);
            };
            fact("Status",game.Status);
            fact("OptiScaler",manifest==null?game.OptiScaler??"Unknown":manifest.optiscaler??"Unknown");
            fact("Streamline",manifest==null||string.IsNullOrWhiteSpace(manifest.streamline)?"Not recorded":manifest.streamline);
            fact("Load method",ProxyLabel(manifest==null?game.Proxy:manifest.proxy));
            fact("OptiPatcher",manifest==null||string.IsNullOrWhiteSpace(manifest.patcher)?"Not recorded":manifest.patcher);
            DateTime updated;
            fact("Updated",string.IsNullOrWhiteSpace(game.UpdatedUtc)?"Not recorded":
                DateTime.TryParse(game.UpdatedUtc,System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.RoundtripKind,out updated)?updated.ToLocalTime().ToString("yyyy-MM-dd HH:mm",System.Globalization.CultureInfo.InvariantCulture):game.UpdatedUtc);
            column.Children.Add(facts);
            var path=MutedText(game.Executable,12.5);path.TextTrimming=TextTrimming.CharacterEllipsis;path.TextWrapping=TextWrapping.NoWrap;path.ToolTip=game.Executable;column.Children.Add(path);
            var links=new WrapPanel{Margin=new Thickness(0,10,0,0)};
            links.Children.Add(WorkflowButton("Change load method",()=>OpenGameAction(game,"proxy"),"Quiet"));
            links.Children.Add(WorkflowButton("Check OptiPatcher",()=>OpenGameAction(game,"patcher"),"Quiet"));
            links.Children.Add(WorkflowButton("Open folder",()=>Shell(game.Folder),"Quiet"));
            column.Children.Add(links);
            var card=Card(column,new Thickness(14));card.Margin=new Thickness(0,0,0,12);
            return card;
        }

        // The game's own OptiScaler.ini, edited in place. Saving keeps comments and writes OptiScaler.ini.bak.
        FrameworkElement GameSettingsCard(InstalledGame game)
        {
            gameEditors.Clear();gameDirty.Clear();gameIniPath=Path.Combine(game.Folder,"OptiScaler.ini");
            var column=Column();
            var heading=SectionHeading("OptiScaler settings","");heading.Margin=new Thickness(0,0,0,4);column.Children.Add(heading);
            column.Children.Add(MutedText("Read from this game's OptiScaler.ini. Updates keep these values; saving keeps a backup as OptiScaler.ini.bak."));
            if(!File.Exists(gameIniPath))
            {
                var missing=StrongText("OptiScaler.ini is missing in this game folder. Select Repair / reinstall above and update to restore it.");
                missing.Margin=new Thickness(0,12,0,0);column.Children.Add(missing);
                gameSave=null;gameRevert=null;gameSettingsStatus=null;gameSpoof=null;
                var empty=Card(column,new Thickness(14));empty.Margin=new Thickness(0,12,0,0);return empty;
            }
            var groups=new UniformGrid{Columns=2,Margin=new Thickness(0,12,0,0)};
            foreach(var group in GameSettingGroups)
            {
                var section=Column();section.Margin=new Thickness(0,0,20,12);
                var title=StrongText(group[0],14);title.Margin=new Thickness(0,0,0,6);section.Children.Add(title);
                foreach(string key in group.Skip(1))
                {
                    var row=new DockPanel{Margin=new Thickness(0,0,0,6)};
                    var combo=new ComboBox();
                    string label;
                    if(key=="spoofing")
                    {
                        label="GPU spoofing";
                        foreach(var option in new[]{new Choice("auto","Automatic"),new Choice("off","Disabled"),new Choice("streamline","Streamline only"),new Choice("full","Full spoofing"),new Choice("custom","Custom settings")})combo.Items.Add(option);
                        gameSpoof=combo;
                    }
                    else
                    {
                        var field=ProfileFields.First(x=>x.ConfigKey==key);label=field.Label;
                        foreach(var option in field.Options)combo.Items.Add(new Choice(option.Value,option.Label));
                        gameEditors[key]=combo;
                    }
                    var caption=MutedText(label,13.5);caption.Width=170;caption.VerticalAlignment=VerticalAlignment.Center;caption.TextWrapping=TextWrapping.NoWrap;caption.TextTrimming=TextTrimming.CharacterEllipsis;caption.ToolTip=label;
                    row.Children.Add(caption);
                    UseCompactCombo(combo,label);combo.MinWidth=180;
                    string tracked=key;
                    combo.SelectionChanged+=(s,e)=>{if(gameSettingsLoading)return;gameDirty.Add(tracked);UpdateGameSettingsState();};
                    gameActions.Add(combo);row.Children.Add(combo);section.Children.Add(row);
                }
                groups.Children.Add(section);
            }
            column.Children.Add(groups);
            var tools=new WrapPanel{Margin=new Thickness(0,4,0,0)};
            gameSave=MakeButton("Save configuration",()=>{if(busy)return;SaveGameSettings();});gameSave.Margin=new Thickness(0,0,8,8);
            gameRevert=MakeButton("Revert",()=>{if(busy)return;LoadGameSettings();gameSettingsStatus.Text="Changes discarded.";},"Quiet");gameRevert.Margin=new Thickness(0,0,8,8);
            gameActions.Add(gameSave);gameActions.Add(gameRevert);
            tools.Children.Add(gameSave);tools.Children.Add(gameRevert);
            tools.Children.Add(WorkflowButton("All settings…",()=>OpenGameAction(game,"edit"),"Quiet"));
            column.Children.Add(tools);
            gameSettingsStatus=MutedText("",13);AutomationProperties.SetName(gameSettingsStatus,"Configuration status");column.Children.Add(gameSettingsStatus);
            LoadGameSettings();
            var card=Card(column,new Thickness(14));card.Margin=new Thickness(0,12,0,0);
            return card;
        }

        void LoadGameSettings()
        {
            if(gameIniPath==null||!File.Exists(gameIniPath)||gameSpoof==null)return;
            var doc=new IniDocument(gameIniPath);var entries=doc.Entries();
            gameSettingsLoading=true;
            try
            {
                foreach(var pair in gameEditors)
                {
                    var field=ProfileFields.First(x=>x.ConfigKey==pair.Key);
                    SetChoice(pair.Value,doc.Get(field.Section,field.Key));
                    var entry=entries.FirstOrDefault(x=>x.Section.Equals(field.Section,StringComparison.OrdinalIgnoreCase)&&x.Key.Equals(field.Key,StringComparison.OrdinalIgnoreCase));
                    pair.Value.ToolTip=entry==null?"["+field.Section+"] "+field.Key:IniHelp(entry);
                }
                SetChoice(gameSpoof,DetectSpoofing(doc));
                gameSpoof.ToolTip="A preset for the spoofing switches. Custom settings keeps the individual switches as they are; use All settings to change them.";
            }
            finally{gameSettingsLoading=false;}
            gameDirty.Clear();
            if(gameSettingsStatus!=null)gameSettingsStatus.Text="";
            UpdateGameSettingsState();
        }

        bool GameSettingsValid()
        {
            return !gameEditors.ContainsKey("ini.fg_input")||ValidFrameGeneration(Selected(gameEditors["ini.fg_input"]),Selected(gameEditors["ini.fg_output"]));
        }

        void UpdateGameSettingsState()
        {
            if(gameSave==null)return;
            bool valid=GameSettingsValid();
            gameSave.IsEnabled=!busy&&gameDirty.Count>0&&valid;
            gameRevert.IsEnabled=!busy&&gameDirty.Count>0;
            if(gameSettingsStatus==null)return;
            if(!valid)gameSettingsStatus.Text="NvngxFG input requires FSR FG output. Choose a different input for XeFG or DLSSG output.";
            else if(gameDirty.Count>0)gameSettingsStatus.Text=gameDirty.Count==1?"1 unsaved change. Updating this game saves it first.":gameDirty.Count+" unsaved changes. Updating this game saves them first.";
            else if(gameSettingsStatus.Text.StartsWith("NvngxFG")||gameSettingsStatus.Text.Contains("unsaved"))gameSettingsStatus.Text="";
        }

        internal void SaveGameSettings()
        {
            if(gameDirty.Count==0||gameIniPath==null)return;
            if(!File.Exists(gameIniPath))throw new AppError("E_INI_PATH",40,"OptiScaler.ini is missing for this game. Repair or reinstall it, then try again.");
            if(!GameSettingsValid())throw new AppError("E_INI_COMBINATION",40,"NvngxFG input requires FSR FG output. Use a different input for XeFG or DLSSG output.");
            var doc=new IniDocument(gameIniPath);
            foreach(var field in ProfileFields)if(gameDirty.Contains(field.ConfigKey))doc.Set(field.Section,field.Key,Selected(gameEditors[field.ConfigKey]));
            if(gameDirty.Contains("ini.dlss_preset"))doc.Set("DLSS","RenderPresetOverride",Selected(gameEditors["ini.dlss_preset"])=="auto"?"auto":"true");
            if(gameDirty.Contains("spoofing")&&Selected(gameSpoof)!="custom")ApplySpoofing(doc,Selected(gameSpoof));
            doc.Save(true);
            SnapshotEditedGame(gameIniPath);
            WriteEvent("INFO","INI_SAVED","Game configuration saved. The previous file is available as .bak.",new{path=gameIniPath,changed=gameDirty.ToArray()});
            if(editedIni!=null&&dirty.Count==0&&Path.GetFullPath(editedIni).Equals(Path.GetFullPath(gameIniPath),StringComparison.OrdinalIgnoreCase))LoadIni(editedIni);
            LoadGameSettings();
            gameSettingsStatus.Text="Saved. The previous file is kept as OptiScaler.ini.bak.";
        }
    }
}
