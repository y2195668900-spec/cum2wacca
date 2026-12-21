using C2s2Sat.Core.Models;

namespace C2s2Sat.Core.Conversion;

public sealed record AirProcessResult(
    List<(SatNote Note, int Tick, int Cell, int Width)> GroundSingles,
    List<(SatNote Note, int Tick, int Cell, int Width)> TailSnaps,
    List<(SatNote Note, int Tick, int Cell, int Width)> SkyChains,
    List<(SatNote Note, int StartTick, int Cell, int Width)> Traces);

public static class AirProcessor
{
    private const int AirBeatTol = 1;
    private const int AirMaxHitNotes = 4;
    private const int AirPreNoteTicksBase = 10;
    private const double AirMinBeatSpan = 0.2;

    private static readonly HashSet<string> UpArrowTags = new(StringComparer.Ordinal) { "AIR", "AUL", "AUR" };
    private static readonly HashSet<string> DownArrowTags = new(StringComparer.Ordinal) { "ADW", "ADL", "ADR" };
    private static readonly HashSet<string> AirHoldSlideAttachTags = new(StringComparer.Ordinal) { "AHD", "AHX", "ASD", "ASC" };
    private static readonly HashSet<string> HitNoteTags = new(StringComparer.Ordinal)
    {
        "TAP", "CHR", "FLK", "HLD", "HXD", "SLD", "SLC", "SXD", "SXC"
    };
    private static readonly HashSet<string> SkyKeyCandidateTags = new(StringComparer.Ordinal)
    {
        "AIR", "AUL", "AUR", "ADW", "ADL", "ADR", "ALR", "AHD", "ASD", "ALD"
    };
    private static readonly HashSet<string> HoldTargetTags = new(StringComparer.Ordinal)
    {
        "HLD", "HXD", "SLD", "SLC", "SXD", "SXC"
    };
    private static readonly HashSet<string> SingleTargetTags = new(StringComparer.Ordinal)
    {
        "TAP", "CHR", "FLK"
    };

    private sealed class AirEntry
    {
        public required RawNote Raw { get; init; }
        public required int Tick { get; init; }
        public required int Cell { get; init; }
        public required int Width { get; init; }
        public required string TargetTag { get; init; }
        public bool IsDown => DownArrowTags.Contains(Raw.Tag);
        public bool IsUpArrow => UpArrowTags.Contains(Raw.Tag);
        public bool IsAirHoldOrSlide => AirHoldSlideAttachTags.Contains(Raw.Tag);
        public bool ConsumedAsAttachment { get; set; }
    }

    private sealed class TraceSeg
    {
        public required int T0 { get; init; }
        public required int T1 { get; init; }
        public required int Sc { get; init; }
        public required int Sw { get; init; }
        public required int Ec { get; init; }
        public required int Ew { get; init; }
        public required string RawColor { get; init; }
        public required int Col2 { get; init; }
        public required string Tag { get; init; }
    }

