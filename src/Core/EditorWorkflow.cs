using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using FilePath=System.IO.Path;

internal static partial class Program
{
    sealed partial class MainWindow
    {
        readonly ComboBox iniSubject=new ComboBox();readonly TextBlock resetHint=new TextBlock();Button resetIni,iniBrowse;
        readonly RadioButton quickView=new RadioButton(),fullView=new RadioButton(),modelsView=new RadioButton();
        ScrollViewer quickPane;
        void BuildEditorPage()
        {
            var page=Page("INI editor","Every OptiScaler.ini setting, for one game or for the package used in new installations.");
            var dock=new DockPanel();
            resetIni=LabelledCommand("Reset to defaults","Reset to defaults","\uE777",StageFactoryDefaults);resetIni.Margin=new Thickness(0,0,8,0);resetIni.VerticalAlignment=VerticalAlignment.Center;
            saveIni=MakeButton("Save changes",async()=>await Execute("ini"),"Primary");saveIni.Margin=new Thickness(0,0,8,0);
            changes.VerticalAlignment=VerticalAlignment.Center;changes.Margin=new Thickness(4,0,8,0);
            var actionsBar=ActionBar(saveIni,resetIni,changes);
            DockPanel.SetDock(actionsBar,Dock.Bottom);dock.Children.Add(actionsBar);

            var source=new Grid{Margin=new Thickness(0,0,0,10)};
            source.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(212)});
            source.ColumnDefinitions.Add(new ColumnDefinition{MaxWidth=720});
            source.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            UseCompactCombo(iniTarget,"Configuration source");
            iniTarget.Items.Add("Package defaults");iniTarget.Items.Add("Installed game");iniTarget.SelectedIndex=0;
            iniTarget.Margin=new Thickness(0,0,6,0);source.Children.Add(iniTarget);Watch(iniTarget);
            UseCompactCombo(iniSubject,"Configuration file");
            iniSubject.Tag="Choose a configuration";iniSubject.Margin=new Thickness(0,0,6,0);
            Grid.SetColumn(iniSubject,1);source.Children.Add(iniSubject);Watch(iniSubject);
            var sourceActions=Row();
            iniBrowse=LabelledCommand("Browse","Browse for an installed executable","\uE8B7",BrowseEditorApplication);
            iniBrowse.Visibility=Visibility.Collapsed;
            sourceActions.Children.Add(iniBrowse);
            sourceActions.Children.Add(LabelledCommand("Reload","Reload configuration","\uE72C",RefreshConfig));
            sourceActions.Children.Add(LabelledCommand("Open file","Open INI in text editor","\uE8A5",ManualConfig));
            foreach(Button tool in sourceActions.Children)tool.Margin=new Thickness(0);
            Grid.SetColumn(sourceActions,2);source.Children.Add(sourceActions);
            DockPanel.SetDock(source,Dock.Top);dock.Children.Add(source);
            iniTarget.SelectionChanged+=(s,e)=>{
                if(refreshing)return;int next=iniTarget.SelectedIndex;
                if(!CanDiscard()){refreshing=true;iniTarget.SelectedIndex=currentIniTarget;refreshing=false;return;}
                currentIniTarget=next;ClearIniSelection();RefreshIniSubjects();LoadSelectedSubject();
            };
            iniSubject.SelectionChanged+=(s,e)=>{if(refreshing)return;if(!CanDiscard()){refreshing=true;SetSubject(editedIni);refreshing=false;return;}LoadSelectedSubject();};

            var views=Row();views.Margin=new Thickness(0,0,0,8);
            foreach(var item in new[]{quickView,modelsView,fullView})
            {
                item.GroupName="EditorView";item.Style=(Style)FindResource("EditorTab");views.Children.Add(item);
            }
            quickView.Content=ActionLabel("Quick controls");
            modelsView.Content=ActionLabel("Models & profiles");
            fullView.Content=ActionLabel("All settings");
            DockPanel.SetDock(views,Dock.Top);dock.Children.Add(views);

