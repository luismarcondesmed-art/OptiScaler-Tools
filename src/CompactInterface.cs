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

        // Icon plus a short visible label; the accessible name and tooltip keep the full description.
        Button LabelledCommand(string text, string name, string glyph, Action execute)
        {
            var button=MakeButton(name,execute,"Quiet");
            var content=new StackPanel {Orientation=Orientation.Horizontal};
            content.Children.Add(new TextBlock {Text=glyph,FontFamily=SidebarIconFont,FontSize=14,Margin=new Thickness(0,0,8,0),
                VerticalAlignment=VerticalAlignment.Center});
            content.Children.Add(new TextBlock {Text=text,FontSize=13.5,VerticalAlignment=VerticalAlignment.Center});
            button.Content=content;
            button.Padding=new Thickness(10,7,12,7);
            button.Margin=new Thickness(0,0,6,6);
            AutomationProperties.SetName(button,name);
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
