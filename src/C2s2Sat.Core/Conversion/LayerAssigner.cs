using C2s2Sat.Core.Models;

namespace C2s2Sat.Core.Conversion;

public static class LayerAssigner
{
    private sealed record ChannelFallbackMeta(int Channel, int SatStartTick, int SatEndTick, HashSet<int> StartC2sTicks);

    public static List<SatLayer> BuildLayers(
        C2sChart chart,
        TimingMapper timing,
        IReadOnlyList<(SatNote Note, int Tick, int Cell, int Width)> allNotes,
        bool restoreSpeeds)
    {
        var globalSpeeds = restoreSpeeds
            ? BuildChannelSpeedTimeline(chart, timing, channel: 0)
            : new List<SatSpeedEvent> { new(new SatTimestamp(0, 0), 1.0) };

        var mainLayer = new SatLayer { Name = "Main Layer" };
        mainLayer.Speeds.AddRange(globalSpeeds);

        var extraChannels = new List<int>();
        var seenChannels = new HashSet<int>();
        foreach (var s in chart.SpeedSpans)
        {
            if (s.Channel > 0 && seenChannels.Add(s.Channel))
                extraChannels.Add(s.Channel);
        }
        extraChannels.Sort();

        if (!restoreSpeeds || extraChannels.Count == 0)
        {
            mainLayer.Notes.Capacity = allNotes.Count;
            for (int i = 0; i < allNotes.Count; i++)
            {
                var note = allNotes[i].Note;
                note.AssignedChannel = 0;
                mainLayer.Notes.Add(note);
            }
            SortLayerContents(mainLayer);
            return new List<SatLayer> { mainLayer };
        }

        var channelLayers = new Dictionary<int, SatLayer>(extraChannels.Count);
        foreach (int ch in extraChannels)
        {
            var chSpeeds = BuildChannelSpeedTimeline(chart, timing, ch);
            var merged = ComposeSpeedTimelines(globalSpeeds, chSpeeds);
            var layer = new SatLayer { Name = $"Channel {ch}" };
            layer.Speeds.AddRange(merged);
            channelLayers[ch] = layer;
        }

        int res = timing.SourceResolution;
        var slaByBucket = BuildSlaBucketIndex(chart, seenChannels, res);
        var fallbackMetas = BuildFallbackMetas(chart, timing, extraChannels);

        for (int i = 0; i < allNotes.Count; i++)
        {
            var (note, tick, cell, width) = allNotes[i];
            int matchedCh = MatchSlaChannel(slaByBucket, tick, cell, width, res);
            if (matchedCh == 0 && fallbackMetas.Count > 0)
                matchedCh = MatchFallbackChannel(fallbackMetas, tick, note);

            if (matchedCh > 0 && channelLayers.TryGetValue(matchedCh, out var chLayer))
            {
                note.AssignedChannel = matchedCh;
                chLayer.Notes.Add(note);
            }
            else
            {
                note.AssignedChannel = 0;
                mainLayer.Notes.Add(note);
            }
        }

        var result = new List<SatLayer>(1 + extraChannels.Count) { mainLayer };
        foreach (int ch in extraChannels)
        {
            var layer = channelLayers[ch];
            if (layer.Notes.Count > 0)
                result.Add(layer);
        }

        foreach (var layer in result)
            SortLayerContents(layer);

        return result;
    }

    private static Dictionary<int, List<SlaArea>>? BuildSlaBucketIndex(
        C2sChart chart,
        HashSet<int> slpChannels,
        int resolution)
    {
        if (chart.SlaAreas.Count == 0)
            return null;

        var buckets = new Dictionary<int, List<SlaArea>>();
        foreach (var (ch, boxes) in chart.SlaAreas)
        {
            if (ch <= 0 || !slpChannels.Contains(ch)) continue;
            for (int i = 0; i < boxes.Count; i++)
            {
                var box = boxes[i];
                int bStart = box.StartTick / resolution;
                int bEnd = box.EndTick / resolution;
                for (int b = bStart; b <= bEnd; b++)
                {
                    if (!buckets.TryGetValue(b, out var list))
                    {
                        list = new List<SlaArea>(4);
                        buckets[b] = list;
                    }
                    list.Add(box);
                }
            }
        }
        return buckets.Count == 0 ? null : buckets;
    }