            Func<UIElement,UIElement> flat=card=>{((FrameworkElement)card).Margin=new Thickness(0);return card;};
            quickSettings.Children.Add(flat(FieldsCard("Upscaling","\uE740",ProfileFields.Take(3).ToArray(),3)));
            quickSettings.Children.Add(flat(FieldsCard("Frame generation","\uE7F4",ProfileFields.Skip(3).Take(4).ToArray(),2)));
            var spoofBox=Column();spoofBox.Children.Add(SectionHeading("GPU spoofing","\uE950"));
            foreach(var option in new[]{new Choice("auto","Automatic"),new Choice("off","Disabled"),new Choice("streamline","Streamline only"),new Choice("full","Full spoofing"),new Choice("custom","Custom settings")})spoof.Items.Add(option);
            SetChoice(spoof,"auto");UseCompactCombo(spoof,"GPU spoofing");spoof.Margin=new Thickness(0,8,0,0);spoofBox.Children.Add(spoof);
            spoof.SelectionChanged+=(s,e)=>{if(!loadingIni){dirty.Add("spoofing");SyncRawFromQuick();}UpdateSpoofHint();UpdateDirty();};
            Watch(spoof);quickSettings.Children.Add(flat(Card(spoofBox,new Thickness(14,12,14,14))));
            quickSettings.Children.Add(flat(BuildRayRegenerationCard()));

            var models=flat(FieldsCard("Models","\uE950",ProfileFields.Skip(7).ToArray(),2));
            var profileBox=Column();profileBox.Children.Add(SectionHeading("Profiles","\uE8A5"));
            var profileHint=MutedText("Load a set of values into the editor, or keep the current ones as your default for new installations.");profileHint.Margin=new Thickness(0,4,0,10);profileBox.Children.Add(profileHint);
            var profiles=new WrapPanel();
            foreach(var button in new[]{MakeButton("Recommended profile",StageDefaults),MakeButton("Saved profile",StageSavedProfile),MakeButton("Save profile",SaveProfile)})
            {button.Margin=new Thickness(0,0,8,8);profiles.Children.Add(button);}
            profileBox.Children.Add(profiles);
            var profileCard=flat(Card(profileBox,new Thickness(14,12,14,6)));
            var advanced=Columns(380,2);

