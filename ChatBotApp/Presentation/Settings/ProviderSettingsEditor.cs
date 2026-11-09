using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ChatBotApp;

public class ProviderSettingsEditor
{
    sealed class ProviderEditor
    {
        public TextBox Endpoint = null!;
        public StackPanel KeysPanel = null!;
        public CheckBox Enabled = null!;
        public readonly List<KeyEditor> Keys = new();
    }

    sealed class KeyEditor
    {
        public ProviderEditor Owner = null!;
        public Grid Row = null!;
        public PasswordBox Key = null!;
        public TextBox Model = null!;
    }

    readonly StackPanel _providersPanel;
    readonly FrameworkElement _resourceOwner;
    readonly Action<Control> _focusField;
    readonly List<ProviderEditor> _providerEditors = new();

    public ProviderSettingsEditor(StackPanel providersPanel, FrameworkElement resourceOwner, Action<Control> focusField)
    {
        _providersPanel = providersPanel;
        _resourceOwner = resourceOwner;
        _focusField = focusField;
    }

    public Control? FirstEndpoint => _providerEditors.FirstOrDefault()?.Endpoint;

    public List<AiProvider> ReadProvidersFromUI() =>
        _providerEditors.Select(ed => new AiProvider
        {
            BaseUrl = ed.Endpoint.Text.Trim(),
            Enabled = ed.Enabled.IsChecked == true,
            Keys = ed.Keys.Select(k => new AiKeyModel
            {
                ApiKey = k.Key.Password.Trim(),
                Model = k.Model.Text.Trim()
            }).ToList()
        }).ToList();

    public void RebuildProvidersUI(List<AiProvider> providers)
    {
        _providersPanel.Children.Clear();
        _providerEditors.Clear();
        for (int i = 0; i < providers.Count; i++)
        {
            var card = BuildProviderCard(providers[i], i);
            _providersPanel.Children.Add(card);
            _providerEditors.Add((ProviderEditor)card.Tag);
        }
    }

    Border BuildProviderCard(AiProvider p, int index)
    {
        var ed = new ProviderEditor();
        var card = new Border
        {
            Background = (Brush)_resourceOwner.FindResource("SettingsFieldBg"),
            BorderBrush = (Brush)_resourceOwner.FindResource("SettingsCardBorder"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(10),
            Margin = new Thickness(0, 0, 0, 10),
            Tag = ed
        };
        var sp = new StackPanel();
        var header = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var title = new TextBlock
        {
            Text = $"Provider {index + 1} — {ProviderLabel(p)}",
            FontWeight = FontWeights.SemiBold, FontSize = 12,
            Foreground = (Brush)_resourceOwner.FindResource("TextPrimary"),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            ToolTip = p.BaseUrl
        };
        Grid.SetColumn(title, 0);
        header.Children.Add(title);
        ed.Enabled = new CheckBox
        {
            Content = p.Enabled ? "On" : "Off",
            IsChecked = p.Enabled,
            Foreground = (Brush)_resourceOwner.FindResource("TextPrimary"),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(4, 0, 4, 0),
            ToolTip = "Enable or disable this provider"
        };
        ed.Enabled.Checked += (sender, args) => ed.Enabled.Content = "On";
        ed.Enabled.Unchecked += (sender, args) => ed.Enabled.Content = "Off";
        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        btns.Children.Add(ed.Enabled);
        btns.Children.Add(MiniBtn("↑", MoveProvider));
        btns.Children.Add(MiniBtn("↓", MoveProvider));
        btns.Children.Add(MiniBtn("✕", RemoveProvider));
        foreach (var b in btns.Children.OfType<Button>()) b.Tag = ed;
        Grid.SetColumn(btns, 1);
        header.Children.Add(btns);
        sp.Children.Add(header);

        sp.Children.Add(FieldLabel("Endpoint (OpenAI-compatible base URL)"));
        ed.Endpoint = MakeField<TextBox>(p.BaseUrl, false);
        sp.Children.Add(ed.Endpoint);
        sp.Children.Add(FieldLabel("API Keys & Models"));
        ed.KeysPanel = new StackPanel();
        var keyList = p.GetKeys().ToList();
        if (keyList.Count == 0) AddKeyRow(ed, null);
        else foreach (var km in keyList) AddKeyRow(ed, km);
        sp.Children.Add(ed.KeysPanel);

        var addKey = MiniBtn("+ Add Key", AddKey_Click);
        addKey.Tag = ed;
        addKey.HorizontalAlignment = HorizontalAlignment.Left;
        addKey.Margin = new Thickness(0, 6, 0, 0);
        sp.Children.Add(addKey);
        card.Child = sp;
        return card;
    }

    void AddKeyRow(ProviderEditor ed, AiKeyModel? km)
    {
        var ke = new KeyEditor { Owner = ed };
        var row = new Grid { Margin = new Thickness(0, 4, 0, 0) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        ke.Key = MakeField<PasswordBox>(km?.ApiKey ?? "", true);
        Grid.SetColumn(ke.Key, 0);
        ke.Model = MakeField<TextBox>(km?.Model ?? "", false);
        ke.Model.Margin = new Thickness(6, 0, 0, 0);
        Grid.SetColumn(ke.Model, 1);
        var del = MiniBtn("✕", RemoveKey);
        del.Tag = ke;
        del.Width = 28; del.Height = 28;
        del.VerticalAlignment = VerticalAlignment.Center;
        del.Margin = new Thickness(6, 0, 0, 0);
        Grid.SetColumn(del, 2);
        row.Children.Add(ke.Key);
        row.Children.Add(ke.Model);
        row.Children.Add(del);
        ke.Row = row;
        ed.Keys.Add(ke);
        ed.KeysPanel.Children.Add(row);
    }

    void AddKey_Click(object s, RoutedEventArgs e)
    {
        if (s is Button b && b.Tag is ProviderEditor ed) AddKeyRow(ed, null);
    }

    void RemoveKey(object s, RoutedEventArgs e)
    {
        if (s is not Button b || b.Tag is not KeyEditor ke) return;
        ke.Owner.Keys.Remove(ke);
        ke.Owner.KeysPanel.Children.Remove(ke.Row);
    }

    TextBlock FieldLabel(string text) => new()
    {
        Text = text, FontSize = 11,
        Foreground = (Brush)_resourceOwner.FindResource("TextSecondary"),
        Margin = new Thickness(0, 8, 0, 4)
    };

    T MakeField<T>(string value, bool isPassword) where T : Control, new()
    {
        Control c;
        if (isPassword)
        {
            var pb = new PasswordBox
            {
                Height = 32, Background = (Brush)_resourceOwner.FindResource("SettingsCardBg"),
                Foreground = (Brush)_resourceOwner.FindResource("TextPrimary"),
                BorderBrush = (Brush)_resourceOwner.FindResource("SettingsCardBorder"), BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 0, 10, 0), FontSize = 12,
                VerticalContentAlignment = VerticalAlignment.Center,
                CaretBrush = (Brush)_resourceOwner.FindResource("TextPrimary"), Password = value
            };
            pb.MouseLeftButtonDown += SettingsField_MouseDown;
            c = pb;
        }
        else
        {
            var tb = new TextBox
            {
                Height = 32, Background = (Brush)_resourceOwner.FindResource("SettingsCardBg"),
                Foreground = (Brush)_resourceOwner.FindResource("TextPrimary"),
                BorderBrush = (Brush)_resourceOwner.FindResource("SettingsCardBorder"), BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 0, 10, 0), FontSize = 12,
                VerticalContentAlignment = VerticalAlignment.Center,
                CaretBrush = (Brush)_resourceOwner.FindResource("TextPrimary"), Text = value
            };
            tb.MouseLeftButtonDown += SettingsField_MouseDown;
            c = tb;
        }
        return (T)c;
    }

