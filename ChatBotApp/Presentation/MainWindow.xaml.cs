using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace ChatBotApp;

public partial class MainWindow : Window
{
    WebSocketServer _ws = null!;
    List<AiProvider> _providers = new();
    KeyboardHook _hook = null!;
    List<Dictionary<string, string>> _history = new();
    bool _chatMode = false;
    string _buffer = "";
    bool _altDown = false, _ctrlDown = false;
    bool _isDark = true;
    List<ChatEntry> _chatEntries = new();
    List<ChatEntry> _agentEntries = new();
    string? _lastDateLabel;
    readonly ConfigStore _configStore = new();
    readonly ChatHistoryStore _chatHistoryStore = new("chat_history.json");
    readonly ChatHistoryStore _agentHistoryStore = new("agent_history.json");
    List<ChatEntry> CurrentEntries => _agentMode ? _agentEntries : _chatEntries;
    readonly AiChatService _aiChatService;
    AiAgentService? _agent;
    bool _agentMode = false;
    MarkdownMessageRenderer _markdownRenderer = null!;
    ProviderSettingsEditor _providerSettingsEditor = null!;
    AppConfig LoadConfig() => _configStore.Load();
    void SaveConfig(AppConfig cfg) => _configStore.Save(cfg);
    void Log(string msg) => AppLogger.Log(msg);

    public MainWindow()
    {
        InitializeComponent();
        _aiChatService = new AiChatService(Log);
        _markdownRenderer = new MarkdownMessageRenderer(this, () => _isDark);
        _providerSettingsEditor = new ProviderSettingsEditor(ProvidersPanel, this, control =>
        {
            AllowFocus();
            if (control is PasswordBox passwordBox) passwordBox.Focus();
            else if (control is TextBox textBox) textBox.Focus();
        });
        Loaded += OnLoaded;
        Closed += (s, e) => { _hook?.Uninstall(); _ws?.Stop(); };
    }

    void OnLoaded(object sender, RoutedEventArgs e)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        int exStyle = WindowNativeMethods.GetWindowLong(hwnd, WindowNativeMethods.GWL_EXSTYLE);
        WindowNativeMethods.SetWindowLong(hwnd, WindowNativeMethods.GWL_EXSTYLE,
            exStyle | WindowNativeMethods.WS_EX_NOACTIVATE | WindowNativeMethods.WS_EX_TOOLWINDOW);
        WindowNativeMethods.SetWindowDisplayAffinity(hwnd, WindowNativeMethods.WDA_EXCLUDEFROMCAPTURE);

        Deactivated += (s, e) => RestoreNoActivate();

        Topmost = true;

        var cfg = LoadConfig();
        ApplyTheme(cfg.Theme != "light");
        LoadChatHistory();
        _providers = cfg.Providers;
        UpdateActiveProviderLabel();
        if (_providers.Count == 0)
            Dispatcher.BeginInvoke(new Action(OpenSettings));

        _ws = new WebSocketServer(8765);
        _ws.OnMessage += HandleNativeMsg;
        _ws.Start();
        _agent = new AiAgentService(_ws, AgentLog, AskUserAsync, ConfirmPlanAsync, ConfirmRiskyAsync);
        Log("WebSocket started on 8765");

