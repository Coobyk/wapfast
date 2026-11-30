using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using WapFast.WinUI.Services;

namespace WapFast.WinUI.Controls;

public sealed class FormattedTextControl : UserControl
{
    private readonly RichTextBlock _richText;

    public FormattedTextControl()
    {
        _richText = new RichTextBlock
        {
            IsTextSelectionEnabled = true,
            TextWrapping = TextWrapping.Wrap,
        };
        Content = _richText;
    }

    public void SetText(string? text)
    {
        _richText.Blocks.Clear();
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var inCodeBlock = false;
        var codeLines = new List<string>();

        foreach (var rawLine in lines)
        {
            var line = rawLine;
            if (line.TrimStart().StartsWith("```", StringComparison.Ordinal))
            {
                if (inCodeBlock)
                {
                    AddCodeBlock(codeLines);
                    codeLines.Clear();
                    inCodeBlock = false;
                }
                else
                {
                    inCodeBlock = true;
                    var remainder = line.TrimStart()[3..].Trim();
                    if (!string.IsNullOrEmpty(remainder) && !remainder.EndsWith("```", StringComparison.Ordinal))
                    {
                        codeLines.Add(remainder);
                    }
                    else if (remainder.EndsWith("```", StringComparison.Ordinal))
                    {
                        AddCodeBlock(new List<string> { remainder[..^3] });
                        inCodeBlock = false;
                    }
                }
                continue;
            }

            if (inCodeBlock)
            {
                codeLines.Add(line);
                continue;
            }

            var isQuote = false;
            if (line.StartsWith("> ", StringComparison.Ordinal))
            {
                isQuote = true;
                line = line[2..];
            }
            else if (line == ">")
            {
                isQuote = true;
                line = "";
            }

            var paragraph = new Paragraph();
            if (isQuote)
            {
                paragraph.Margin = new Thickness(12, 2, 0, 2);
                var quotePrefix = new Run
                {
                    Text = "▍ ",
                    Foreground = ResolveThemeBrush("ZapQuoteBarBrush", Color.FromArgb(255, 0, 168, 132)),
                };
                paragraph.Inlines.Add(quotePrefix);
            }

            ParseInlines(paragraph.Inlines, line, 0, line.Length, TextFormat.None);
            if (paragraph.Inlines.Count == 0)
            {
                paragraph.Inlines.Add(new Run { Text = " " });
            }
            _richText.Blocks.Add(paragraph);
        }

        if (inCodeBlock)
        {
            AddCodeBlock(codeLines);
        }
    }

    public void SetTextForeground(Brush foreground) => _richText.Foreground = foreground;

    private void AddCodeBlock(IEnumerable<string> lines)
    {
        var paragraph = new Paragraph
        {
            Margin = new Thickness(0, 4, 0, 4),
            LineHeight = 18,
        };
        paragraph.Inlines.Add(new Run
        {
            Text = string.Join('\n', lines),
            FontFamily = new FontFamily("Cascadia Mono, Consolas, monospace"),
            Foreground = ResolveThemeBrush("ZapBubbleMetaBrush", Color.FromArgb(153, 255, 255, 255)),
        });
        _richText.Blocks.Add(paragraph);
    }

