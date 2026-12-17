using C2s2Sat.Core.Models;

namespace C2s2Sat.Core.Conversion;

public sealed class TimingMapper
{
    public int SourceResolution { get; }
    public double TicksPerBeatSource => SourceResolution / 4.0;

    public TimingMapper(int sourceResolution)
    {
        SourceResolution = sourceResolution > 0 ? sourceResolution : 384;
    }

    public int ToGlobalC2sTick(int measure, int offset) =>
        measure * SourceResolution + offset;

    public SatTimestamp ToSatTimestamp(int globalC2sTick)
    {
        if (globalC2sTick <= 0)
            return new SatTimestamp(0, 0);

        int measure = globalC2sTick / SourceResolution;
        int remOffset = globalC2sTick % SourceResolution;
        int satTick = (int)Math.Round(remOffset * (SatTimestamp.TicksPerMeasure / (double)SourceResolution));
        if (satTick >= SatTimestamp.TicksPerMeasure)
        {
            measure += satTick / SatTimestamp.TicksPerMeasure;
            satTick %= SatTimestamp.TicksPerMeasure;
        }
        return new SatTimestamp(measure, satTick);
    }

    public SatTimestamp ToSatTimestamp(int measure, int offset) =>
        ToSatTimestamp(ToGlobalC2sTick(measure, offset));

    public double DurationTicksToBeats(int durationTicks) =>
        durationTicks / TicksPerBeatSource;
}
