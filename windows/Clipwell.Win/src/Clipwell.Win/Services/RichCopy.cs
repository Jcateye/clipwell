using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using Clipwell.Core.Models;

namespace Clipwell.Win.Services;

// Only visible text and numeric style markers leave the device, never the RTF/HTML source.
internal sealed class RichCopy
{
    private record Style(bool Bold, bool Italic, bool Underline, double Size = 15, Color? Color = null);
    private readonly List<Style> _styles = [new(false, false, false)];
    private static readonly Regex Marker = new(@"⟦(\d{1,5})⟧");
    public string Input { get; }
    public bool Rich => _styles.Count > 1;

    public RichCopy(ParsedClip clip, string plain)
    {
        Input = plain;
        if (clip.PayloadData == null || plain.Contains('⟦') || clip.PayloadData.Length > 2_000_000) return;
        var spans = new List<(int Start, int End, Style Style)>();
        var offset = 0;
        void Add(string text, Style style)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            var start = plain.IndexOf(text, offset, StringComparison.Ordinal);
            if (start < 0) return;
            offset = start + text.Length;
            if (spans.Count < 120) spans.Add((start, offset, style));
        }
        if (clip.Type == ClipType.Rtf)
        {
            var doc = new FlowDocument();
            var range = new TextRange(doc.ContentStart, doc.ContentEnd);
            try
            {
                using var stream = new MemoryStream(clip.PayloadData);
                range.Load(stream, DataFormats.Rtf);
                for (var p = doc.ContentStart; p != null; p = p.GetNextContextPosition(LogicalDirection.Forward))
                {
                    if (p.GetPointerContext(LogicalDirection.Forward) != TextPointerContext.Text || p.Parent is not Run r) continue;
                    var ink = (r.Foreground as SolidColorBrush)?.Color;
                    Add(r.Text, new(r.FontWeight.ToOpenTypeWeight() >= 600, r.FontStyle == FontStyles.Italic,
                        r.TextDecorations?.Count > 0, Math.Clamp(r.FontSize, 13, 24), ink));
                }
            }
            catch (Exception ex) when (ex is ArgumentException or FormatException or IOException or InvalidOperationException)
            { return; }
        }
        else if (clip.Type == ClipType.Html)
        {
            // Do not execute HTML, resolve URLs or load external resources.
            var html = Encoding.UTF8.GetString(clip.PayloadData);
            var bold = 0; var italic = 0; var underline = 0;
            foreach (Match m in Regex.Matches(html, @"<(/?)([a-zA-Z0-9]+)[^>]*>|<[^>]*>|[^<]+", RegexOptions.None, TimeSpan.FromMilliseconds(180)))
            {
                if (m.Value[0] != '<') {
                    if (bold + italic + underline > 0)
                        Add(WebUtility.HtmlDecode(m.Value), new(bold > 0, italic > 0, underline > 0));
                    continue;
                }
                var delta = m.Groups[1].Length > 0 ? -1 : 1;
                switch (m.Groups[2].Value.ToLowerInvariant())
                {
                    case "strong": case "b": bold = Math.Max(0, bold + delta); break;
                    case "em": case "i": italic = Math.Max(0, italic + delta); break;
                    case "u": underline = Math.Max(0, underline + delta); break;
                }
            }
        }
        var result = new StringBuilder();
        var pos = 0;
        foreach (var span in spans)
        {
            result.Append(plain[pos..span.Start]).Append($"⟦{_styles.Count}⟧").Append(plain[span.Start..span.End]).Append("⟦0⟧");
            pos = span.End;
            _styles.Add(span.Style);
        }
        Input = result.Append(plain[pos..]).ToString();
    }

    public string Plain(string text) => Rich ? Marker.Replace(text, "") : text;

    public Paragraph Render(string text, bool dark)
    {
        var paragraph = new Paragraph { Margin = new Thickness(0) };
        int index = 0, cursor = 0;
        void Append(string section)
        {
            if (section.Length == 0) return;
            var style = _styles[index];
            var run = new Run(section) {
                FontWeight = style.Bold ? FontWeights.Bold : FontWeights.Normal,
                FontStyle = style.Italic ? FontStyles.Italic : FontStyles.Normal,
                FontSize = style.Size
            };
            if (style.Underline) run.TextDecorations = TextDecorations.Underline;
            if (style.Color is Color c && (!dark || c.R + c.G + c.B > 390)) run.Foreground = new SolidColorBrush(c);
            paragraph.Inlines.Add(run);
        }
        if (Rich) foreach (Match match in Marker.Matches(text))
        {
            Append(text[cursor..match.Index]);
            index = int.TryParse(match.Groups[1].Value, out var id) && id < _styles.Count ? id : 0;
            cursor = match.Index + match.Length;
        }
        Append(text[cursor..]);
        return paragraph;
    }

    public DataObject ForPaste(string translation)
    {
        var data = new DataObject();
        data.SetText(Plain(translation));
        if (Rich)
        {
            var doc = new FlowDocument(Render(translation, false));
            using var stream = new MemoryStream();
            new TextRange(doc.ContentStart, doc.ContentEnd).Save(stream, DataFormats.Rtf);
            data.SetData(DataFormats.Rtf, Encoding.ASCII.GetString(stream.ToArray()));
        }
        return data;
    }
}