    void SettingsField_MouseDown(object s, MouseButtonEventArgs e)
    {
        if (s is Control control) _focusField(control);
    }

    Button MiniBtn(string text, RoutedEventHandler handler)
    {
        var b = new Button
        {
            Content = text, Padding = new Thickness(8, 1, 8, 3), FontSize = 12,
            Margin = new Thickness(2, 0, 2, 0), Background = Brushes.Transparent,
            Foreground = (Brush)_resourceOwner.FindResource("TextSecondary"),
            BorderThickness = new Thickness(0), Cursor = Cursors.Hand
        };
        b.Click += handler;
        return b;
    }

    void MoveProvider(object s, RoutedEventArgs e)
    {
        if (s is not Button b || b.Tag is not ProviderEditor ed) return;
        var list = ReadProvidersFromUI();
        var i = _providerEditors.IndexOf(ed);
        var j = i + (b.Content?.ToString() == "↑" ? -1 : 1);
        if (i < 0 || j < 0 || j >= list.Count) return;
        (list[i], list[j]) = (list[j], list[i]);
        RebuildProvidersUI(list);
    }

    void RemoveProvider(object s, RoutedEventArgs e)
    {
        if (s is not Button b || b.Tag is not ProviderEditor ed) return;
        var list = ReadProvidersFromUI();
        var i = _providerEditors.IndexOf(ed);
        if (i >= 0) list.RemoveAt(i);
        if (list.Count == 0) list.Add(new AiProvider());
        RebuildProvidersUI(list);
    }

    public void AddProvider()
    {
        var list = ReadProvidersFromUI();
        list.Add(new AiProvider());
        RebuildProvidersUI(list);
    }

    static string ProviderLabel(AiProvider p)
    {
        if (!string.IsNullOrWhiteSpace(p.Name)) return p.Name;
        try { return new Uri(p.BaseUrl).Host; }
        catch { return string.IsNullOrWhiteSpace(p.BaseUrl) ? "New" : p.BaseUrl; }
    }
}