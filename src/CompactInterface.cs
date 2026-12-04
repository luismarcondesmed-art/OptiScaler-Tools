using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

internal static partial class Program
{
    sealed partial class MainWindow
    {
        Button IconCommand(string label, string glyph, Action execute)
        {
            var button=MakeButton(label,execute,"IconCommand");
            button.Content=SidebarGlyph(glyph);
            button.Margin=new Thickness(0,0,6,0);
            AutomationProperties.SetName(button,label);
            return button;
        }

        FrameworkElement SectionHeading(string label,string glyph,double size=15)
        {
            var header=new DockPanel();
            var icon=new TextBlock {Text=glyph,FontFamily=SidebarIconFont,FontSize=size,Margin=new Thickness(0,0,8,0),
                VerticalAlignment=VerticalAlignment.Center};
            icon.SetResourceReference(TextBlock.ForegroundProperty,"TextMuted");
            header.Children.Add(icon);
            var title=new TextBlock {Text=label,FontSize=size,FontWeight=FontWeights.Medium,
                VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};
            title.SetResourceReference(TextBlock.ForegroundProperty,"TextPrimary");
            header.Children.Add(title);
            return header;
        }

        void UseCompactCombo(ComboBox control,string label)
        {
            control.Style=(Style)FindResource("CompactCombo");
            AutomationProperties.SetName(control,label);
        }
    }
}