    public static AirProcessResult Process(
        C2sChart chart,
        TimingMapper timing,
        SlideAssemblyResult slides,
        ConvertOptions options,
        ConvertReport report)
    {
        LaneScaleMode scaleMode = options.ScaleMode;
        bool truncateAtTop = options.TruncateAtTopSeam;
        var groundSingles = new List<(SatNote, int, int, int)>(chart.Notes.Count / 4);
        var tailSnaps = new List<(SatNote, int, int, int)>();
        var skyChains = new List<(SatNote, int, int, int)>();
        var traces = new List<(SatNote, int, int, int)>();

        // 1) Collect attachable Air entries
        var airEntries = new List<AirEntry>();
        var airByTick = new Dictionary<int, List<AirEntry>>();
        foreach (var n in chart.Notes)
        {
            if (!UpArrowTags.Contains(n.Tag) && !DownArrowTags.Contains(n.Tag) && !AirHoldSlideAttachTags.Contains(n.Tag))
                continue;

            int? c = n.GetInt(0);
            int? w = n.GetInt(1);
            if (c is null || w is null || w <= 0) continue;

            int tick = timing.ToGlobalC2sTick(n.Measure, n.Offset);
            var entry = new AirEntry
            {
                Raw = n,
                Tick = tick,
                Cell = c.Value,
                Width = w.Value,
                TargetTag = n.GetString(2).ToUpperInvariant()
            };
            airEntries.Add(entry);

            if (!airByTick.TryGetValue(tick, out var list))
            {
                list = new List<AirEntry>(2);
                airByTick[tick] = list;
            }
            list.Add(entry);
        }

        // 2) Ground single notes (TAP, CHR, FLK) + Air attachment -> TOUCH / CHAIN / SNFWD / SNBWD
        var matchBuf = new List<AirEntry>(4);
        foreach (var n in chart.Notes)
        {
            if (!SingleTargetTags.Contains(n.Tag)) continue;
            int? cOpt = n.GetInt(0);
            int? wOpt = n.GetInt(1);
            if (cOpt is null || wOpt is null || wOpt <= 0)
            {
                report.Warnings.Add($"L{n.LineNo}: {n.Tag} malformed fields, skipped.");
                continue;
            }

            int cell = cOpt.Value;
            int width = wOpt.Value;
            int t0 = timing.ToGlobalC2sTick(n.Measure, n.Offset);
            if (!CoordMapper.TryMapNote(cell, width, scaleMode, truncateAtTop, out int pos, out int size))
            {
                report.DiscardedOobOtherCount++;
                continue;
            }

            matchBuf.Clear();
            FindMatchingAirs(airByTick, t0, cell, width, forHoldTail: false, matchBuf);
            bool hasDown = false;
            bool hasUp = false;
            for (int i = 0; i < matchBuf.Count; i++)
            {
                var a = matchBuf[i];
                if (a.IsDown) hasDown = true;
                else if (a.IsUpArrow || a.IsAirHoldOrSlide) hasUp = true;
                a.ConsumedAsAttachment = true;
            }

            SatNoteKind kind;
            SatBonusType bonus;
            if (hasDown)
            {
                kind = SatNoteKind.SnapBackward;
                bonus = n.Tag == "CHR" ? SatBonusType.R : SatBonusType.Normal;
            }
            else if (hasUp)
            {
                kind = SatNoteKind.SnapForward;
                bonus = n.Tag == "CHR" ? SatBonusType.R : SatBonusType.Normal;
            }
            else if (n.Tag == "FLK")
            {
                kind = SatNoteKind.Chain;
                bonus = SatBonusType.Normal;
            }
            else if (n.Tag == "CHR")
            {
                kind = SatNoteKind.Touch;
                bonus = SatBonusType.R;
            }
            else
            {
                kind = SatNoteKind.Touch;
                bonus = SatBonusType.Normal;
            }

            var note = new SatNote
            {
                Kind = kind,
                Timestamp = timing.ToSatTimestamp(t0),
                Position = pos,
                Size = size,
                BonusType = bonus
            };
            groundSingles.Add((note, t0, cell, width));
        }

        // 3) Hold / Slide tail + Air attachment -> overlaid SNFWD / SNBWD at tail
        foreach (var tail in slides.Tails)
        {
            matchBuf.Clear();
            FindMatchingAirs(airByTick, tail.EndTick, tail.Cell, tail.Width, forHoldTail: true, matchBuf);
            if (matchBuf.Count == 0) continue;

            if (!CoordMapper.TryMapNote(tail.Cell, tail.Width, scaleMode, truncateAtTop, out int pos, out int size))
                continue;

            bool hasDown = false;
            bool hasUp = false;
            for (int i = 0; i < matchBuf.Count; i++)
            {
                var a = matchBuf[i];
                if (a.IsDown) hasDown = true;
                else if (a.IsUpArrow || a.IsAirHoldOrSlide) hasUp = true;
                a.ConsumedAsAttachment = true;
            }

            if (hasDown || hasUp)
            {
                var snap = new SatNote
                {
                    Kind = hasDown ? SatNoteKind.SnapBackward : SatNoteKind.SnapForward,
                    Timestamp = timing.ToSatTimestamp(tail.EndTick),
                    Position = pos,
                    Size = size,
                    BonusType = SatBonusType.Normal
                };
                tailSnaps.Add((snap, tail.EndTick, tail.Cell, tail.Width));
            }
        }

        // 4) Sky notes ("天键") -> normal CHAIN
        if (options.ConvertSkyNotesToChain)
        {
            BuildSkyNoteChains(chart, timing, slides, groundSingles, airEntries, scaleMode, truncateAtTop, skyChains);
        }

        // 5) Air lines (ALD, ASC, ASD, AHD, AHX) + SLA -> TRACE (size=2, center-aligned, short-line filtered)
        if (options.IncludeTrace)
        {
            BuildTraces(chart, timing, scaleMode, truncateAtTop, traces, report);
        }

        return new AirProcessResult(groundSingles, tailSnaps, skyChains, traces);
    }