    private static List<ChannelFallbackMeta> BuildFallbackMetas(
        C2sChart chart,
        TimingMapper timing,
        List<int> extraChannels)
    {
        var metas = new List<ChannelFallbackMeta>();
        foreach (int ch in extraChannels)
        {
            if (chart.SlaAreas.ContainsKey(ch)) continue;

            int lo = int.MaxValue;
            int hi = int.MinValue;
            var startTicks = new HashSet<int>();
            bool hasAny = false;

            foreach (var s in chart.SpeedSpans)
            {
                if (s.Channel != ch) continue;
                hasAny = true;
                int t0 = timing.ToGlobalC2sTick(s.StartMeasure, s.StartOffset);
                int t1 = t0 + s.DurationTicks;
                if (t0 < lo) lo = t0;
                if (t1 > hi) hi = t1;
                startTicks.Add(t0);
            }

            if (hasAny)
            {
                metas.Add(new ChannelFallbackMeta(
                    ch,
                    timing.ToSatTimestamp(lo).FullTick,
                    timing.ToSatTimestamp(hi).FullTick,
                    startTicks));
            }
        }
        return metas;
    }

    private static int MatchSlaChannel(
        Dictionary<int, List<SlaArea>>? slaByBucket,
        int tick,
        int cell,
        int width,
        int resolution)
    {
        if (slaByBucket is null) return 0;
        if (!slaByBucket.TryGetValue(tick / resolution, out var boxes))
            return 0;

        int bestCh = 0;
        int bestPrio = int.MaxValue;
        int bestWidthSpan = int.MaxValue;
        int bestTimeSpan = int.MaxValue;

        for (int i = 0; i < boxes.Count; i++)
        {
            var box = boxes[i];
            if (!(box.CellStart <= cell && cell + width <= box.CellEnd))
                continue;

            int prio;
            if ((box.StartTick <= tick && tick < box.EndTick) || (box.StartTick == box.EndTick && box.StartTick == tick))
                prio = 0;
            else if (tick == box.EndTick && box.EndTick > box.StartTick)
                prio = 1;
            else
                continue;

            int wSpan = box.CellEnd - box.CellStart;
            int tSpan = box.EndTick - box.StartTick;
            if (prio < bestPrio ||
                (prio == bestPrio && (wSpan < bestWidthSpan ||
                (wSpan == bestWidthSpan && (tSpan < bestTimeSpan ||
                (tSpan == bestTimeSpan && box.Channel < bestCh))))))
            {
                bestPrio = prio;
                bestWidthSpan = wSpan;
                bestTimeSpan = tSpan;
                bestCh = box.Channel;
            }
        }

        return bestCh;
    }

    private static int MatchFallbackChannel(
        List<ChannelFallbackMeta> metas,
        int startTick,
        SatNote note)
    {
        for (int i = 0; i < metas.Count; i++)
        {
            var meta = metas[i];
            if (note.Kind == SatNoteKind.Hold && note.Points.Count >= 2)
            {
                if (Math.Abs(note.Timestamp.FullTick - meta.SatStartTick) <= 10 &&
                    Math.Abs(note.Points[^1].Timestamp.FullTick - meta.SatEndTick) <= 10)
                    return meta.Channel;
            }
            else if (meta.StartC2sTicks.Contains(startTick))
            {
                return meta.Channel;
            }
        }
        return 0;
    }

