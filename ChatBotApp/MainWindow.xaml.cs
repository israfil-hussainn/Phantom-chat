using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;

namespace ChatBotApp;

public partial class MainWindow : Window
{
    const int GWL_EXSTYLE = -20;
    const int WS_EX_NOACTIVATE = 0x08000000;
    const int WS_EX_TOOLWINDOW = 0x00000080;
    const uint WDA_EXCLUDEFROMCAPTURE = 0x00000011;

    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd, int idx);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hwnd, int idx, int val);
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vKey);

    WebSocketServer _ws = null!;
    GroqClient _groq = null!;
    KeyboardHook _hook = null!;
    List<Dictionary<string, string>> _history = new();
    bool _chatMode = false;
    string _buffer = "";
    bool _altDown = false, _ctrlDown = false;
    bool _isDark = true;

    public MainWindow()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Closed += (s, e) => { _hook?.Uninstall(); _ws?.Stop(); };
    }

    void OnLoaded(object sender, RoutedEventArgs e)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
        SetWindowLong(hwnd, GWL_EXSTYLE, exStyle | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW);
        SetWindowDisplayAffinity(hwnd, WDA_EXCLUDEFROMCAPTURE);

        Deactivated += (s, e) => RestoreNoActivate();

        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            GlassFrameThickness = new Thickness(0),
            CornerRadius = new CornerRadius(14),
            ResizeBorderThickness = new Thickness(0),
            CaptionHeight = 0,
            UseAeroCaptionButtons = false
        });

        Topmost = true;

        var cfg = LoadConfig();
        ApplyTheme(cfg.Theme != "light");
        _groq = new GroqClient(cfg.ApiKey, cfg.Model);
        if (string.IsNullOrEmpty(cfg.ApiKey))
            Dispatcher.BeginInvoke(new Action(OpenSettings));

        _ws = new WebSocketServer(8765);
        _ws.OnMessage += HandleNativeMsg;
        _ws.Start();
        Log("WebSocket started on 8765");

        try
        {
            _hook = new KeyboardHook();
            _hook.OnKeyPressed += HandleKey;
            _hook.Install();
            InputBox.UndoLimit = 0;
            Log("Hook installed OK");
            UpdateStatus("Alt+C = type | Alt+V = paste");
        }
        catch (Exception hookEx)
        {
            Log("Hook install FAILED: " + hookEx.Message);
            MessageBox.Show("Keyboard hook failed:\n" + hookEx.Message);
        }
    }

    void HeaderDrag(object s, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    void CloseBtn(object s, RoutedEventArgs e) => Close();

    void AllowFocus()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
        SetWindowLong(hwnd, GWL_EXSTYLE, ex & ~WS_EX_NOACTIVATE);
        Activate();
    }

    void RestoreNoActivate()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
        SetWindowLong(hwnd, GWL_EXSTYLE, ex | WS_EX_NOACTIVATE);
    }

    void InputBox_MouseDown(object s, MouseButtonEventArgs e)
    {
        AllowFocus();
        InputBox.Focus();
    }

    void SettingsField_MouseDown(object s, MouseButtonEventArgs e)
    {
        AllowFocus();
        if (s is PasswordBox pb) pb.Focus();
        else if (s is TextBox tb) tb.Focus();
    }

    void OpenSettings()
    {
        var cfg = LoadConfig();
        ApiKeyBox.Password = cfg.ApiKey;
        ModelBox.Text = cfg.Model;
        SettingsPanel.Visibility = Visibility.Visible;
        AllowFocus();
        ApiKeyBox.Focus();
    }

    void SettingsBtn_Click(object s, RoutedEventArgs e) => OpenSettings();

    void ThemeBtn_Click(object s, RoutedEventArgs e)
    {
        ApplyTheme(!_isDark);
        var cfg = LoadConfig();
        cfg.Theme = _isDark ? "dark" : "light";
        SaveConfig(cfg);
    }

    void ApplyTheme(bool dark)
    {
        _isDark = dark;
        void Set(string key, string hex) =>
            Resources[key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));

        if (dark)
        {
            Set("WindowBg", "#FF000000");
            Set("HeaderBg", "#FF1C1C1E");
            Set("InputBarBg", "#FF1C1C1E");
            Set("InputBarBorder", "#FF2C2C2E");
            Set("InputPillBg", "#FF2C2C2E");
            Set("InputPillBorder", "#FF3A3A3C");
            Set("TextPrimary", "#FFF5F5F7");
            Set("TextSecondary", "#FF8E8E93");
            Set("AccentBrush", "#FF0A84FF");
            Set("BubbleUser", "#FF0A84FF");
            Set("BubbleAssistant", "#FF333336");
            Set("BubbleError", "#FF4A2424");
            Set("SettingsCardBg", "#FF1C1C1E");
            Set("SettingsCardBorder", "#FF38383A");
            Set("SettingsFieldBg", "#FF2C2C2E");
            Set("CancelBtnBg", "#FF2C2C2E");
            ThemeBtn.Content = "☀";
        }
        else
        {
            Set("WindowBg", "#FFF5F5F7");
            Set("HeaderBg", "#FFFFFFFF");
            Set("InputBarBg", "#FFFFFFFF");
            Set("InputBarBorder", "#FFE5E5EA");
            Set("InputPillBg", "#FFF0F0F3");
            Set("InputPillBorder", "#FFE2E2E8");
            Set("TextPrimary", "#FF000000");
            Set("TextSecondary", "#FF6E6E73");
            Set("AccentBrush", "#FF007AFF");
            Set("BubbleUser", "#FF007AFF");
            Set("BubbleAssistant", "#FFFFFFFF");
            Set("BubbleError", "#FFFF3B30");
            Set("SettingsCardBg", "#FFFFFFFF");
            Set("SettingsCardBorder", "#FFD1D1D6");
            Set("SettingsFieldBg", "#FFF2F2F7");
            Set("CancelBtnBg", "#FFEFEFF4");
            ThemeBtn.Content = "☾";
        }
    }

    void SettingsCancel_Click(object s, RoutedEventArgs e) =>
        SettingsPanel.Visibility = Visibility.Collapsed;

    void SettingsSave_Click(object s, RoutedEventArgs e)
    {
        var cfg = new Config
        {
            ApiKey = ApiKeyBox.Password.Trim(),
            Model = ModelBox.Text.Trim(),
            Theme = _isDark ? "dark" : "light"
        };
        SaveConfig(cfg);
        _groq = new GroqClient(cfg.ApiKey, cfg.Model);
        SettingsPanel.Visibility = Visibility.Collapsed;
        UpdateStatus(string.IsNullOrEmpty(cfg.ApiKey)
            ? "API key missing — open settings"
            : "Settings saved");
        Log("Settings saved");
    }

    async void SendBtn_Click(object s, RoutedEventArgs e) => await Send();

    async void InputBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
        {
            e.Handled = true;
            await Send();
        }
    }

    async System.Threading.Tasks.Task Send()
    {
        var text = InputBox.Text.Trim();
        if (string.IsNullOrEmpty(text)) return;
        AddMessage("user", text);
        InputBox.Text = ""; _buffer = "";
        _history.Add(new() { ["role"] = "user", ["content"] = text });
        UpdateStatus("Thinking...");
        try
        {
            var reply = await _groq.ChatAsync(_history);
            AddMessage("assistant", reply);
            _history.Add(new() { ["role"] = "assistant", ["content"] = reply });
            UpdateStatus("Ready");
        }
        catch (Exception sendEx)
        {
            AddMessage("error", "Error: " + sendEx.Message);
            UpdateStatus("Error");
        }
    }

    void AddMessage(string role, string text)
    {
        var border = new Border
        {
            CornerRadius = new CornerRadius(18),
            Padding = new Thickness(12, 9, 12, 9),
            Margin = new Thickness(0, 3, 0, 3),
            HorizontalAlignment = role == "user" ? HorizontalAlignment.Right : HorizontalAlignment.Stretch,
            MaxWidth = role == "user" ? 320 : double.PositiveInfinity,
            Background = role switch
            {
                "user" => (Brush)FindResource("BubbleUser"),
                "assistant" => (Brush)FindResource("BubbleAssistant"),
                _ => (Brush)FindResource("BubbleError")
            },
            BorderThickness = _isDark ? new Thickness(0) : new Thickness(1),
            BorderBrush = _isDark ? Brushes.Transparent
                : new SolidColorBrush(Color.FromRgb(0xD1, 0xD1, 0xD6))
        };

        if (role == "assistant")
        {
            var sp = new StackPanel();
            AddFormattedContent(sp, text);
            var btn = new Button
            {
                Content = "⤴ Insert into site",
                Margin = new Thickness(0, 6, 0, 0),
                Background = (Brush)FindResource("AccentBrush"),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(10, 4, 10, 4),
                FontSize = 11,
                Cursor = Cursors.Hand
            };
            btn.Click += (s, e) => InsertToSite(text);
            sp.Children.Add(btn);
            border.Child = sp;
        }
        else
        {
            border.Child = new TextBlock
            { Text = text, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap };
        }

        MessagesPanel.Children.Add(border);
        MessagesScroll.ScrollToEnd();
    }

    static readonly Regex InlinePattern = new(
        @"\*\*(.+?)\*\*|\*([^*]+?)\*|_([^_]+?)_|~~(.+?)~~|`([^`]+)`",
        RegexOptions.Compiled);

    void AddFormattedContent(StackPanel parent, string text)
    {
        var lines = text.Replace("\r\n", "\n").Split('\n');
        var para = new StringBuilder();

        void FlushPara()
        {
            var t = para.ToString().Trim();
            para.Clear();
            if (t.Length == 0) return;
            parent.Children.Add(MakeInlineTextBlock(t));
        }

        void AddItem(string prefix, string content, double indent)
        {
            FlushPara();
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(indent, 1, 0, 1) };
            sp.Children.Add(new TextBlock
            {
                Text = prefix,
                FontSize = 14,
                Foreground = (Brush)FindResource("TextSecondary"),
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Top
            });
            var tb = MakeInlineTextBlock(content);
            tb.Margin = new Thickness(0);
            tb.VerticalAlignment = VerticalAlignment.Top;
            sp.Children.Add(tb);
            parent.Children.Add(sp);
        }

        bool inCode = false;
        var codeSb = new StringBuilder();

        foreach (var raw in lines)
        {
            var line = raw.TrimEnd();
            var trimmed = line.TrimStart();

            if (trimmed.StartsWith("```"))
            {
                if (inCode)
                {
                    FlushPara();
                    parent.Children.Add(MakeCodeBlock(codeSb.ToString()));
                    codeSb.Clear();
                    inCode = false;
                }
                else { FlushPara(); inCode = true; }
                continue;
            }

            if (inCode) { codeSb.AppendLine(line); continue; }

            int hashes = 0;
            while (hashes < trimmed.Length && trimmed[hashes] == '#') hashes++;
            if (hashes > 0 && hashes <= 4 && trimmed.Length > hashes && trimmed[hashes] == ' ')
            {
                FlushPara();
                parent.Children.Add(new TextBlock
                {
                    Text = trimmed[(hashes + 1)..].Trim(),
                    FontSize = hashes == 1 ? 17 : hashes == 2 ? 15 : 14,
                    FontWeight = FontWeights.Bold,
                    Foreground = (Brush)FindResource("TextPrimary"),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 6, 0, 2)
                });
                continue;
            }

            if (trimmed.StartsWith("> ") || trimmed == ">")
            {
                FlushPara();
                var quote = trimmed.Length > 2 ? trimmed[2..] : "";
                parent.Children.Add(new Border
                {
                    BorderBrush = (Brush)FindResource("TextSecondary"),
                    BorderThickness = new Thickness(3, 0, 0, 0),
                    Padding = new Thickness(8, 1, 0, 1),
                    Margin = new Thickness(0, 2, 0, 2),
                    Child = MakeQuoteText(quote)
                });
                continue;
            }

            var bullet = trimmed.StartsWith("- ") || trimmed.StartsWith("* ") || trimmed.StartsWith("+ ");
            if (bullet)
            {
                AddItem("•", trimmed[2..], 4);
                continue;
            }

            var numMatch = Regex.Match(trimmed, @"^(\d+)[.)]\s+(.*)$");
            if (numMatch.Success)
            {
                AddItem(numMatch.Groups[1].Value + ".", numMatch.Groups[2].Value, 4);
                continue;
            }

            if (trimmed.Length == 0) { FlushPara(); continue; }
            if (para.Length > 0) para.Append(' ');
            para.Append(trimmed);
        }

        if (inCode)
        {
            FlushPara();
            parent.Children.Add(MakeCodeBlock(codeSb.ToString()));
        }
        FlushPara();
    }

    TextBlock MakeQuoteText(string text)
    {
        var tb = MakeInlineTextBlock(text);
        tb.FontStyle = FontStyles.Italic;
        tb.Foreground = (Brush)FindResource("TextSecondary");
        return tb;
    }

    TextBlock MakeInlineTextBlock(string text)
    {
        var tb = new TextBlock
        {
            FontSize = 14,
            Foreground = (Brush)FindResource("TextPrimary"),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 1, 0, 1)
        };

        var inlineBg = new SolidColorBrush(_isDark
            ? Color.FromRgb(0x3A, 0x3A, 0x3C) : Color.FromRgb(0xE5, 0xE5, 0xEA));
        int last = 0;
        foreach (Match m in InlinePattern.Matches(text))
        {
            if (m.Index > last)
                tb.Inlines.Add(new Run(text[last..m.Index]));

            Run MakeRun(string val)
            {
                var r = new Run(val);
                if (m.Groups[5].Success)
                {
                    r.FontFamily = new FontFamily("Consolas");
                    r.Background = inlineBg;
                }
                return r;
            }

            if (m.Groups[1].Success)
            {
                var r = MakeRun(m.Groups[1].Value);
                r.FontWeight = FontWeights.Bold;
                tb.Inlines.Add(r);
            }
            else if (m.Groups[2].Success || m.Groups[3].Success)
            {
                var r = MakeRun(m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value);
                r.FontStyle = FontStyles.Italic;
                tb.Inlines.Add(r);
            }
            else if (m.Groups[4].Success)
            {
                var r = MakeRun(m.Groups[4].Value);
                r.TextDecorations = TextDecorations.Strikethrough;
                tb.Inlines.Add(r);
            }
            else
            {
                tb.Inlines.Add(MakeRun(m.Groups[5].Value));
            }
            last = m.Index + m.Length;
        }
        if (last < text.Length) tb.Inlines.Add(new Run(text[last..]));
        return tb;
    }

    Border MakeCodeBlock(string code)
    {
        bool dark = _isDark;
        return new Border
        {
            CornerRadius = new CornerRadius(8),
            Background = new SolidColorBrush(dark
                ? Color.FromRgb(0x1E, 0x1E, 0x1E) : Color.FromRgb(0xEF, 0xEF, 0xF4)),
            BorderBrush = new SolidColorBrush(dark
                ? Color.FromRgb(0x3A, 0x3A, 0x3C) : Color.FromRgb(0xD1, 0xD1, 0xD6)),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 8, 10, 8),
            Margin = new Thickness(0, 3, 0, 3),
            Child = new TextBlock
            {
                Text = code.TrimEnd('\n'),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12,
                Foreground = new SolidColorBrush(dark
                    ? Color.FromRgb(0xD4, 0xD4, 0xD4) : Color.FromRgb(0x1E, 0x1E, 0x1E)),
                TextWrapping = TextWrapping.Wrap
            }
        };
    }

    void InsertToSite(string text)
    {
        _ws.SendToExtension(new { type = "insert", text, submit = false });
        UpdateStatus("Sent to extension");
        Log("Insert sent: " + text.Length + " chars");
    }

    void HandleNativeMsg(JsonElement msg)
    {
        Dispatcher.Invoke(() =>
        {
            if (msg.TryGetProperty("type", out var t) && t.GetString() == "insert_ack")
                UpdateStatus("Insert complete ✓");
        });
    }

    void SyncInput()
{
    Dispatcher.Invoke(() =>
    {
        InputBox.Text = _buffer;
        InputBox.CaretIndex = _buffer.Length;
        InputBox.ScrollToEnd();
    });
}


