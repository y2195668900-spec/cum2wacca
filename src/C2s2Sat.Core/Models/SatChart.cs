namespace C2s2Sat.Core.Models;

public readonly record struct SatTimestamp(int Measure, int Tick) : IComparable<SatTimestamp>
{
    public const int TicksPerMeasure = 1920;

    public int FullTick => Measure * TicksPerMeasure + Tick;

    public static SatTimestamp FromFullTick(int fullTick)
    {
        if (fullTick < 0) fullTick = 0;
        return new SatTimestamp(fullTick / TicksPerMeasure, fullTick % TicksPerMeasure);
    }

    public int CompareTo(SatTimestamp other) => FullTick.CompareTo(other.FullTick);
}

public enum SatBonusType
{
    Normal,
    Bonus,
    R
}

public enum SatJudgementType
{
    Normal,
    Fake,
    Autoplay
}

public enum SatTraceColor
{
    White,
    Black,
    Green,
    Red,
    Sky,
    Orange,
    Yellow,
    Violet,
    Lime,
    Blue,
    Pink
}

public enum SatHoldPointRenderType
{
    Hidden,
    Visible
}

public enum SatNoteKind
{
    Touch,
    Chain,
    SnapForward,
    SnapBackward,
    Damage,
    Hold,
    Trace
}

public sealed record SatPoint(
    SatTimestamp Timestamp,
    int Position,
    int Size,
    SatHoldPointRenderType RenderType = SatHoldPointRenderType.Visible);

public sealed class SatNote
{
    public required SatNoteKind Kind { get; init; }
    public required SatTimestamp Timestamp { get; init; }
    public required int Position { get; init; }
    public required int Size { get; init; }
    public SatBonusType BonusType { get; init; } = SatBonusType.Normal;
    public SatJudgementType JudgementType { get; init; } = SatJudgementType.Normal;
    public SatTraceColor TraceColor { get; init; } = SatTraceColor.White;
    public bool TraceVisible { get; init; } = true;
    public List<SatPoint> Points { get; } = new();
    public int AssignedChannel { get; set; }
}

public sealed record SatTempoEvent(SatTimestamp Timestamp, double Tempo);

public sealed record SatMetreEvent(SatTimestamp Timestamp, int Upper, int Lower);

public sealed record SatSpeedEvent(SatTimestamp Timestamp, double Speed);

public sealed record SatLaneToggle(string Direction, SatTimestamp Timestamp, int Position, int Size);

public sealed class SatLayer
{
    public required string Name { get; init; }
    public List<SatSpeedEvent> Speeds { get; } = new();
    public List<SatNote> Notes { get; } = new();
}

public sealed class SatChart
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Reading { get; set; } = string.Empty;
    public string Artist { get; set; } = string.Empty;
    public string BpmMessage { get; set; } = string.Empty;
    public string Revision { get; set; } = string.Empty;
    public string NotesDesigner { get; set; } = string.Empty;
    public string Difficulty { get; set; } = "EXPERT";
    public string Level { get; set; } = "0.0";
    public double ClearThreshold { get; set; } = 0.45;
    public SatTimestamp PreviewBegin { get; set; } = new(0, 0);
    public SatTimestamp PreviewEnd { get; set; } = new(4, 0);
    public string Background { get; set; } = "AUTO";
    public double AudioOffset { get; set; }
    public double VideoOffset { get; set; }
    public SatTimestamp End { get; set; } = new(1, 0);

    public List<SatTempoEvent> Tempos { get; } = new();
    public List<SatMetreEvent> Metres { get; } = new();
    public List<SatLaneToggle> LaneToggles { get; } = new();
    public List<SatLayer> Layers { get; } = new();
}
