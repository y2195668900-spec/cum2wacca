using System.Diagnostics;
using System.Globalization;
using C2s2Sat.Core.Models;
using C2s2Sat.Core.Parsing;

namespace C2s2Sat.Core.Conversion;

public static class SatConverter
{
    public static (SatChart Chart, ConvertReport Report) ConvertFile(
        string c2sPath,
        ConvertOptions? options = null)
    {
        var c2s = C2sParser.ParseFile(c2sPath);
        string fallbackTitle = Path.GetFileNameWithoutExtension(c2sPath);
        return Convert(c2s, options, fallbackTitle);
    }

    public static (SatChart Chart, ConvertReport Report) Convert(
        C2sChart c2s,
        ConvertOptions? options = null,
        string fallbackTitle = "")
    {
        var sw = Stopwatch.StartNew();
        options ??= new ConvertOptions();
        LaneScaleMode scaleMode = options.ScaleMode;
        bool truncateAtTop = options.TruncateAtTopSeam;
        var report = new ConvertReport
        {
            SourceNoteCount = c2s.Notes.Count
        };

        var timing = new TimingMapper(c2s.Resolution);
        var sat = new SatChart
        {
            Id = $"SAT{Guid.NewGuid()}",
            Title = !string.IsNullOrWhiteSpace(options.TitleOverride) ? options.TitleOverride.Trim() : fallbackTitle,
            NotesDesigner = !string.IsNullOrWhiteSpace(options.NotesDesignerOverride)
                ? options.NotesDesignerOverride.Trim()
                : c2s.Header.GetValueOrDefault("CREATOR", string.Empty),
            Difficulty = NormalizeDifficulty(options.Difficulty),
            Level = !string.IsNullOrWhiteSpace(options.LevelOverride)
                ? options.LevelOverride.Trim()
                : NormalizeLevel(c2s.Header.GetValueOrDefault("LEVEL", "0.0")),
            AudioOffset = options.AudioOffset
        };

        // 1) Events: TEMPO & fixed 4/4 METRE
        BuildEvents(c2s, timing, sat);

        // 2) Lane toggles: Opening 32 lower-half lanes (29, 32), 48 lanes (21, 48), or full 60 lanes (15, 60)
        switch (scaleMode)
        {
            case LaneScaleMode.Scale4x60Lane:
                sat.LaneToggles.Add(new SatLaneToggle("X", new SatTimestamp(0, 0), CoordMapper.UpperSeamPos, CoordMapper.WaccaTotalLanes));
                break;
            case LaneScaleMode.Scale3x48Lane:
                sat.LaneToggles.Add(new SatLaneToggle("X", new SatTimestamp(0, 0), CoordMapper.ThreeXStartPos, 48));
                break;
            default:
                sat.LaneToggles.Add(new SatLaneToggle("X", new SatTimestamp(0, 0), CoordMapper.LowerHalfStartPos, 32));
                break;
        }

        // 3) Collect CHR positions for Hold/Slide head R-Note detection (without deduplicating stacked taps)
        var chrPositions = new List<(int Tick, int Cell, int Width)>();
        foreach (var n in c2s.Notes)
        {
            if (n.Tag != "CHR") continue;
            int? c = n.GetInt(0);
            int? w = n.GetInt(1);
            if (c is null || w is null || w <= 0) continue;
            chrPositions.Add((timing.ToGlobalC2sTick(n.Measure, n.Offset), c.Value, w.Value));
        }

        // 4) Holds & Slides (including D-type endpoint Chains)
        var slideResult = SlideAssembler.Assemble(c2s, timing, chrPositions, scaleMode, truncateAtTop, report);

        // 5) Air pairing, Tail Snaps, Sky Chains, Trace decoration lines
        var airResult = AirProcessor.Process(c2s, timing, slideResult, options, report);

        // 6) Damage (MNE) with circle-bounds discard
        var damageNotes = new List<(SatNote Note, int Tick, int Cell, int Width)>();
        if (options.IncludeDamage)
        {
            foreach (var n in c2s.Notes)
            {
                if (n.Tag != "MNE") continue;
                int? c = n.GetInt(0);
                int? w = n.GetInt(1);
                if (c is null || w is null || w <= 0)
                {
                    report.Warnings.Add($"L{n.LineNo}: MNE malformed fields, skipped.");
                    continue;
                }

                if (!CoordMapper.TryMapNote(c.Value, w.Value, scaleMode, truncateAtTop, out int pos, out int size))
                {
                    report.DiscardedOobDamageCount++;
                    continue;
                }

                int t0 = timing.ToGlobalC2sTick(n.Measure, n.Offset);
                var dmg = new SatNote
                {
                    Kind = SatNoteKind.Damage,
                    Timestamp = timing.ToSatTimestamp(t0),
                    Position = pos,
                    Size = size,
                    BonusType = SatBonusType.Normal
                };
                damageNotes.Add((dmg, t0, c.Value, w.Value));
            }
        }

        // 7) Merge all converted notes and assign SLP/SLA layers
        int totalCap =
            slideResult.HoldNotes.Count +
            slideResult.DegenerateNotes.Count +
            slideResult.SlideNodeChains.Count +
            airResult.GroundSingles.Count +
            airResult.TailSnaps.Count +
            airResult.SkyChains.Count +
            airResult.Traces.Count +
            damageNotes.Count;
        var allNotes = new List<(SatNote Note, int Tick, int Cell, int Width)>(totalCap);
        allNotes.AddRange(slideResult.HoldNotes);
        allNotes.AddRange(slideResult.DegenerateNotes);
        allNotes.AddRange(slideResult.SlideNodeChains);
        allNotes.AddRange(airResult.GroundSingles);
        allNotes.AddRange(airResult.TailSnaps);
        allNotes.AddRange(airResult.SkyChains);
        allNotes.AddRange(airResult.Traces);
        allNotes.AddRange(damageNotes);

        var layers = LayerAssigner.BuildLayers(c2s, timing, allNotes, options.RestoreSpeeds);
        sat.Layers.AddRange(layers);

        // 8) Compute @END beyond latest note/event
        int maxFullTick = SatTimestamp.TicksPerMeasure;
        foreach (var t in sat.Tempos) maxFullTick = Math.Max(maxFullTick, t.Timestamp.FullTick);
        foreach (var m in sat.Metres) maxFullTick = Math.Max(maxFullTick, m.Timestamp.FullTick);
        foreach (var l in sat.Layers)
        {
            foreach (var sp in l.Speeds) maxFullTick = Math.Max(maxFullTick, sp.Timestamp.FullTick);
            foreach (var n in l.Notes)
            {
                maxFullTick = Math.Max(maxFullTick, n.Timestamp.FullTick);
                foreach (var pt in n.Points)
                    maxFullTick = Math.Max(maxFullTick, pt.Timestamp.FullTick);
            }
        }
        int endMeasure = (maxFullTick / SatTimestamp.TicksPerMeasure) + 1;
        sat.End = new SatTimestamp(endMeasure, 0);

        // 9) Populate report stats
        report.LayerCount = sat.Layers.Count;
        report.SlideNodeChainCount = slideResult.SlideNodeChains.Count;
        report.SkyChainCount = airResult.SkyChains.Count;

        foreach (var layer in sat.Layers)
        {
            foreach (var n in layer.Notes)
            {
                switch (n.Kind)
                {
                    case SatNoteKind.Touch:
                        if (n.BonusType == SatBonusType.R) report.TouchRCount++;
                        else report.TouchCount++;
                        break;
                    case SatNoteKind.Hold:
                        if (n.BonusType == SatBonusType.R) report.HoldRCount++;
                        else report.HoldCount++;
                        break;
                    case SatNoteKind.Chain:
                        report.ChainCount++;
                        break;
                    case SatNoteKind.SnapForward:
                        if (n.BonusType == SatBonusType.R) report.SnapForwardRCount++;
                        else report.SnapForwardCount++;
                        break;
                    case SatNoteKind.SnapBackward:
                        if (n.BonusType == SatBonusType.R) report.SnapBackwardRCount++;
                        else report.SnapBackwardCount++;
                        break;
                    case SatNoteKind.Damage:
                        report.DamageCount++;
                        break;
                    case SatNoteKind.Trace:
                        report.TraceCount++;
                        break;
                }
            }
        }

        sw.Stop();
        report.ElapsedMs = sw.ElapsedMilliseconds;
        return (sat, report);
    }

