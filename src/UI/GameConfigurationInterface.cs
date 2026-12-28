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
            var heading=SectionHeading("Current setup","");heading.Margin=new Thickness(0,0,0,12);column.Children.Add(heading);
            column.Children.Add(Facts(170,GameFacts(game,manifest)));
            var path=MutedText(game.Executable,13);path.Margin=new Thickness(0,16,0,0);path.TextTrimming=TextTrimming.CharacterEllipsis;path.TextWrapping=TextWrapping.NoWrap;path.ToolTip=game.Executable;column.Children.Add(path);
            var links=new WrapPanel{Margin=new Thickness(-8,12,0,-4)};
            links.Children.Add(WorkflowButton("Change load method",()=>OpenGameAction(game,"proxy"),"Quiet"));
            links.Children.Add(WorkflowButton("Check OptiPatcher",()=>OpenGameAction(game,"patcher"),"Quiet"));
            links.Children.Add(WorkflowButton("Open folder",()=>Shell(game.Folder),"Quiet"));
            foreach(Button link in links.Children){link.Padding=new Thickness(8,6,8,6);link.Margin=new Thickness(0,0,8,4);}
            column.Children.Add(links);
            return Card(column,new Thickness(16));
        }

        static string Capitalized(string text){return char.ToUpperInvariant(text[0])+text.Substring(1);}

        static List<KeyValuePair<string,string>> GameFacts(InstalledGame game,GameManifest manifest)
        {
            DateTime updated;var invariant=System.Globalization.CultureInfo.InvariantCulture;
            string when=string.IsNullOrWhiteSpace(game.UpdatedUtc)?"Not recorded":
                DateTime.TryParse(game.UpdatedUtc,invariant,System.Globalization.DateTimeStyles.RoundtripKind,out updated)?updated.ToLocalTime().ToString("yyyy-MM-dd HH:mm",invariant):game.UpdatedUtc;
            return new List<KeyValuePair<string,string>>{
                new KeyValuePair<string,string>("Status",game.Status),
                new KeyValuePair<string,string>("OptiScaler",manifest==null?game.OptiScaler??"Unknown":manifest.optiscaler??"Unknown"),
                new KeyValuePair<string,string>("Streamline",manifest==null||string.IsNullOrWhiteSpace(manifest.streamline)?"Not recorded":manifest.streamline),
                new KeyValuePair<string,string>("Load method",ProxyLabel(manifest==null?game.Proxy:manifest.proxy)),
                new KeyValuePair<string,string>("OptiPatcher",manifest==null||string.IsNullOrWhiteSpace(manifest.patcher)?"Not recorded":Capitalized(manifest.patcher)),
                new KeyValuePair<string,string>("Ray Reconstruction plugin",RayReconstructionPlugin(game.Executable)??"None"),
                new KeyValuePair<string,string>("Updated",when)};
        }

        // The settings people check most, read from the game's own INI. Null when there is no readable file.
        static List<KeyValuePair<string,string>> GameConfigurationFacts(InstalledGame game)
        {
            string path=Path.Combine(game.Folder,"OptiScaler.ini");
            if(!File.Exists(path))return null;
            try
            {
                var doc=new IniDocument(path);
                var facts=new[]{new[]{"DirectX 12 upscaler","ini.dx12_upscaler"},new[]{"Frame generation","ini.fg_enabled"},new[]{"Frame generation output","ini.fg_output"},new[]{"DLSS preset","ini.dlss_preset"}}.Select(x=>{
                    var field=ProfileFields.First(y=>y.ConfigKey==x[1]);string value=doc.Get(field.Section,field.Key);
                    var option=field.Options.FirstOrDefault(y=>y.Value.Equals(value,StringComparison.OrdinalIgnoreCase));
                    return new KeyValuePair<string,string>(x[0],option==null?value:option.Label);}).ToList();
                facts.Add(new KeyValuePair<string,string>("GPU spoofing",SpoofingChoices().First(x=>x.Value==DetectSpoofing(doc)).Label));
                return facts;
            }
            catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}catch(AppError){return null;}
        }

        static Choice[] SpoofingChoices()
        {
            return new[]{new Choice("auto","Automatic"),new Choice("off","Disabled"),new Choice("streamline","Streamline only"),new Choice("full","Full spoofing"),new Choice("custom","Custom settings")};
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
                var missing=StrongText("OptiScaler.ini is missing in this game folder. Open Overview and select Repair to restore it.");
                missing.Margin=new Thickness(0,12,0,0);column.Children.Add(missing);
                gameSave=null;gameRevert=null;gameSettingsStatus=null;gameSpoof=null;
                return Card(column,new Thickness(16));
            }
            // Heading, state and actions stay together on top; each group below is one card.
            gameSettingsStatus=MutedText("",13);gameSettingsStatus.VerticalAlignment=VerticalAlignment.Center;AutomationProperties.SetName(gameSettingsStatus,"Configuration status");
            var tools=new WrapPanel{Margin=new Thickness(0,12,0,0)};
            gameSave=MakeButton("Save configuration",()=>{if(busy)return;SaveGameSettings();},"Primary");gameSave.Margin=new Thickness(0,0,8,0);
            gameRevert=MakeButton("Revert",()=>{if(busy)return;LoadGameSettings();gameSettingsStatus.Text="Changes discarded.";});gameRevert.Margin=new Thickness(0,0,8,0);
            gameActions.Add(gameSave);gameActions.Add(gameRevert);
            var all=WorkflowButton("All settings…",()=>OpenGameAction(game,"edit"),"Quiet");all.Margin=new Thickness(0,0,8,0);
            tools.Children.Add(gameSave);tools.Children.Add(gameRevert);tools.Children.Add(all);tools.Children.Add(gameSettingsStatus);
            column.Children.Add(tools);
            var cards=Columns(380,4);
            foreach(var group in GameSettingGroups)
            {
                var section=Column();
                section.Children.Add(SectionHeading(group[0],group[0]=="Frame generation"?"\uE7F4":group[0]=="Upscalers"?"\uE740":"\uE950"));
                var fields=new HarborColumns{MinColumn=170,MaxColumns=2,Margin=new Thickness(0,12,0,0)};section.Children.Add(fields);
                foreach(string key in group.Skip(1))
                {
                    var combo=new ComboBox{Margin=new Thickness(0,4,0,0)};
                    string label;
                    if(key=="spoofing")
                    {
                        label="GPU spoofing";
                        foreach(var option in SpoofingChoices())combo.Items.Add(option);
                        gameSpoof=combo;
                    }
                    else
                    {
                        var field=ProfileFields.First(x=>x.ConfigKey==key);label=field.Label;
                        foreach(var option in field.Options)combo.Items.Add(new Choice(option.Value,option.Label));
                        gameEditors[key]=combo;
                    }
                    var cell=Column();var caption=StrongText(label,13);cell.Children.Add(caption);
                    UseCompactCombo(combo,label);
                    string tracked=key;
                    combo.SelectionChanged+=(s,e)=>{if(gameSettingsLoading)return;gameDirty.Add(tracked);UpdateGameSettingsState();};
                    gameActions.Add(combo);cell.Children.Add(combo);fields.Children.Add(cell);
                }
                var card=Card(section,new Thickness(16));card.Margin=new Thickness(0);cards.Children.Add(card);
            }
            LoadGameSettings();
            var layout=Column();layout.Children.Add(Card(column,new Thickness(16)));layout.Children.Add(cards);
            return layout;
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
