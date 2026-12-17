using System.Globalization;
using System.Text;
using C2s2Sat.Core.Models;

namespace C2s2Sat.Core.Parsing;

public static class C2sParser
{
    private static readonly HashSet<string> NoteTags = new(StringComparer.Ordinal)
    {
        "TAP", "CHR", "FLK",
        "HLD", "HXD",
        "SLD", "SLC", "SXD", "SXC", "SLA",
        "MNE",
        "AIR", "AUL", "AUR",
        "ADW", "ADL", "ADR",
        "AHD", "AHX", "ASD", "ASC", "ALD", "ALR"
    };

    private static readonly HashSet<string> HeaderTags = new(StringComparer.Ordinal)
    {
        "VERSION", "MUSIC", "SEQUENCEID", "DIFFICULT", "LEVEL", "CREATOR",
        "BPM_DEF", "MET_DEF", "RESOLUTION", "CLK_DEF", "PROGJUDGE_BPM",
        "PROGJUDGE_AER", "TUTORIAL", "T_JUDGE_ALL", "T_JUDGE_TAP",
        "T_JUDGE_HLD", "T_JUDGE_SLD", "T_JUDGE_AIR", "T_JUDGE_FLK",
        "T_NOTE_ALL"
    };

    static C2sParser()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public static C2sChart ParseFile(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        string text = DecodeBytes(bytes);
        return ParseText(text);
    }

    private static string DecodeBytes(byte[] bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);

