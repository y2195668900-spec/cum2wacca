using C2s2Sat.Core.Models;

namespace C2s2Sat.Core.Conversion;

public sealed record HoldTailInfo(int EndTick, int Cell, int Width, string SourceTag);

public sealed record SlideAssemblyResult(
    List<(SatNote Note, int StartTick, int Cell, int Width)> HoldNotes,
    List<(SatNote Note, int Tick, int Cell, int Width)> DegenerateNotes,
    List<(SatNote Note, int Tick, int Cell, int Width)> SlideNodeChains,
    List<HoldTailInfo> Tails);

public static class SlideAssembler
{
    private static readonly HashSet<string> SlideDTagSet = new(StringComparer.Ordinal) { "SLD", "SXD" };
    private static readonly HashSet<string> ExHoldTagSet = new(StringComparer.Ordinal) { "HXD", "SXD", "SXC" };

    private sealed class SlideSeg
    {
        public required int StartTick { get; init; }
        public required int EndTick { get; init; }
        public required int Cell { get; init; }
        public required int Width { get; init; }
        public required int EndCell { get; init; }
        public required int EndWidth { get; init; }
        public required string Tag { get; init; }
        public bool IsEx => ExHoldTagSet.Contains(Tag);
        public bool IsDType => SlideDTagSet.Contains(Tag);
    }

