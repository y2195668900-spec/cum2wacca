namespace C2s2Sat.Core.Models;

public sealed record BpmEvent(int Measure, int Offset, double Bpm);

public sealed record MetreEvent(int Measure, int Offset, int Numerator, int Denominator);

public sealed record SpeedSpan(
    int StartMeasure,
    int StartOffset,
    int DurationTicks,
    double Multiplier,
    int Channel);

public sealed record SlaArea(
    int StartTick,
    int EndTick,
    int CellStart,
    int CellEnd,
    int Channel,
    int LineNo);

public sealed record RawNote(
    string Tag,
    int Measure,
    int Offset,
    string[] Fields,
    int LineNo)
{
    public int? GetInt(int index)
    {
        if (index < 0 || index >= Fields.Length) return null;
        if (int.TryParse(Fields[index], System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture, out int v))
            return v;
        if (double.TryParse(Fields[index], System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out double dv))
            return (int)Math.Round(dv);
        return null;
    }

    public double? GetDouble(int index)
    {
        if (index < 0 || index >= Fields.Length) return null;
        return double.TryParse(Fields[index], System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out double v)
            ? v
            : null;
    }

    public string GetString(int index, string defaultValue = "")
    {
        return index >= 0 && index < Fields.Length ? Fields[index] : defaultValue;
    }
}

public sealed class C2sChart
{
    public int Resolution { get; set; } = 384;
    public Dictionary<string, string> Header { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<BpmEvent> Bpms { get; } = new();
    public List<MetreEvent> Metres { get; } = new();
    public List<SpeedSpan> SpeedSpans { get; } = new();
    public Dictionary<int, List<SlaArea>> SlaAreas { get; } = new();
    public List<RawNote> Notes { get; } = new();
    public List<string> UnknownLines { get; } = new();
    public Dictionary<string, int> SourceTagCounts { get; } = new(StringComparer.OrdinalIgnoreCase);
}