    public static List<SatSpeedEvent> BuildChannelSpeedTimeline(
        C2sChart chart,
        TimingMapper timing,
        int channel)
    {
        var rawSpans = new List<(int Index, int StartTick, int EndTick, double Mult)>();
        for (int i = 0; i < chart.SpeedSpans.Count; i++)
        {
            var s = chart.SpeedSpans[i];
            if (s.Channel != channel) continue;
            int t0 = timing.ToGlobalC2sTick(s.StartMeasure, s.StartOffset);
            int t1 = t0 + Math.Max(0, s.DurationTicks);
            rawSpans.Add((i, t0, t1, Math.Round(s.Multiplier, 6)));
        }

        if (rawSpans.Count == 0)
        {
            return channel == 0
                ? new List<SatSpeedEvent> { new(new SatTimestamp(0, 0), 1.0) }
                : new List<SatSpeedEvent>();
        }

        var timeline = new Dictionary<int, double>();
        var posSpans = new List<(int Index, int StartTick, int EndTick, double Mult)>(rawSpans.Count);
        for (int i = 0; i < rawSpans.Count; i++)
        {
            var s = rawSpans[i];
            if (s.EndTick > s.StartTick)
            {
                posSpans.Add(s);
            }
            else
            {
                if (!timeline.TryGetValue(s.StartTick, out double old) || Math.Abs(s.Mult) >= Math.Abs(old))
                    timeline[s.StartTick] = s.Mult;
            }
        }

        if (posSpans.Count > 0)
        {
            posSpans.Sort((a, b) => a.StartTick.CompareTo(b.StartTick));
            var boundSet = new SortedSet<int>();
            for (int i = 0; i < posSpans.Count; i++)
            {
                boundSet.Add(posSpans[i].StartTick);
                boundSet.Add(posSpans[i].EndTick);
            }

            var active = new List<(int Index, int StartTick, int EndTick, double Mult)>();
            int addCursor = 0;
            double prevVal = 1.0;
            bool isFirst = true;

            foreach (int tCur in boundSet)
            {
                for (int j = active.Count - 1; j >= 0; j--)
                {
                    if (active[j].EndTick <= tCur)
                        active.RemoveAt(j);
                }
                while (addCursor < posSpans.Count && posSpans[addCursor].StartTick <= tCur)
                {
                    if (posSpans[addCursor].EndTick > tCur)
                        active.Add(posSpans[addCursor]);
                    addCursor++;
                }

                double val = 1.0;
                if (active.Count > 0)
                {
                    var best = active[0];
                    for (int j = 1; j < active.Count; j++)
                    {
                        var cand = active[j];
                        if (cand.StartTick > best.StartTick ||
                            (cand.StartTick == best.StartTick &&
                             (Math.Abs(cand.Mult) > Math.Abs(best.Mult) ||
                              (Math.Abs(cand.Mult) == Math.Abs(best.Mult) && cand.Index > best.Index))))
                        {
                            best = cand;
                        }
                    }
                    val = best.Mult;
                }

                if (Math.Abs(val - prevVal) > 1e-9 || (isFirst && tCur == 0 && Math.Abs(val - 1.0) > 1e-9))
                {
                    if (!timeline.TryGetValue(tCur, out double old) || Math.Abs(val) >= Math.Abs(old))
                        timeline[tCur] = val;
                    prevVal = val;
                }
                isFirst = false;
            }
        }

        if (!timeline.ContainsKey(0))
            timeline[0] = 1.0;

        var result = new List<SatSpeedEvent>(timeline.Count);
        foreach (var kv in timeline.OrderBy(kv => kv.Key))
            result.Add(new SatSpeedEvent(timing.ToSatTimestamp(kv.Key), kv.Value));
        return result;
    }

    private static List<SatSpeedEvent> ComposeSpeedTimelines(
        List<SatSpeedEvent> globalSpeeds,
        List<SatSpeedEvent> channelSpeeds)
    {
        var table = new Dictionary<int, double>(globalSpeeds.Count + channelSpeeds.Count);
        foreach (var g in globalSpeeds)
            table[g.Timestamp.FullTick] = g.Speed;
        foreach (var c in channelSpeeds)
            table[c.Timestamp.FullTick] = c.Speed;
        if (!table.ContainsKey(0))
            table[0] = 1.0;

        var result = new List<SatSpeedEvent>(table.Count);
        foreach (var kv in table.OrderBy(kv => kv.Key))
            result.Add(new SatSpeedEvent(SatTimestamp.FromFullTick(kv.Key), kv.Value));
        return result;
    }

    private static void SortLayerContents(SatLayer layer)
    {
        layer.Speeds.Sort((a, b) => a.Timestamp.CompareTo(b.Timestamp));
        layer.Notes.Sort((a, b) =>
        {
            int c = a.Timestamp.CompareTo(b.Timestamp);
            if (c != 0) return c;
            c = a.Kind.CompareTo(b.Kind);
            if (c != 0) return c;
            return a.Position.CompareTo(b.Position);
        });
    }
}