        try
        {
            _hook = new KeyboardHook();
            _hook.OnKeyPressed += HandleKey;
            _hook.Install();
            InputBox.UndoLimit = 0;
            Log("Hook installed OK");
            UpdateStatus("Ready");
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

    bool _minimized = false;

    void MinimizeBtn_Click(object s, RoutedEventArgs e)
    {
        _minimized = true;
        Width = 56; Height = 56;
        foreach (var c in ((Grid)Content).Children)
            if (c is FrameworkElement fe && !ReferenceEquals(fe, BubblePanel))
                fe.Visibility = Visibility.Collapsed;
        BubblePanel.Visibility = Visibility.Visible;
    }

    Point _bubbleDown;
    bool _bubbleDragged;

    void Bubble_MouseDown(object s, MouseButtonEventArgs e)
    {
        _bubbleDown = e.GetPosition(this);
        _bubbleDragged = false;
    }

    void Bubble_MouseMove(object s, MouseEventArgs e)
    {
        if (_bubbleDragged || e.LeftButton != MouseButtonState.Pressed) return;
        var pos = e.GetPosition(this);
        if (Math.Abs(pos.X - _bubbleDown.X) > 4 || Math.Abs(pos.Y - _bubbleDown.Y) > 4)
        {
            _bubbleDragged = true;
            DragMove();
        }
    }

    void Bubble_MouseUp(object s, MouseButtonEventArgs e)
    {
        if (_bubbleDragged) { _bubbleDragged = false; return; }
        if (!_minimized) return;
        _minimized = false;
        Width = 400; Height = 600;
        foreach (var c in ((Grid)Content).Children)
            if (c is FrameworkElement fe)
                fe.Visibility = c == SettingsPanel ? Visibility.Collapsed : Visibility.Visible;
        BubblePanel.Visibility = Visibility.Collapsed;
    }

    void AllowFocus()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        int ex = WindowNativeMethods.GetWindowLong(hwnd, WindowNativeMethods.GWL_EXSTYLE);
        WindowNativeMethods.SetWindowLong(hwnd, WindowNativeMethods.GWL_EXSTYLE,
            ex & ~WindowNativeMethods.WS_EX_NOACTIVATE);
        Activate();
    }