            var content=new Grid();content.ColumnDefinitions.Add(new ColumnDefinition());content.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(0)});
            quickPane=Scroll(quickSettings);content.Children.Add(quickPane);
            var modelsPane=Scroll(advanced);content.Children.Add(modelsPane);
            BuildAllSettings();content.Children.Add(allSettings);
            // Ultrawide shows quick controls and the complete list side by side, so the tabs step aside there.
            Action changeView=()=>{
                bool split=layoutLevel==2;
                quickPane.Visibility=split||quickView.IsChecked==true?Visibility.Visible:Visibility.Collapsed;
                modelsPane.Visibility=!split&&modelsView.IsChecked==true?Visibility.Visible:Visibility.Collapsed;
                allSettings.Visibility=split||fullView.IsChecked==true?Visibility.Visible:Visibility.Collapsed;
                if(fullView.IsChecked==true)RenderIniRows();
                if(!split&&IsLoaded)Motion.Enter(quickView.IsChecked==true?quickPane:modelsView.IsChecked==true?(UIElement)modelsPane:allSettings,6);
            };
            arrangeEditor=level=>{
                var home=level==0?advanced:quickSettings;
                foreach(var card in new[]{models,profileCard}){advanced.Children.Remove(card);quickSettings.Children.Remove(card);home.Children.Add(card);}
                modelsView.Visibility=level==0?Visibility.Visible:Visibility.Collapsed;views.Visibility=level==2?Visibility.Collapsed:Visibility.Visible;
                content.ColumnDefinitions[1].Width=level==2?new GridLength(1,GridUnitType.Star):new GridLength(0);
                Grid.SetColumn(allSettings,level==2?1:0);allSettings.Margin=new Thickness(level==2?16:0,0,0,0);
                if(level>0&&modelsView.IsChecked==true)quickView.IsChecked=true;
                changeView();
            };
            arrangeEditor(0);
            quickView.Checked+=(s,e)=>changeView();modelsView.Checked+=(s,e)=>changeView();fullView.Checked+=(s,e)=>changeView();
            quickView.IsChecked=true;dock.Children.Add(content);AddBody(page,dock);UpdateDirty();
        }
        // The first visit opens the game selected in the library; the package defaults are rarely what people want to edit.
        bool editorOpened;
        void OpenEditorForSelectedGame()
        {
            if(editorOpened)return;editorOpened=true;
            var game=gameList.SelectedItem as InstalledGame;
            if(game!=null&&iniTarget.SelectedIndex==0&&dirty.Count==0)SelectApplicationIni(FilePath.Combine(game.Folder,"OptiScaler.ini"));
        }
        void SetSubject(string path){iniSubject.SelectedItem=iniSubject.Items.OfType<Choice>().FirstOrDefault(x=>string.Equals(x.Value,path,StringComparison.OrdinalIgnoreCase));}
        void RefreshIniSubjects(string preferred=null){
            bool previous=refreshing;refreshing=true;try{
                var old=iniSubject.SelectedItem as Choice;string selected=preferred??(old==null?null:old.Value);iniSubject.Items.Clear();
                if(iniTarget.SelectedIndex==0){
                    if(Directory.Exists(BuildsRoot))foreach(string folder in Directory.GetDirectories(BuildsRoot).Where(x=>File.Exists(FilePath.Combine(x,"instalacao.json"))).OrderByDescending(Directory.GetLastWriteTimeUtc))iniSubject.Items.Add(new Choice(FilePath.Combine(folder,"OptiScaler.ini"),FilePath.GetFileName(folder)));
                    AddRayRegenerationPackages();
                }
                else{
                    try{foreach(var game in ReadLibrary().games.OrderBy(x=>x.Name))iniSubject.Items.Add(new Choice(FilePath.Combine(game.Folder,"OptiScaler.ini"),game.Name+" · "+game.OptiScaler));}catch(Exception e){status.Text=DescribeException(e);}
                    string manual=preferred??editedIni;if(!string.IsNullOrWhiteSpace(manual)&&!iniSubject.Items.OfType<Choice>().Any(x=>x.Value.Equals(manual,StringComparison.OrdinalIgnoreCase)))iniSubject.Items.Add(new Choice(manual,FilePath.GetFileName(FilePath.GetDirectoryName(manual))+" · selected application"));
                }
                SetSubject(selected);if(iniSubject.SelectedIndex<0&&iniSubject.Items.Count>0)iniSubject.SelectedIndex=0;iniSubject.Tag=iniTarget.SelectedIndex==0?"Choose a prepared nightly":"Choose an installed application";iniBrowse.Visibility=iniTarget.SelectedIndex==1?Visibility.Visible:Visibility.Collapsed;
            }finally{refreshing=previous;}
        }
        void ClearIniSelection(){editedIni=null;dirty.Clear();iniEntries.Clear();rawValues.Clear();iniSubject.ToolTip=null;resetHint.Text="Choose a package or an application's executable to continue.";RenderIniRows();UpdateDirty();}
        void LoadSelectedSubject(){var selected=iniSubject.SelectedItem as Choice;if(selected==null||!LoadIni(selected.Value))ClearIniSelection();}
        bool SelectApplicationIni(string path){
            if(!CanDiscard()||!File.Exists(path))return false;refreshing=true;try{iniTarget.SelectedIndex=1;currentIniTarget=1;RefreshIniSubjects(path);SetSubject(path);}finally{refreshing=false;}return LoadIni(path);
        }
        void BrowseEditorApplication(){var dialog=new Microsoft.Win32.OpenFileDialog{Filter="Application executable (*.exe)|*.exe",CheckFileExists=true,Title="Choose the application whose OptiScaler.ini you want to edit"};if(dialog.ShowDialog(this)!=true)return;string path=FilePath.Combine(FilePath.GetDirectoryName(dialog.FileName),"OptiScaler.ini");if(!File.Exists(path))throw new AppError("E_INI_PATH",40,"This application does not have an OptiScaler.ini beside its executable.");SelectApplicationIni(path);}
        void StageFactoryDefaults(){
            string path=FindIniDefaults(editedIni);if(path==null)throw new AppError("E_INI_DEFAULTS",40,"No original defaults are saved for this version. Update the matching package first, then try again.");
            var defaults=new IniDocument(path).Entries();loadingIni=true;try{
                foreach(var entry in defaults){if(!iniEntries.Any(x=>x.Id.Equals(entry.Id,StringComparison.OrdinalIgnoreCase)))iniEntries.Add(entry);rawValues[entry.Id]=entry.Value;dirty.Add("raw:"+entry.Id);var known=ProfileFields.FirstOrDefault(x=>IniId(x.Section,x.Key).Equals(entry.Id,StringComparison.OrdinalIgnoreCase));if(known!=null){SetChoice(editors[known.ConfigKey],entry.Value);dirty.Add(known.ConfigKey);}}SetChoice(spoof,"custom");dirty.Remove("spoofing");
            }finally{loadingIni=false;}RenderIniRows();UpdateSpoofHint();UpdateDirty();status.Text="Original release defaults staged for the selected file. Save changes to apply; custom keys are kept.";
        }
    }
}