        try
        {
            var utf8Strict = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
            return utf8Strict.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            try
            {
                return Encoding.GetEncoding(932).GetString(bytes);
            }
            catch
            {
                return Encoding.UTF8.GetString(bytes);
            }
        }
    }

    public static C2sChart ParseText(string text)
    {
        var chart = new C2sChart();
        chart.Notes.EnsureCapacity(Math.Max(256, text.Length / 28));

        var span = text.AsSpan();
        int lineNo = 0;
        int pos = 0;

        while (pos <= span.Length)
        {
            int nextNl = span[pos..].IndexOf('\n');
            ReadOnlySpan<char> line;
            if (nextNl < 0)
            {
                line = span[pos..];
                pos = span.Length + 1;
            }
            else
            {
                line = span.Slice(pos, nextNl);
                pos += nextNl + 1;
            }

            if (line.Length > 0 && line[^1] == '\r')
                line = line[..^1];

            lineNo++;
            if (line.IsWhiteSpace())
                continue;

            ParseLine(chart, line, lineNo);
        }

        return chart;
    }

    private static void ParseLine(C2sChart chart, ReadOnlySpan<char> line, int lineNo)
    {
        Span<Range> ranges = stackalloc Range[20];
        int fieldCount = SplitTabs(line, ranges, out string[]? overflowFields);

        ReadOnlySpan<char> tagSpan = GetFieldSpan(line, ranges, overflowFields, 0).Trim();
        if (tagSpan.IsEmpty)
            return;

        string tag = tagSpan.ToString();

        if (tag == "RESOLUTION" && fieldCount >= 2)
        {
            var f1 = GetFieldSpan(line, ranges, overflowFields, 1).Trim();
            if (TryParseDouble(f1, out double resVal) && (int)resVal > 0)
                chart.Resolution = (int)resVal;
            chart.Header[tag] = f1.ToString();
            return;
        }

        if (tag == "BPM")
        {
            if (fieldCount >= 4 &&
                TryParseInt(GetFieldSpan(line, ranges, overflowFields, 1).Trim(), out int m) &&
                TryParseInt(GetFieldSpan(line, ranges, overflowFields, 2).Trim(), out int o) &&
                TryParseDouble(GetFieldSpan(line, ranges, overflowFields, 3).Trim(), out double bpm) &&
                bpm > 0)
            {
                chart.Bpms.Add(new BpmEvent(m, o, bpm));
            }
            else
            {
                chart.UnknownLines.Add(line.ToString());
            }
            return;
        }

        if (tag == "MET")
        {
            if (fieldCount >= 5 &&
                TryParseInt(GetFieldSpan(line, ranges, overflowFields, 1).Trim(), out int m) &&
                TryParseInt(GetFieldSpan(line, ranges, overflowFields, 2).Trim(), out int o) &&
                TryParseInt(GetFieldSpan(line, ranges, overflowFields, 3).Trim(), out int num) &&
                TryParseInt(GetFieldSpan(line, ranges, overflowFields, 4).Trim(), out int den) &&
                num > 0 && den > 0)
            {
                chart.Metres.Add(new MetreEvent(m, o, num, den));
            }
            else
            {
                chart.UnknownLines.Add(line.ToString());
            }
            return;
        }

        if (tag is "SFL" or "SLP")
        {
            if (fieldCount >= 5 &&
                TryParseInt(GetFieldSpan(line, ranges, overflowFields, 1).Trim(), out int m) &&
                TryParseInt(GetFieldSpan(line, ranges, overflowFields, 2).Trim(), out int o) &&
                TryParseInt(GetFieldSpan(line, ranges, overflowFields, 3).Trim(), out int dur) &&
                TryParseDouble(GetFieldSpan(line, ranges, overflowFields, 4).Trim(), out double mult))
            {
                int ch = 0;
                if (tag == "SLP" && fieldCount >= 6 &&
                    TryParseDouble(GetFieldSpan(line, ranges, overflowFields, 5).Trim(), out double chVal))
                {
                    ch = Math.Max(0, (int)Math.Round(chVal));
                }
                chart.SpeedSpans.Add(new SpeedSpan(m, o, Math.Max(0, dur), mult, ch));
            }
            else
            {
                chart.UnknownLines.Add(line.ToString());
            }
            return;
        }

        if (NoteTags.Contains(tag))
        {
            if (fieldCount >= 3 &&
                TryParseInt(GetFieldSpan(line, ranges, overflowFields, 1).Trim(), out int m) &&
                TryParseInt(GetFieldSpan(line, ranges, overflowFields, 2).Trim(), out int o))
            {
                string[] fields;
                if (fieldCount > 3)
                {
                    fields = new string[fieldCount - 3];
                    for (int k = 3; k < fieldCount; k++)
                        fields[k - 3] = GetFieldSpan(line, ranges, overflowFields, k).Trim().ToString();
                }
                else
                {
                    fields = Array.Empty<string>();
                }

                chart.Notes.Add(new RawNote(tag, m, o, fields, lineNo));
                chart.SourceTagCounts[tag] = chart.SourceTagCounts.GetValueOrDefault(tag) + 1;

                if (tag == "SLA" && fieldCount >= 7 &&
                    TryParseDouble(GetFieldSpan(line, ranges, overflowFields, 3).Trim(), out double cellD) &&
                    TryParseDouble(GetFieldSpan(line, ranges, overflowFields, 4).Trim(), out double widthD) &&
                    TryParseDouble(GetFieldSpan(line, ranges, overflowFields, 5).Trim(), out double durD) &&
                    TryParseDouble(GetFieldSpan(line, ranges, overflowFields, 6).Trim(), out double slaChD))
                {
                    int cell = (int)Math.Round(cellD);
                    int width = (int)Math.Round(widthD);
                    int dur = Math.Max(0, (int)Math.Round(durD));
                    int slaCh = (int)Math.Round(slaChD);
                    if (slaCh > 0 && width > 0)
                    {
                        int t0 = m * chart.Resolution + o;
                        int t1 = t0 + dur;
                        if (!chart.SlaAreas.TryGetValue(slaCh, out var list))
                        {
                            list = new List<SlaArea>();
                            chart.SlaAreas[slaCh] = list;
                        }
                        list.Add(new SlaArea(t0, t1, cell, cell + width, slaCh, lineNo));
                    }
                }
            }
            else
            {
                chart.UnknownLines.Add(line.ToString());
            }
            return;
        }

        if (HeaderTags.Contains(tag) || tag.StartsWith("T_JUDGE_", StringComparison.Ordinal) || tag.StartsWith("T_NOTE_", StringComparison.Ordinal))
        {
            if (fieldCount <= 1)
            {
                chart.Header[tag] = string.Empty;
            }
            else if (fieldCount == 2)
            {
                chart.Header[tag] = GetFieldSpan(line, ranges, overflowFields, 1).Trim().ToString();
            }
            else
            {
                var sb = new StringBuilder();
                for (int k = 1; k < fieldCount; k++)
                {
                    var part = GetFieldSpan(line, ranges, overflowFields, k).Trim();
                    if (part.IsEmpty) continue;
                    if (sb.Length > 0) sb.Append(' ');
                    sb.Append(part);
                }
                chart.Header[tag] = sb.ToString();
            }
            return;
        }

        chart.Header.TryAdd(tag, fieldCount > 1 ? GetFieldSpan(line, ranges, overflowFields, 1).Trim().ToString() : string.Empty);
        chart.UnknownLines.Add(line.ToString());
    }

    private static int SplitTabs(ReadOnlySpan<char> line, Span<Range> ranges, out string[]? overflowFields)
    {
        int count = 0;
        int start = 0;
        for (int i = 0; i <= line.Length; i++)
        {
            if (i == line.Length || line[i] == '\t')
            {
                if (count < ranges.Length)
                {
                    ranges[count++] = new Range(start, i);
                }
                else
                {
                    overflowFields = line.ToString().Split('\t');
                    return overflowFields.Length;
                }
                start = i + 1;
            }
        }
        overflowFields = null;
        return count;
    }

    private static ReadOnlySpan<char> GetFieldSpan(
        ReadOnlySpan<char> line,
        ReadOnlySpan<Range> ranges,
        string[]? overflowFields,
        int index)
    {
        return overflowFields is not null
            ? overflowFields[index].AsSpan()
            : line[ranges[index]];
    }

    private static bool TryParseInt(ReadOnlySpan<char> s, out int value) =>
        int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);

    private static bool TryParseDouble(ReadOnlySpan<char> s, out double value) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
}