    void RestoreNoActivate()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        int ex = WindowNativeMethods.GetWindowLong(hwnd, WindowNativeMethods.GWL_EXSTYLE);
        WindowNativeMethods.SetWindowLong(hwnd, WindowNativeMethods.GWL_EXSTYLE,
            ex | WindowNativeMethods.WS_EX_NOACTIVATE);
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
        var providers = cfg.Providers.Count > 0
            ? cfg.Providers
            : new List<AiProvider> { new() };
        _providerSettingsEditor.RebuildProvidersUI(providers);
        SettingsPanel.Visibility = Visibility.Visible;
        AllowFocus();
        _providerSettingsEditor.FirstEndpoint?.Focus();
    }

    void SettingsBtn_Click(object s, RoutedEventArgs e) => OpenSettings();

    void AddProvider_Click(object s, RoutedEventArgs e) => _providerSettingsEditor.AddProvider();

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
            Set("WindowBg", "#FF1B1B1F");
            Set("HeaderBg", "#FF232329");
            Set("InputBarBg", "#FF232329");
            Set("InputBarBorder", "#FF35353D");
            Set("InputPillBg", "#FF2B2B32");
            Set("InputPillBorder", "#FF45454F");
            Set("TextPrimary", "#FFF4F4F6");
            Set("TextSecondary", "#FF9B9BA4");
            Set("AccentBrush", "#FF4C8DFF");
            Set("BubbleUser", "#FF2B2B32");
            Set("BubbleAssistant", "#FF232329");
            Set("BubbleError", "#FF5A3030");
            Set("SettingsCardBg", "#FF232329");
            Set("SettingsCardBorder", "#FF3D3D46");
            Set("SettingsFieldBg", "#FF2B2B32");
            Set("CancelBtnBg", "#FF2B2B32");
            ThemeBtn.Content = "🔆";
        }
        else
        {
            Set("WindowBg", "#FFF4F4F7");
            Set("HeaderBg", "#FFFBFBFD");
            Set("InputBarBg", "#FFFBFBFD");
            Set("InputBarBorder", "#FFE3E3E8");
            Set("InputPillBg", "#FFFCFCFE");
            Set("InputPillBorder", "#FFD8D8DE");
            Set("TextPrimary", "#FF1D1D1F");
            Set("TextSecondary", "#FF6C6C74");
            Set("AccentBrush", "#FF3B6FE0");
            Set("BubbleUser", "#FFE8E8ED");
            Set("BubbleAssistant", "#FFFFFFFF");
            Set("BubbleError", "#FFD64545");
            Set("SettingsCardBg", "#FFFEFEFF");
            Set("SettingsCardBorder", "#FFE0E0E5");
            Set("SettingsFieldBg", "#FFF0F0F3");
            Set("CancelBtnBg", "#FFEFEFF2");
            ThemeBtn.Content = "⏾";
        }

        MessagesPanel.Children.Clear();
        _lastDateLabel = null;
        foreach (var entry in CurrentEntries)
            RenderBubble(entry.Role, entry.Text, entry.Time);
        MessagesScroll.ScrollToEnd();
    }

    void SettingsCancel_Click(object s, RoutedEventArgs e) =>
        SettingsPanel.Visibility = Visibility.Collapsed;

    void SettingsSave_Click(object s, RoutedEventArgs e)
    {
        var providers = _providerSettingsEditor.ReadProvidersFromUI()
            .Where(p => !string.IsNullOrWhiteSpace(p.BaseUrl)
                     && p.Keys.Any(k => !string.IsNullOrWhiteSpace(k.ApiKey)
                                    && !string.IsNullOrWhiteSpace(k.Model)))
            .ToList();
        var cfg = new AppConfig
        {
            Providers = providers,
            Theme = _isDark ? "dark" : "light"
        };
        SaveConfig(cfg);
        _providers = providers;
        UpdateActiveProviderLabel();
        SettingsPanel.Visibility = Visibility.Collapsed;
        UpdateStatus(providers.Count == 0
            ? "No providers — open settings"
            : $"Settings saved · {providers.Count} provider(s)");
        Log("Settings saved: " + providers.Count + " providers");
    }

    async void SendBtn_Click(object s, RoutedEventArgs e) => await Send();

    void ModeBtn_Click(object s, RoutedEventArgs e) => ToggleAgentMode();

    void ToggleAgentMode()
    {
        _agentMode = !_agentMode;
        ModeLabel.Text = _agentMode ? "Agent" : "Chat";
        ChatShortcutStrip.Visibility = _agentMode ? Visibility.Collapsed : Visibility.Visible;
        AgentControls.Visibility = _agentMode ? Visibility.Visible : Visibility.Collapsed;
        ModeBorder.Background = _agentMode
            ? (Brush)FindResource("AccentBrush")
            : (Brush)FindResource("CancelBtnBg");
        ModeBorder.BorderThickness = _agentMode ? new Thickness(0) : new Thickness(1);
        ModeBtn.Foreground = _agentMode
            ? Brushes.White
            : (Brush)FindResource("TextPrimary");
        ModeIcon.Foreground = _agentMode
            ? Brushes.White
            : (Brush)FindResource("AccentBrush");
        MessagesPanel.Children.Clear();
        _lastDateLabel = null;
        foreach (var entry in CurrentEntries)
            RenderBubble(entry.Role, entry.Text, entry.Time);
        MessagesScroll.ScrollToEnd();
        UpdateEmptyStates();
        UpdateStatus(_agentMode ? "Agent mode ON" : "Chat mode");
        Log($"Mode = {(_agentMode ? "AGENT" : "CHAT")}");
    }

    void AgentStop_Click(object s, RoutedEventArgs e)
    {
        _agent?.Stop();
        UpdateStatus("Agent stopped");
    }

    void AgentLog(string msg)
    {
        Dispatcher.Invoke(() =>
        {
            EmptyState.Visibility = Visibility.Collapsed;
            AgentEmptyState.Visibility = Visibility.Collapsed;
            var entry = new ChatEntry { Role = "assistant", Text = "🤖 " + msg, Time = DateTime.Now };
            _agentEntries.Add(entry);
            _agentHistoryStore.Save(_agentEntries);
            RenderBubble("assistant", entry.Text, entry.Time);
            UpdateStatus(msg.Length > 40 ? msg[..40] + "…" : msg);
        });
    }

    async Task<string?> AskUserAsync(string prompt)
    {
        return await Dispatcher.InvokeAsync(() =>
        {
            var dlg = new InputDialog(this, "Agent needs input:\n" + prompt);
            return dlg.ShowDialog() == true ? dlg.Value : null;
        }).Task;
    }

    async Task<bool> ConfirmPlanAsync(AgentPlan plan)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine(plan.Summary);
        sb.AppendLine();
        foreach (var a in plan.Actions)
            sb.AppendLine($"• {a.Type}: {a.Label}{(a.AskUser ? " [ask you]" : "")}{(a.Risk ? " [confirm]" : "")}");
        return await Dispatcher.InvokeAsync(() =>
            MessageBox.Show(this, sb.ToString(), "Agent Plan — Allow?",
                MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes).Task;
    }

    async Task<bool> ConfirmRiskyAsync(AgentAction action)
    {
        var detail = action.AskUser || action.Type == "ask_user"
            ? $"Agent wants to {action.Type}: {action.Label}"
            : $"Agent wants to {action.Type}: {action.Label} = {action.Value}";
        return await Dispatcher.InvokeAsync(() =>
            MessageBox.Show(this, detail + "\n\nAllow this step?", "Agent — Confirm",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes).Task;
    }

    void InputBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        InputHint.Visibility = string.IsNullOrEmpty(InputBox.Text)
            ? Visibility.Visible : Visibility.Collapsed;

        InputBox.Dispatcher.BeginInvoke(new Action(() =>
        {
            var typeface = new Typeface(InputBox.FontFamily, InputBox.FontStyle,
                InputBox.FontWeight, InputBox.FontStretch);
            var maxWidth = Math.Max(120, InputBox.ActualWidth - InputBox.Padding.Left - InputBox.Padding.Right);

            int lines = 1;
            if (!string.IsNullOrEmpty(InputBox.Text))
            {
                foreach (var paragraph in InputBox.Text.Split('\n'))
                {
                    var ft = new FormattedText(paragraph.Length == 0 ? " " : paragraph,
                        System.Globalization.CultureInfo.CurrentCulture,
                        FlowDirection.LeftToRight, typeface, InputBox.FontSize,
                        InputBox.Foreground, VisualTreeHelper.GetDpi(InputBox).PixelsPerDip);
                    lines += (int)Math.Ceiling(ft.Width / maxWidth);
                }
            }

            double contentHeight = Math.Min(112, Math.Max(42, lines * 22 + 18));
            InputBox.Height = contentHeight;
            ComposerGrid.Height = contentHeight;
            ModeBorder.Height = 38;
            ModeBorder.VerticalAlignment = VerticalAlignment.Center;
        }), System.Windows.Threading.DispatcherPriority.Loaded);
    }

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
        InputBox.Text = ""; _buffer = "";
        if (_agentMode)
        {
            AddMessage("user", "𖠌 " + text);
            _history.Add(new() { ["role"] = "user", ["content"] = text });
            UpdateStatus("Agent running...");
            await (_agent?.RunAsync(text, _providers) ?? Task.CompletedTask);
            UpdateStatus("Ready");
            return;
        }
        AddMessage("user", text);
        _history.Add(new() { ["role"] = "user", ["content"] = text });
        UpdateStatus("Thinking...");
        var result = await _aiChatService.GetReplyAsync(_providers, _history);
        if (result.Reply != null)
        {
            AddMessage("assistant", result.Reply);
            _history.Add(new() { ["role"] = "assistant", ["content"] = result.Reply });
            UpdateStatus("Ready");
            ActiveProviderText.Text = result.UsedProvider ?? "";
        }
        else
        {
            AddMessage("error", "All providers failed" + (result.LastError != null ? ": " + result.LastError : ""));
            UpdateStatus("All providers failed");
        }
    }

    void UpdateActiveProviderLabel()
    {
        var p = _providers.FirstOrDefault(provider => provider.Enabled);
        var k = p?.GetKeys().FirstOrDefault();
        ActiveProviderText.Text = p != null && k != null
            ? $"Provider 1 · Key 1 · {k.Model}" : "";
    }

    void AddMessage(string role, string text)
    {
        EmptyState.Visibility = Visibility.Collapsed;
        AgentEmptyState.Visibility = Visibility.Collapsed;
        var entry = new ChatEntry { Role = role, Text = text, Time = DateTime.Now };
        CurrentEntries.Add(entry);
        SaveChatHistory();
        RenderBubble(role, text, entry.Time);
    }

    void RenderBubble(string role, string text, DateTime time)
    {
        EnsureDateSeparator(time);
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
            Tag = role,
            BorderThickness = _isDark ? new Thickness(0) : new Thickness(1),
            BorderBrush = _isDark ? Brushes.Transparent
                : new SolidColorBrush(Color.FromRgb(0xD8, 0xD8, 0xDE))
        };

        if (role == "assistant" && !_agentMode)
        {
            var sp = new StackPanel();
            _markdownRenderer.AddFormattedContent(sp, text);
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
            {
                Text = text, TextWrapping = TextWrapping.Wrap,
                Foreground = new SolidColorBrush(_isDark
                    ? Color.FromRgb(0xE6, 0xE6, 0xEB)
                    : Color.FromRgb(0x2B, 0x2B, 0x30))
            };
        }

        MessagesPanel.Children.Add(border);
        SmoothScrollToEnd();
    }

    void SmoothScrollToEnd()
    {
        var scroll = MessagesScroll;
        double target = scroll.ScrollableHeight;
        double start = scroll.VerticalOffset;
        if (Math.Abs(target - start) < 2) { scroll.ScrollToEnd(); return; }
        var sw = System.Diagnostics.Stopwatch.StartNew();
        const double duration = 260;
        void OnRender(object? s, EventArgs e)
        {
            if (scroll.VerticalOffset >= scroll.ScrollableHeight - 2)
            {
                CompositionTarget.Rendering -= OnRender;
                return;
            }
            double t = Math.Min(1, sw.Elapsed.TotalMilliseconds / duration);
            double eased = 1 - Math.Pow(1 - t, 3);
            scroll.ScrollToVerticalOffset(start + (target - start) * eased);
            if (t >= 1) CompositionTarget.Rendering -= OnRender;
        }
        CompositionTarget.Rendering += OnRender;
    }

    void EnsureDateSeparator(DateTime time)
    {
        var label = time.Date == DateTime.Today ? "Today"
            : time.Date == DateTime.Today.AddDays(-1) ? "Yesterday"
            : time.ToString("dd MMM yyyy");
        if (label == _lastDateLabel) return;
        _lastDateLabel = label;
        MessagesPanel.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = 11,
            Foreground = (Brush)FindResource("TextSecondary"),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 8, 0, 4)
        });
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

        // Alt+A — toggle agent mode
        if (vk == 0x41 && _altDown)
        {
            if (down) Dispatcher.Invoke(ToggleAgentMode);
            return true;
        }

        // Alt+S — open settings
        if (vk == 0x53 && _altDown)
        {
            if (down) Dispatcher.Invoke(OpenSettings);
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
                bool shift = (WindowNativeMethods.GetAsyncKeyState(0x10) & 0x8000) != 0;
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

    void SaveChatHistory()
    {
        _chatHistoryStore.Save(_chatEntries);
        _agentHistoryStore.Save(_agentEntries);
    }

    void LoadChatHistory()
    {
        _chatEntries = _chatHistoryStore.Load() ?? new();
        _agentEntries = _agentHistoryStore.Load() ?? new();
        foreach (var e in CurrentEntries)
            RenderBubble(e.Role, e.Text, e.Time);
        MessagesScroll.ScrollToEnd();
        UpdateEmptyStates();
    }

    void UpdateEmptyStates()
    {
        var empty = CurrentEntries.Count == 0;
        EmptyState.Visibility = (!_agentMode && empty) ? Visibility.Visible : Visibility.Collapsed;
        AgentEmptyState.Visibility = (_agentMode && empty) ? Visibility.Visible : Visibility.Collapsed;
    }
}