namespace C2s2Sat.Core.Models;

public sealed class ConvertOptions
{
    public string Difficulty { get; set; } = "EXPERT";
    public string? TitleOverride { get; set; }
    public string? NotesDesignerOverride { get; set; }
    public string? LevelOverride { get; set; }
    public double AudioOffset { get; set; } = 0.0;
    public bool IncludeTrace { get; set; } = true;
    public bool IncludeDamage { get; set; } = true;
    public bool ConvertSkyNotesToChain { get; set; } = true;
    public bool RestoreSpeeds { get; set; } = true;
    public bool SixtyLaneMode { get; set; } = false;
}

public sealed class ConvertReport
{
    public int SourceNoteCount { get; set; }
    public int TouchCount { get; set; }
    public int TouchRCount { get; set; }
    public int HoldCount { get; set; }
    public int HoldRCount { get; set; }
    public int ChainCount { get; set; }
    public int SlideNodeChainCount { get; set; }
    public int SkyChainCount { get; set; }
    public int SnapForwardCount { get; set; }
    public int SnapForwardRCount { get; set; }
    public int SnapBackwardCount { get; set; }
    public int SnapBackwardRCount { get; set; }
    public int DamageCount { get; set; }
    public int DiscardedOobDamageCount { get; set; }
    public int DiscardedOobOtherCount { get; set; }
    public int TraceCount { get; set; }
    public int ShortTraceFilteredCount { get; set; }
    public int LayerCount { get; set; }
    public long ElapsedMs { get; set; }
    public List<string> Warnings { get; } = new();

    public int TotalOutputNotes =>
        TouchCount + TouchRCount + HoldCount + HoldRCount + ChainCount +
        SnapForwardCount + SnapForwardRCount + SnapBackwardCount + SnapBackwardRCount +
        DamageCount + TraceCount;
}