    private static void FindMatchingAirs(
        Dictionary<int, List<AirEntry>> airByTick,
        int tick,
        int cell,
        int width,
        bool forHoldTail,
        List<AirEntry> output)
    {
        for (int dt = -AirBeatTol; dt <= AirBeatTol; dt++)
        {
            if (!airByTick.TryGetValue(tick + dt, out var candidates))
                continue;

            for (int i = 0; i < candidates.Count; i++)
            {
                var a = candidates[i];
                if (a.ConsumedAsAttachment) continue;

                if (forHoldTail && SingleTargetTags.Contains(a.TargetTag)) continue;
                if (!forHoldTail && HoldTargetTags.Contains(a.TargetTag)) continue;

                bool exact = a.Cell == cell && a.Width == width;
                bool targetOverlap = a.Cell < cell + width && cell < a.Cell + a.Width &&
                    (forHoldTail ? HoldTargetTags.Contains(a.TargetTag) : SingleTargetTags.Contains(a.TargetTag));

                if (exact || targetOverlap)
                    output.Add(a);
            }
        }
    }

    private static void BuildSkyNoteChains(
        C2sChart chart,
        TimingMapper timing,
        SlideAssemblyResult slides,
        List<(SatNote Note, int Tick, int Cell, int Width)> groundSingles,
        List<AirEntry> airEntries,
        LaneScaleMode scaleMode,
        bool truncateAtTop,
        List<(SatNote Note, int Tick, int Cell, int Width)> skyChains)
    {
        var consumedRawNotes = new HashSet<int>(airEntries.Count);
        foreach (var a in airEntries)
        {
            if (a.ConsumedAsAttachment)
                consumedRawNotes.Add(a.Raw.LineNo);
        }

        var playableByTick = new Dictionary<int, HashSet<(int Pos, int Size)>>(groundSingles.Count + slides.HoldNotes.Count * 2);
        var hostByTick = new Dictionary<int, HashSet<(int Pos, int Size)>>(groundSingles.Count + slides.HoldNotes.Count);

        void AddPlayable(int satFullTick, int pos, int size)
        {
            int c2sTick = (int)Math.Round(satFullTick * (timing.SourceResolution / (double)SatTimestamp.TicksPerMeasure));
            if (!playableByTick.TryGetValue(c2sTick, out var set))
            {
                set = new HashSet<(int, int)>();
                playableByTick[c2sTick] = set;
            }
            set.Add((pos, size));
        }

        foreach (var (note, _, _, _) in groundSingles)
            AddPlayable(note.Timestamp.FullTick, note.Position, note.Size);
        foreach (var (note, _, _, _) in slides.DegenerateNotes)
            AddPlayable(note.Timestamp.FullTick, note.Position, note.Size);
        foreach (var (note, _, _, _) in slides.HoldNotes)
        {
            AddPlayable(note.Timestamp.FullTick, note.Position, note.Size);
            if (note.Points.Count > 1)
            {
                var endPt = note.Points[^1];
                AddPlayable(endPt.Timestamp.FullTick, endPt.Position, endPt.Size);
            }
        }
        foreach (var (note, _, _, _) in slides.SlideNodeChains)
            AddPlayable(note.Timestamp.FullTick, note.Position, note.Size);

        foreach (var n in chart.Notes)
        {
            if (!HitNoteTags.Contains(n.Tag)) continue;
            int? c = n.GetInt(0);
            int? w = n.GetInt(1);
            if (c is null || w is null || w <= 0) continue;
            if (!CoordMapper.TryMapNote(c.Value, w.Value, scaleMode, truncateAtTop, out int pos, out int size)) continue;

            int t0 = timing.ToGlobalC2sTick(n.Measure, n.Offset);
            if (!hostByTick.TryGetValue(t0, out var set))
            {
                set = new HashSet<(int, int)>();
                hostByTick[t0] = set;
            }
            set.Add((pos, size));
        }

        int preTicks = Math.Max(AirBeatTol + 1, (int)Math.Round(AirPreNoteTicksBase * timing.SourceResolution / 384.0));
        var dedupKeys = new HashSet<(int FullTick, int Pos, int Size)>();
        var uniquePlayableScratch = new HashSet<(int Pos, int Size)>(8);

        foreach (var n in chart.Notes)
        {
            if (!SkyKeyCandidateTags.Contains(n.Tag)) continue;
            if (consumedRawNotes.Contains(n.LineNo)) continue;

            var target = GetSkyKeyTarget(n, timing);
            if (target is null) continue;
            var (t, cell, width) = target.Value;

            if (!CoordMapper.TryMapNote(cell, width, scaleMode, truncateAtTop, out int pos, out int size))
                continue;

            var targetPair = (pos, size);
            bool collides = false;
            uniquePlayableScratch.Clear();

            for (int dt = -AirBeatTol; dt <= AirBeatTol; dt++)
            {
                int qTick = t + dt;
                if (hostByTick.TryGetValue(qTick, out var hSet) && hSet.Contains(targetPair))
                {
                    collides = true;
                    break;
                }
                if (playableByTick.TryGetValue(qTick, out var pSet))
                {
                    if (pSet.Contains(targetPair))
                    {
                        collides = true;
                        break;
                    }
                    foreach (var p in pSet)
                    {
                        uniquePlayableScratch.Add(p);
                        if (uniquePlayableScratch.Count >= AirMaxHitNotes)
                        {
                            collides = true;
                            break;
                        }
                    }
                    if (collides) break;
                }
            }

            if (collides)
                continue;

            bool hasImmediateFollowingHit = false;
            for (int dt = AirBeatTol + 1; dt <= preTicks; dt++)
            {
                if (playableByTick.TryGetValue(t + dt, out var nextSet) && nextSet.Count > 0)
                {
                    hasImmediateFollowingHit = true;
                    break;
                }
            }
            if (hasImmediateFollowingHit)
                continue;

            var ts = timing.ToSatTimestamp(t);
            if (!dedupKeys.Add((ts.FullTick, pos, size)))
                continue;

            var chainNote = new SatNote
            {
                Kind = SatNoteKind.Chain,
                Timestamp = ts,
                Position = pos,
                Size = size,
                BonusType = SatBonusType.Normal
            };
            skyChains.Add((chainNote, t, cell, width));
        }
    }

