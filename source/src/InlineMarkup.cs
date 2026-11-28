using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Deadfire.DialogOverhaul
{
    public sealed class InlineSpan
    {
        public int Start, Length;
        public string Url, Icon, Color;
    }
    public sealed class InlineDocument
    {
        public string Text, Plain;
        public readonly List<InlineSpan> Spans = new List<InlineSpan>();
        public readonly Dictionary<int, InlineSpan> GlyphRuns = new Dictionary<int, InlineSpan>();
    }
    public static class InlineMarkup
    {
        public static InlineDocument Parse(string input, Func<string, bool> canDrawIcon, bool markGlyphs = false)
        {
            input = input ?? "";
            InlineDocument result = new InlineDocument();
            StringBuilder output = new StringBuilder(), plain = new StringBuilder();
            string url = null; int linkStart = 0;
            int nextMarker = 0x010000;
            var colors = new List<string>();
            Action<string, InlineSpan> append = delegate(string value, InlineSpan run)
            {
                // uGUI carries rich-text colours onto the glyph vertices even when
                // wrapping or missing glyphs change the number of emitted quads.
                if (markGlyphs && run != null)
                {
                    int marker;
                    string hex;
                    do
                    {
                        marker = nextMarker++;
                        hex = "#" + marker.ToString("X6");
                    } while (input.IndexOf(hex, StringComparison.OrdinalIgnoreCase) >= 0);
                    result.GlyphRuns.Add(marker, run);
                    output.Append("<color=").Append(hex);
                    if (run.Icon == null && run.Color != null && run.Color.Length == 9)
                        output.Append(run.Color, 7, 2);
                    output.Append('>').Append(value).Append("</color>");
                }
                else if (run != null && run.Icon != null)
                    output.Append("<color=#00000000>").Append(value).Append("</color>");
                else output.Append(value);
                plain.Append(value);
            };
            foreach (Match token in Regex.Matches(input, @"<[^>]*>|[^<]+|<"))
            {
                string value = token.Value;
                string color = colors.Count == 0 ? null : colors[colors.Count - 1];
                Match link = Regex.Match(value, @"^<link=""([^""]+)"">$", RegexOptions.IgnoreCase);
                Match sprite = Regex.Match(value, @"^<sprite[^>]*\bname=""([^""]+)""[^>]*>$", RegexOptions.IgnoreCase);
                if (link.Success) { url = link.Groups[1].Value; linkStart = plain.Length; }
                else if (value.Equals("</link>", StringComparison.OrdinalIgnoreCase))
                {
                    if (url != null && plain.Length > linkStart) result.Spans.Add(new InlineSpan { Start = linkStart, Length = plain.Length - linkStart, Url = url });
                    url = null;
                }
                else if (sprite.Success)
                {
                    string name = sprite.Groups[1].Value;
                    if (canDrawIcon != null && canDrawIcon(name))
                    {
                        append("\u2009", null);
                        var icon = new InlineSpan { Start = plain.Length, Length = 1, Url = url, Icon = name, Color = color ?? "#FFFFFF" };
                        result.Spans.Add(icon);
                        append("\u25A0", icon);
                        append("\u2009", null);
                    }
                    else
                    {
                        string label = url != null && Formatting.IconLinkLabel != null ? Formatting.IconLinkLabel(url) : null;
                        if (String.IsNullOrEmpty(label)) label = Formatting.SpriteLabel(value);
                        append(label, url == null ? null : new InlineSpan { Url = url, Color = color });
                    }
                }
                else
                {
                    if (!value.StartsWith("<") || value == "<") append(value, url == null ? null : new InlineSpan { Url = url, Color = color });
                    else output.Append(value);
                    Match colorTag = Regex.Match(value, @"^<color=(#[0-9a-f]{6}(?:[0-9a-f]{2})?)>$", RegexOptions.IgnoreCase);
                    if (colorTag.Success) colors.Add(colorTag.Groups[1].Value);
                    else if (value.Equals("</color>", StringComparison.OrdinalIgnoreCase) && colors.Count > 0) colors.RemoveAt(colors.Count - 1);
                }
            }
            if (url != null && plain.Length > linkStart) result.Spans.Add(new InlineSpan { Start = linkStart, Length = plain.Length - linkStart, Url = url });
            result.Text = output.ToString(); result.Plain = plain.ToString(); return result;
        }
    }
}