bool HandleKey(int vk, bool down)
{
    try
    {
        if (vk == 0x12 || vk == 0xA4 || vk == 0xA5) { _altDown = down; return false; }
        if (vk == 0x11 || vk == 0xA2 || vk == 0xA3) { _ctrlDown = down; return false; }

        // Alt+V — clipboard paste
        if (vk == 0x56 && _altDown)
        {
            if (down)
            {
                try
                {
                    if (Clipboard.ContainsText())
                    {
                        _buffer += Clipboard.GetText();
                        SyncInput();
                        Dispatcher.Invoke(() => UpdateStatus("Pasted from clipboard"));
                        Log($"Paste OK, len={_buffer.Length}");
                    }
                }
                catch (Exception pasteEx)
                {
                    Log("Paste err: " + pasteEx.Message);
                    Dispatcher.Invoke(() => UpdateStatus("Paste err: " + pasteEx.Message));
                }
            }
            return true;
        }

        // Alt+C — toggle chat mode
        if (vk == 0x43 && _altDown)
        {
            if (down)
            {
                _chatMode = !_chatMode;
                if (_chatMode) _buffer = InputBox.Text;
                Dispatcher.Invoke(() => UpdateStatus(_chatMode ? "Chat mode ON" : "Chat mode OFF"));
                Log($"Chat mode = {_chatMode}");
            }
            return true;
        }

        if (!_chatMode) return false;

        if (down)
        {
            if (vk == 0x0D) // Enter
            {
                Log("Enter pressed, sending");
                Dispatcher.Invoke(async () => await Send());
            }
            else if (vk == 0x08) // Backspace
            {
                Log($"Backspace vk={vk} bufferBefore=[{_buffer}]");
                if (_buffer.Length > 0) _buffer = _buffer[..^1];
                SyncInput();
                Log($"Backspace -> bufferAfter=[{_buffer}] len={_buffer.Length}");
            }
            else if (vk == 0x20) // Space
            {
                _buffer += " ";
                SyncInput();
            }
            else if ((vk >= 0x30 && vk <= 0x39) || (vk >= 0x41 && vk <= 0x5A))
            {
                bool shift = (GetAsyncKeyState(0x10) & 0x8000) != 0;
                char c = (char)vk;
                if (!shift) c = char.ToLower(c);
                _buffer += c;
                SyncInput();
            }
        }
        return true;
    }
    catch (Exception keyEx)
    {
        Log("HandleKey err: " + keyEx.Message);
        return false;
    }
}

    void UpdateStatus(string t) => StatusText.Text = t;

    public void Log(string msg)
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "log.txt");
            File.AppendAllText(path, $"[{DateTime.Now:HH:mm:ss}] {msg}\n");
        }
        catch { }
    }

    Config LoadConfig()
    {
        var path = ConfigPath();
        if (!File.Exists(path))
            return new Config();
        try
        {
            return JsonSerializer.Deserialize<Config>(File.ReadAllText(path)) ?? new Config();
        }
        catch { return new Config(); }
    }

    void SaveConfig(Config cfg)
    {
        try
        {
            File.WriteAllText(ConfigPath(),
                JsonSerializer.Serialize(cfg, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) { Log("SaveConfig err: " + ex.Message); }
    }

    static string ConfigPath() =>
        Path.Combine(AppContext.BaseDirectory, "config.json");

    public class Config
    {
        public string ApiKey { get; set; } = "";
        public string Model { get; set; } = "";
        public string Theme { get; set; } = "dark";
    }
}