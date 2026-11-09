using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ChatBotApp;

public class InputDialog : Window
{
    readonly TextBox _box;
    public string Value => _box.Text;

    public InputDialog(Window owner, string prompt)
    {
        Owner = owner;
        Title = "Agent";
        Width = 380; Height = 150;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;
        Topmost = true;
        Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x1B, 0x1F));

        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock
        {
            Text = prompt,
            Foreground = Brushes.White,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 10)
        });
        _box = new TextBox
        {
            Height = 30,
            Background = new SolidColorBrush(Color.FromRgb(0x2B, 0x2B, 0x32)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(8, 0, 8, 0),
            VerticalContentAlignment = VerticalAlignment.Center
        };
        panel.Children.Add(_box);

        var btns = new StackPanel { Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        var ok = new Button { Content = "OK", Width = 70, Height = 28, Margin = new Thickness(0, 0, 8, 0),
            Background = new SolidColorBrush(Color.FromRgb(0x4C, 0x8D, 0xFF)), Foreground = Brushes.White,
            BorderThickness = new Thickness(0) };
        var cancel = new Button { Content = "Cancel", Width = 70, Height = 28,
            Background = new SolidColorBrush(Color.FromRgb(0x2B, 0x2B, 0x32)), Foreground = Brushes.White,
            BorderThickness = new Thickness(0) };
        ok.Click += (s, e) => { DialogResult = true; Close(); };
        cancel.Click += (s, e) => { DialogResult = false; Close(); };
        _box.KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Enter) { DialogResult = true; Close(); } };
        btns.Children.Add(ok); btns.Children.Add(cancel);
        panel.Children.Add(btns);
        Content = panel;
        Loaded += (s, e) => _box.Focus();
    }
}