    private static (int Tick, int Cell, int Width)? GetSkyKeyTarget(RawNote n, TimingMapper timing)
    {
        int t0 = timing.ToGlobalC2sTick(n.Measure, n.Offset);
        if (n.Tag == "AHD")
        {
            int? c = n.GetInt(0);
            int? w = n.GetInt(1);
            int? dur = n.GetInt(3);
            if (c is null || w is null || w <= 0) return null;
            return (t0 + Math.Max(0, dur ?? 0), c.Value, w.Value);
        }

        if (n.Tag == "ASD")
        {
            int? sc = n.GetInt(0);
            int? sw = n.GetInt(1);
            int? dur = n.GetInt(4);
            int? ec = n.GetInt(5);
            int? ew = n.GetInt(6);
            if (dur is > 0 && ec is not null && ew is > 0)
                return (t0 + dur.Value, ec.Value, ew.Value);
            if (sc is null || sw is null || sw <= 0) return null;
            return (t0, sc.Value, sw.Value);
        }

        if (n.Tag == "ALD" && (n.GetInt(2) ?? 0) <= 0)
            return null;

        int? cell = n.GetInt(0);
        int? width = n.GetInt(1);
        if (cell is null || width is null || width <= 0) return null;
        return (t0, cell.Value, width.Value);
    }