    private static void BuildEvents(C2sChart c2s, TimingMapper timing, SatChart sat)
    {
        double defaultBpm = 120.0;
        if (c2s.Header.TryGetValue("BPM_DEF", out string? bpmDef) && !string.IsNullOrWhiteSpace(bpmDef))
        {
            string first = bpmDef.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty;
            if (double.TryParse(first, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsedBpm) && parsedBpm > 0)
                defaultBpm = parsedBpm;
        }

        var tempoMap = new Dictionary<int, double>();
        foreach (var b in c2s.Bpms)
        {
            var ts = timing.ToSatTimestamp(b.Measure, b.Offset);
            tempoMap[ts.FullTick] = b.Bpm;
        }
        if (!tempoMap.ContainsKey(0))
            tempoMap[0] = defaultBpm;

        foreach (var kv in tempoMap.OrderBy(x => x.Key))
            sat.Tempos.Add(new SatTempoEvent(SatTimestamp.FromFullTick(kv.Key), kv.Value));

        sat.BpmMessage = sat.Tempos[0].Tempo.ToString("0.###", CultureInfo.InvariantCulture);

        // .c2s measure/offset coordinates always live on a fixed 4/4 timing grid;
        // .c2s MET defines visual barline spacing (with swapped/custom values such as 4/12 or 4/512),
        // whereas .sat METRE rescales measure duration. Keep a fixed 4/4 METRE to preserve audio sync.
        sat.Metres.Add(new SatMetreEvent(new SatTimestamp(0, 0), 4, 4));
    }

    private static string NormalizeDifficulty(string? raw)
    {
        string d = (raw ?? string.Empty).Trim().ToUpperInvariant();
        return d is "NORMAL" or "HARD" or "EXPERT" or "INFERNO" ? d : "EXPERT";
    }

    private static string NormalizeLevel(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "0.0";
        return double.TryParse(raw.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v)
            ? v.ToString("0.0", CultureInfo.InvariantCulture)
            : "0.0";
    }
}