    private static void ParseInlines(InlineCollection output, string text, int start, int end, TextFormat format)
    {
        var plainStart = start;
        var i = start;

        while (i < end)
        {
            if (TryReadUrl(text, i, end, out var url, out var urlEnd))
            {
                AppendPlain(output, text, plainStart, i, format);
                var hyperlink = new Hyperlink();
                hyperlink.Inlines.Add(NewRun(url, format));
                hyperlink.Click += (_, _) => MediaHelper.OpenExternal(url);
                output.Add(hyperlink);
                i = urlEnd;
                plainStart = i;
                continue;
            }

            if (TryReadMention(text, i, end, out var mention, out var mentionEnd))
            {
                AppendPlain(output, text, plainStart, i, format);
                var mentionRun = NewRun(mention, format | TextFormat.Bold);
                mentionRun.Foreground = ResolveThemeBrush("ZapAccentBrush", Color.FromArgb(255, 0, 168, 132));
                output.Add(mentionRun);
                i = mentionEnd;
                plainStart = i;
                continue;
            }

            var marker = text[i];
            if (marker is '*' or '_' or '~' or '`')
            {
                var close = text.IndexOf(marker, i + 1);
                if (close > i + 1 && close < end)
                {
                    AppendPlain(output, text, plainStart, i, format);
                    if (marker == '`')
                    {
                        output.Add(NewRun(text[(i + 1)..close], format | TextFormat.Code));
                    }
                    else
                    {
                        var nested = marker switch
                        {
                            '*' => format | TextFormat.Bold,
                            '_' => format | TextFormat.Italic,
                            '~' => format | TextFormat.Strike,
                            _ => format,
                        };
                        ParseInlines(output, text, i + 1, close, nested);
                    }
                    i = close + 1;
                    plainStart = i;
                    continue;
                }
            }

            i++;
        }

        AppendPlain(output, text, plainStart, end, format);
    }

    private static bool TryReadUrl(string text, int index, int end, out string url, out int urlEnd)
    {
        url = "";
        urlEnd = index;
        if (!(text.AsSpan(index, Math.Min(7, end - index)).StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
              text.AsSpan(index, Math.Min(8, end - index)).StartsWith("https://", StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }
        if (index > 0 && !char.IsWhiteSpace(text[index - 1]) && text[index - 1] is not ('(' or '[' or '<' or '>'))
        {
            return false;
        }

        var stop = index;
        while (stop < end && !char.IsWhiteSpace(text[stop]) && text[stop] is not '<' and not '>' and not '"' and not '\'')
        {
            stop++;
        }
        while (stop > index && text[stop - 1] is '.' or ',' or ';' or ':' or '!' or '?' or ')' or ']')
        {
            stop--;
        }
        if (stop <= index + 8)
        {
            return false;
        }
        url = text[index..stop];
        urlEnd = stop;
        return true;
    }

    private static bool TryReadMention(string text, int index, int end, out string mention, out int mentionEnd)
    {
        mention = "";
        mentionEnd = index;
        if (text[index] != '@' || index + 1 >= end || !(char.IsLetterOrDigit(text[index + 1]) || text[index + 1] == '+'))
        {
            return false;
        }
        if (index > 0 && !char.IsWhiteSpace(text[index - 1]) && text[index - 1] is not ('(' or '[' or '>'))
        {
            return false;
        }

        var stop = index + 1;
        while (stop < end && (char.IsLetterOrDigit(text[stop]) || text[stop] is '+' or '_' or '.' or '-'))
        {
            stop++;
        }
        if (stop == index + 1)
        {
            return false;
        }
        mention = text[index..stop];
        mentionEnd = stop;
        return true;
    }

    private static void AppendPlain(InlineCollection output, string text, int start, int end, TextFormat format)
    {
        if (end > start)
        {
            output.Add(NewRun(text[start..end], format));
        }
    }

    private static Run NewRun(string value, TextFormat format)
    {
        var run = new Run { Text = value };
        if ((format & TextFormat.Bold) != 0) run.FontWeight = FontWeights.Bold;
        if ((format & TextFormat.Italic) != 0) run.FontStyle = Windows.UI.Text.FontStyle.Italic;
        if ((format & TextFormat.Strike) != 0) run.TextDecorations = Windows.UI.Text.TextDecorations.Strikethrough;
        if ((format & TextFormat.Code) != 0) run.FontFamily = new FontFamily("Cascadia Mono, Consolas, monospace");
        return run;
    }

    private static Brush ResolveThemeBrush(string key, Color fallback)
    {
        try
        {
            if (Application.Current?.Resources is ResourceDictionary resources &&
                resources.TryGetValue(key, out var value) && value is Brush brush)
            {
                return brush;
            }
        }
        catch { }
        return new SolidColorBrush(fallback);
    }

    [Flags]
    private enum TextFormat
    {
        None = 0,
        Bold = 1,
        Italic = 2,
        Strike = 4,
        Code = 8,
    }
}