    private static void BuildTraces(
        C2sChart chart,
        TimingMapper timing,
        LaneScaleMode scaleMode,
        bool truncateAtTop,
        List<(SatNote Note, int StartTick, int Cell, int Width)> traces,
        ConvertReport report)
    {
        var aldSegs = new List<TraceSeg>();
        var ascAsdSegs = new List<TraceSeg>();
        var ahdSegs = new List<TraceSeg>();
        var slaSegs = new List<TraceSeg>();

        foreach (var n in chart.Notes)
        {
            if (n.Tag is "ALD" or "ASC" or "ASD")
            {
                int? sc = n.GetInt(0);
                int? sw = n.GetInt(1);
                int? dur = n.GetInt(4);
                int? ec = n.GetInt(5);
                int? ew = n.GetInt(6);
                if (sc is null || sw is null || dur is null || ec is null || ew is null || sw <= 0 || ew <= 0)
                    continue;
                int t0 = timing.ToGlobalC2sTick(n.Measure, n.Offset);
                var seg = new TraceSeg
                {
                    T0 = t0,
                    T1 = t0 + Math.Max(0, dur.Value),
                    Sc = sc.Value,
                    Sw = sw.Value,
                    Ec = ec.Value,
                    Ew = ew.Value,
                    RawColor = n.GetString(8),
                    Col2 = n.GetInt(2) ?? 0,
                    Tag = n.Tag
                };
                if (n.Tag == "ALD") aldSegs.Add(seg);
                else ascAsdSegs.Add(seg);
            }
            else if (n.Tag is "AHD" or "AHX")
            {
                int? c = n.GetInt(0);
                int? w = n.GetInt(1);
                int? dur = n.GetInt(3);
                if (c is null || w is null || dur is null || w <= 0)
                    continue;
                int t0 = timing.ToGlobalC2sTick(n.Measure, n.Offset);
                ahdSegs.Add(new TraceSeg
                {
                    T0 = t0,
                    T1 = t0 + Math.Max(0, dur.Value),
                    Sc = c.Value,
                    Sw = w.Value,
                    Ec = c.Value,
                    Ew = w.Value,
                    RawColor = n.GetString(4),
                    Col2 = 1,
                    Tag = n.Tag
                });
            }
            else if (n.Tag == "SLA")
            {
                int? c = n.GetInt(0);
                int? w = n.GetInt(1);
                int? dur = n.GetInt(2);
                if (c is null || w is null || dur is null || w <= 0)
                    continue;
                int t0 = timing.ToGlobalC2sTick(n.Measure, n.Offset);
                slaSegs.Add(new TraceSeg
                {
                    T0 = t0,
                    T1 = t0 + Math.Max(0, dur.Value),
                    Sc = c.Value,
                    Sw = w.Value,
                    Ec = c.Value,
                    Ew = w.Value,
                    RawColor = string.Empty,
                    Col2 = 1,
                    Tag = "SLA"
                });
            }
        }

        EmitChainedTraces(aldSegs, timing, scaleMode, truncateAtTop, ignoreColor: false, fixedColor: null, minSpanBeats: 0.0, judgedMinSpanBeats: AirMinBeatSpan, traces, report);
        EmitChainedTraces(ascAsdSegs, timing, scaleMode, truncateAtTop, ignoreColor: true, fixedColor: SatTraceColor.Green, minSpanBeats: AirMinBeatSpan, judgedMinSpanBeats: 0.0, traces, report);
        EmitChainedTraces(ahdSegs, timing, scaleMode, truncateAtTop, ignoreColor: true, fixedColor: SatTraceColor.Green, minSpanBeats: AirMinBeatSpan, judgedMinSpanBeats: 0.0, traces, report);
        EmitChainedTraces(slaSegs, timing, scaleMode, truncateAtTop, ignoreColor: true, fixedColor: SatTraceColor.Sky, minSpanBeats: AirMinBeatSpan, judgedMinSpanBeats: 0.0, traces, report);
    }

