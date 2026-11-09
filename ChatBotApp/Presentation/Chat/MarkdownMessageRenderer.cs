using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace ChatBotApp;

public class MarkdownMessageRenderer
{
    readonly FrameworkElement _resourceOwner;
    readonly Func<bool> _isDark;

    static readonly Regex InlinePattern = new(
        @"\*\*(.+?)\*\*|\*([^*]+?)\*|_([^_]+?)_|~~(.+?)~~|`([^`]+)`",
        RegexOptions.Compiled);

    public MarkdownMessageRenderer(FrameworkElement resourceOwner, Func<bool> isDark)
    {
        _resourceOwner = resourceOwner;
        _isDark = isDark;
    }

    public void AddFormattedContent(StackPanel parent, string text)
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
                Foreground = (Brush)_resourceOwner.FindResource("TextSecondary"),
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
                    Foreground = (Brush)_resourceOwner.FindResource("TextPrimary"),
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
                    BorderBrush = (Brush)_resourceOwner.FindResource("TextSecondary"),
                    BorderThickness = new Thickness(3, 0, 0, 0),
                    Padding = new Thickness(8, 1, 0, 1),
                    Margin = new Thickness(0, 2, 0, 2),
                    Child = MakeQuoteText(quote)
                });
                continue;
            }
            if (trimmed.StartsWith("- ") || trimmed.StartsWith("* ") || trimmed.StartsWith("+ "))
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
        tb.Foreground = (Brush)_resourceOwner.FindResource("TextSecondary");
        return tb;
    }

    TextBlock MakeInlineTextBlock(string text)
    {
        bool dark = _isDark();
        var textColor = new SolidColorBrush(dark
            ? Color.FromRgb(0xE6, 0xE6, 0xEB)
            : Color.FromRgb(0x2B, 0x2B, 0x30));
        var tb = new TextBlock
        {
            FontSize = 14,
            Foreground = textColor,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 1, 0, 1)
        };
        var inlineBg = new SolidColorBrush(dark
            ? Color.FromRgb(0x3D, 0x3D, 0x46) : Color.FromRgb(0xEA, 0xEA, 0xEF));
        int last = 0;
        foreach (Match m in InlinePattern.Matches(text))
        {
            if (m.Index > last) tb.Inlines.Add(new Run(text[last..m.Index]));
            Run MakeRun(string val)
            {
                var r = new Run(val);
                r.Foreground = textColor;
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
            else tb.Inlines.Add(MakeRun(m.Groups[5].Value));
            last = m.Index + m.Length;
        }
        if (last < text.Length) tb.Inlines.Add(new Run(text[last..]));
        return tb;
    }

    Border MakeCodeBlock(string code)
    {
        bool dark = _isDark();
        return new Border
        {
            CornerRadius = new CornerRadius(8),
            Background = new SolidColorBrush(dark
                ? Color.FromRgb(0x23, 0x23, 0x29) : Color.FromRgb(0xF0, 0xF0, 0xF3)),
            BorderBrush = new SolidColorBrush(dark
                ? Color.FromRgb(0x3D, 0x3D, 0x46) : Color.FromRgb(0xE0, 0xE0, 0xE5)),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 8, 10, 8),
            Margin = new Thickness(0, 3, 0, 3),
            Child = new TextBlock
            {
                Text = code.TrimEnd('\n'),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12,
                Foreground = new SolidColorBrush(dark
                    ? Color.FromRgb(0xD4, 0xD4, 0xD4) : Color.FromRgb(0x1D, 0x1D, 0x1F)),
                TextWrapping = TextWrapping.Wrap
            }
        };
    }
}