    public static SlideAssemblyResult Assemble(
        C2sChart chart,
        TimingMapper timing,
        IReadOnlyList<(int Tick, int Cell, int Width)> chrPositions,
        LaneScaleMode scaleMode,
        bool truncateAtTopSeam,
        ConvertReport report)
    {
        var holdNotes = new List<(SatNote, int, int, int)>();
        var degenerateNotes = new List<(SatNote, int, int, int)>();
        var slideNodeChains = new List<(SatNote, int, int, int)>();
        var tails = new List<HoldTailInfo>();

        var chrByTick = new Dictionary<int, List<(int Cell, int Width)>>(chrPositions.Count);
        foreach (var (t, c, w) in chrPositions)
        {
            if (!chrByTick.TryGetValue(t, out var list))
            {
                list = new List<(int, int)>(2);
                chrByTick[t] = list;
            }
            list.Add((c, w));
        }

        bool HasStackedChr(int startTick, int cell, int width)
        {
            for (int dt = -1; dt <= 1; dt++)
            {
                if (!chrByTick.TryGetValue(startTick + dt, out var list)) continue;
                for (int i = 0; i < list.Count; i++)
                {
                    var (cc, cw) = list[i];
                    if (cc < cell + width && cell < cc + cw)
                        return true;
                }
            }
            return false;
        }

        // 1) HLD / HXD -> 2-point HOLD
        foreach (var n in chart.Notes)
        {
            if (n.Tag is not ("HLD" or "HXD")) continue;
            int? cellOpt = n.GetInt(0);
            int? widthOpt = n.GetInt(1);
            int? durOpt = n.GetInt(2);
            if (cellOpt is null || widthOpt is null || durOpt is null || widthOpt <= 0)
            {
                report.Warnings.Add($"L{n.LineNo}: {n.Tag} malformed fields, skipped.");
                continue;
            }

            int cell = cellOpt.Value;
            int width = widthOpt.Value;
            int dur = Math.Max(0, durOpt.Value);
            int t0 = timing.ToGlobalC2sTick(n.Measure, n.Offset);
            int t1 = t0 + dur;

            if (!CoordMapper.TryMapNote(cell, width, scaleMode, truncateAtTopSeam, out int pos, out int size))
            {
                report.DiscardedOobOtherCount++;
                continue;
            }

            bool isR = ExHoldTagSet.Contains(n.Tag) || HasStackedChr(t0, cell, width);
            if (t1 <= t0)
            {
                var touch = new SatNote
                {
                    Kind = SatNoteKind.Touch,
                    Timestamp = timing.ToSatTimestamp(t0),
                    Position = pos,
                    Size = size,
                    BonusType = isR ? SatBonusType.R : SatBonusType.Normal
                };
                degenerateNotes.Add((touch, t0, cell, width));
                continue;
            }

            var satStart = timing.ToSatTimestamp(t0);
            var satEnd = timing.ToSatTimestamp(t1);
            var hold = new SatNote
            {
                Kind = SatNoteKind.Hold,
                Timestamp = satStart,
                Position = pos,
                Size = size,
                BonusType = isR ? SatBonusType.R : SatBonusType.Normal
            };
            hold.Points.Add(new SatPoint(satStart, pos, size, SatHoldPointRenderType.Visible));
            hold.Points.Add(new SatPoint(satEnd, pos, size, SatHoldPointRenderType.Visible));

            holdNotes.Add((hold, t0, cell, width));
            tails.Add(new HoldTailInfo(t1, cell, width, n.Tag));
        }

        // 2) SLD / SLC / SXD / SXC -> chained HOLD + CHAIN at every D-type (SLD/SXD) endpoint (incl. tail)
        var segs = new List<SlideSeg>();
        foreach (var n in chart.Notes)
        {
            if (n.Tag is not ("SLD" or "SLC" or "SXD" or "SXC")) continue;
            int? c0 = n.GetInt(0);
            int? w0 = n.GetInt(1);
            int? dur = n.GetInt(2);
            int? c1 = n.GetInt(3);
            int? w1 = n.GetInt(4);
            if (c0 is null || w0 is null || dur is null || c1 is null || w1 is null || w0 <= 0 || w1 <= 0)
            {
                report.Warnings.Add($"L{n.LineNo}: {n.Tag} malformed fields, skipped.");
                continue;
            }

            int t0 = timing.ToGlobalC2sTick(n.Measure, n.Offset);
            segs.Add(new SlideSeg
            {
                StartTick = t0,
                EndTick = t0 + Math.Max(0, dur.Value),
                Cell = c0.Value,
                Width = w0.Value,
                EndCell = c1.Value,
                EndWidth = w1.Value,
                Tag = n.Tag
            });
        }

        segs.Sort((a, b) =>
        {
            int c = a.StartTick.CompareTo(b.StartTick);
            if (c != 0) return c;
            c = a.Cell.CompareTo(b.Cell);
            return c != 0 ? c : a.Width.CompareTo(b.Width);
        });

        // O(N) open-chain lookup by (EndTick, EndCell, EndWidth)
        var chains = new List<List<SlideSeg>>();
        var openByEnd = new Dictionary<(int EndTick, int EndCell, int EndWidth), Queue<int>>();

        foreach (var seg in segs)
        {
            var startKey = (seg.StartTick, seg.Cell, seg.Width);
            int chainIdx;
            if (openByEnd.TryGetValue(startKey, out var queue) && queue.Count > 0)
            {
                chainIdx = queue.Dequeue();
                if (queue.Count == 0)
                    openByEnd.Remove(startKey);
                chains[chainIdx].Add(seg);
            }
            else
            {
                chainIdx = chains.Count;
                chains.Add(new List<SlideSeg> { seg });
            }

            var endKey = (seg.EndTick, seg.EndCell, seg.EndWidth);
            if (!openByEnd.TryGetValue(endKey, out var endQueue))
            {
                endQueue = new Queue<int>(2);
                openByEnd[endKey] = endQueue;
            }
            endQueue.Enqueue(chainIdx);
        }

        foreach (var chain in chains)
        {
            var first = chain[0];
            var last = chain[^1];
            bool isR = first.IsEx || HasStackedChr(first.StartTick, first.Cell, first.Width);

            var points = new List<SatPoint>(chain.Count + 1);
            bool valid = true;

            if (!CoordMapper.TryMapNote(first.Cell, first.Width, scaleMode, truncateAtTopSeam, out int headPos, out int headSize))
            {
                report.DiscardedOobOtherCount++;
                continue;
            }
            points.Add(new SatPoint(timing.ToSatTimestamp(first.StartTick), headPos, headSize, SatHoldPointRenderType.Visible));

            foreach (var seg in chain)
            {
                if (!CoordMapper.TryMapNote(seg.EndCell, seg.EndWidth, scaleMode, truncateAtTopSeam, out int endPos, out int endSize))
                {
                    valid = false;
                    break;
                }
                var endTs = timing.ToSatTimestamp(seg.EndTick);
                points.Add(new SatPoint(endTs, endPos, endSize, SatHoldPointRenderType.Visible));

                if (seg.IsDType && seg.EndTick > seg.StartTick)
                {
                    var chainNote = new SatNote
                    {
                        Kind = SatNoteKind.Chain,
                        Timestamp = endTs,
                        Position = endPos,
                        Size = endSize,
                        BonusType = SatBonusType.Normal
                    };
                    slideNodeChains.Add((chainNote, seg.EndTick, seg.EndCell, seg.EndWidth));
                }
            }

            if (!valid || points.Count < 2)
            {
                report.DiscardedOobOtherCount++;
                continue;
            }

            if (last.EndTick <= first.StartTick)
            {
                var touch = new SatNote
                {
                    Kind = SatNoteKind.Touch,
                    Timestamp = timing.ToSatTimestamp(first.StartTick),
                    Position = headPos,
                    Size = headSize,
                    BonusType = isR ? SatBonusType.R : SatBonusType.Normal
                };
                degenerateNotes.Add((touch, first.StartTick, first.Cell, first.Width));
                continue;
            }

            var hold = new SatNote
            {
                Kind = SatNoteKind.Hold,
                Timestamp = points[0].Timestamp,
                Position = headPos,
                Size = headSize,
                BonusType = isR ? SatBonusType.R : SatBonusType.Normal
            };
            hold.Points.AddRange(points);

            holdNotes.Add((hold, first.StartTick, first.Cell, first.Width));
            tails.Add(new HoldTailInfo(last.EndTick, last.EndCell, last.EndWidth, last.Tag));
        }

        return new SlideAssemblyResult(holdNotes, degenerateNotes, slideNodeChains, tails);
    }
}