    private static void EmitChainedTraces(
        List<TraceSeg> segs,
        TimingMapper timing,
        LaneScaleMode scaleMode,
        bool truncateAtTop,
        bool ignoreColor,
        SatTraceColor? fixedColor,
        double minSpanBeats,
        double judgedMinSpanBeats,
        List<(SatNote Note, int StartTick, int Cell, int Width)> traces,
        ConvertReport report)
    {
        if (segs.Count == 0) return;

        var groups = new Dictionary<string, List<TraceSeg>>(StringComparer.Ordinal);
        foreach (var s in segs)
        {
            string key = ignoreColor ? string.Empty : s.RawColor.Trim().ToUpperInvariant();
            if (!groups.TryGetValue(key, out var gList))
            {
                gList = new List<TraceSeg>();
                groups[key] = gList;
            }
            gList.Add(s);
        }

        var chain = new List<TraceSeg>(16);

        foreach (var list in groups.Values)
        {
            list.Sort((a, b) =>
            {
                int c = a.T0.CompareTo(b.T0);
                if (c != 0) return c;
                c = a.T1.CompareTo(b.T1);
                if (c != 0) return c;
                c = a.Sc.CompareTo(b.Sc);
                return c != 0 ? c : a.Sw.CompareTo(b.Sw);
            });

            // O(N) start-key index with cursor per bucket
            var byStart = new Dictionary<(int T0, int Sc, int Sw), List<int>>(list.Count);
            var bucketCursor = new Dictionary<(int T0, int Sc, int Sw), int>(list.Count);
            for (int i = 0; i < list.Count; i++)
            {
                var k = (list[i].T0, list[i].Sc, list[i].Sw);
                if (!byStart.TryGetValue(k, out var indices))
                {
                    indices = new List<int>(2);
                    byStart[k] = indices;
                }
                indices.Add(i);
            }

            bool[] used = new bool[list.Count];

            for (int i = 0; i < list.Count; i++)
            {
                if (used[i]) continue;
                used[i] = true;
                chain.Clear();
                var cur = list[i];
                chain.Add(cur);

                while (true)
                {
                    var nextKey = (cur.T1, cur.Ec, cur.Ew);
                    if (!byStart.TryGetValue(nextKey, out var candidates))
                        break;

                    int cursor = bucketCursor.GetValueOrDefault(nextKey);
                    while (cursor < candidates.Count && used[candidates[cursor]])
                        cursor++;
                    bucketCursor[nextKey] = cursor;

                    if (cursor >= candidates.Count)
                        break;

                    int nextIdx = candidates[cursor];
                    bucketCursor[nextKey] = cursor + 1;
                    used[nextIdx] = true;
                    cur = list[nextIdx];
                    chain.Add(cur);
                }

                int totalTicks = chain[^1].T1 - chain[0].T0;
                if (totalTicks <= 0)
                {
                    report.ShortTraceFilteredCount++;
                    continue;
                }

                double spanBeats = timing.DurationTicksToBeats(totalTicks);
                bool hasCol2 = false;
                for (int k = 0; k < chain.Count; k++)
                {
                    if (chain[k].Col2 > 0) { hasCol2 = true; break; }
                }
                double limit = minSpanBeats > 0
                    ? minSpanBeats
                    : (hasCol2 ? judgedMinSpanBeats : 0.0);

                if (limit > 0 && spanBeats < limit - 1e-9)
                {
                    report.ShortTraceFilteredCount++;
                    continue;
                }

                var points = new List<SatPoint>(chain.Count + 1);
                bool valid = true;

                if (!CoordMapper.TryMapTraceCenter(chain[0].Sc, chain[0].Sw, scaleMode, truncateAtTop, out int p0Pos, out int p0Size))
                    valid = false;
                else
                    points.Add(new SatPoint(timing.ToSatTimestamp(chain[0].T0), p0Pos, p0Size, SatHoldPointRenderType.Visible));

                if (valid)
                {
                    for (int k = 0; k < chain.Count; k++)
                    {
                        var s = chain[k];
                        if (!CoordMapper.TryMapTraceCenter(s.Ec, s.Ew, scaleMode, truncateAtTop, out int epPos, out int epSize))
                        {
                            valid = false;
                            break;
                        }
                        var epTs = timing.ToSatTimestamp(s.T1);
                        if (epTs.FullTick <= points[^1].Timestamp.FullTick)
                        {
                            if (epPos != points[^1].Position)
                                epTs = SatTimestamp.FromFullTick(points[^1].Timestamp.FullTick + 1);
                            else
                                continue;
                        }
                        points.Add(new SatPoint(epTs, epPos, epSize, SatHoldPointRenderType.Visible));
                    }
                }

                if (!valid || points.Count < 2)
                    continue;

                var color = fixedColor ?? CoordMapper.MapTraceColor(chain[0].RawColor, chain[0].Tag);
                var traceNote = new SatNote
                {
                    Kind = SatNoteKind.Trace,
                    Timestamp = points[0].Timestamp,
                    Position = points[0].Position,
                    Size = points[0].Size,
                    TraceColor = color,
                    TraceVisible = true
                };
                traceNote.Points.AddRange(points);
                traces.Add((traceNote, chain[0].T0, chain[0].Sc, chain[0].Sw));
            }
        }
    }
}
