using C2s2Sat.Core.Models;

namespace C2s2Sat.Core.Conversion;

public static class CoordMapper
{
    public const int WaccaTotalLanes = 60;
    public const int LowerHalfStartPos = 29;
    public const int ThreeXStartPos = 21;
    public const int SixtyLaneStartPos = 13;
    public const int UpperSeamPos = 15;
    public const int UnwrappedMinPos = UpperSeamPos;                 // 15 (12 o'clock)
    public const int UnwrappedMaxPos = UpperSeamPos + WaccaTotalLanes; // 75 (12 o'clock)

    public static int WrapPos(int rawPos) =>
        ((rawPos % WaccaTotalLanes) + WaccaTotalLanes) % WaccaTotalLanes;

    public static bool TryMapNote(int cell, int width, out int pos, out int size) =>
        TryMapNote(cell, width, LaneScaleMode.Scale2x32Lane, truncateAtTopSeam: false, out pos, out size);

    public static bool TryMapNote(int cell, int width, bool sixtyLaneMode, out int pos, out int size) =>
        TryMapNote(
            cell,
            width,
            sixtyLaneMode ? LaneScaleMode.Scale4x60Lane : LaneScaleMode.Scale2x32Lane,
            truncateAtTopSeam: false,
            out pos,
            out size);

    public static bool TryMapNote(
        int cell,
        int width,
        LaneScaleMode scaleMode,
        bool truncateAtTopSeam,
        out int pos,
        out int size)
    {
        if (width <= 0)
        {
            pos = 0;
            size = 0;
            return false;
        }

        if (scaleMode == LaneScaleMode.Scale4x60Lane)
        {
            int rawStart60 = SixtyLaneStartPos + cell * 4;
            int rawEnd60 = rawStart60 + width * 4;

            if (truncateAtTopSeam)
            {
                int clampedStart = Math.Max(UnwrappedMinPos, rawStart60);
                int clampedEnd = Math.Min(UnwrappedMaxPos, rawEnd60);
                int clampedSize = clampedEnd - clampedStart;
                if (clampedSize <= 0)
                {
                    pos = 0;
                    size = 0;
                    return false;
                }

                pos = WrapPos(clampedStart);
                size = Math.Min(WaccaTotalLanes, clampedSize);
                return true;
            }

            if (rawStart60 < SixtyLaneStartPos || rawStart60 >= SixtyLaneStartPos + 16 * 4)
            {
                pos = 0;
                size = 0;
                return false;
            }

            size = Math.Min(WaccaTotalLanes, width * 4);
            pos = WrapPos(rawStart60);
            return true;
        }

        if (scaleMode == LaneScaleMode.Scale3x48Lane)
        {
            size = width * 3;
            int rawStart3 = ThreeXStartPos + cell * 3;
            int rawEnd3 = rawStart3 + size;

            if (size < 1 || size > WaccaTotalLanes || rawStart3 < UnwrappedMinPos || rawEnd3 > UnwrappedMaxPos)
            {
                pos = 0;
                return false;
            }

            pos = WrapPos(rawStart3);
            return true;
        }

        size = width * 2;
        int rawStart = LowerHalfStartPos + cell * 2;
        int rawEnd = rawStart + size;

        if (size < 1 || size > WaccaTotalLanes || rawStart < UnwrappedMinPos || rawEnd > UnwrappedMaxPos)
        {
            pos = 0;
            return false;
        }

        pos = WrapPos(rawStart);
        return true;
    }

    public static bool TryMapTraceCenter(int cell, int width, out int pos, out int size) =>
        TryMapTraceCenter(cell, width, LaneScaleMode.Scale2x32Lane, truncateAtTopSeam: false, out pos, out size);

    public static bool TryMapTraceCenter(int cell, int width, bool sixtyLaneMode, out int pos, out int size) =>
        TryMapTraceCenter(
            cell,
            width,
            sixtyLaneMode ? LaneScaleMode.Scale4x60Lane : LaneScaleMode.Scale2x32Lane,
            truncateAtTopSeam: false,
            out pos,
            out size);

    public static bool TryMapTraceCenter(
        int cell,
        int width,
        LaneScaleMode scaleMode,
        bool truncateAtTopSeam,
        out int pos,
        out int size)
    {
        size = 2;
        if (width <= 0)
        {
            pos = 0;
            return false;
        }

        if (scaleMode == LaneScaleMode.Scale4x60Lane)
        {
            if (truncateAtTopSeam)
            {
                int rawStart60 = SixtyLaneStartPos + cell * 4;
                int rawEnd60 = rawStart60 + width * 4;
                int clampedStart = Math.Max(UnwrappedMinPos, rawStart60);
                int clampedEnd = Math.Min(UnwrappedMaxPos, rawEnd60);
                int clampedSize = clampedEnd - clampedStart;
                if (clampedSize <= 0)
                {
                    pos = 0;
                    return false;
                }

                int rawTraceStart = clampedSize <= 2 ? clampedStart : clampedStart + (clampedSize - 2) / 2;
                pos = WrapPos(rawTraceStart);
                return true;
            }

            if (cell < 0 || cell >= 16)
            {
                pos = 0;
                return false;
            }

            int rawCenter60 = SixtyLaneStartPos + cell * 4 + width * 2 - 1;
            pos = WrapPos(rawCenter60);
            return true;
        }

        if (scaleMode == LaneScaleMode.Scale3x48Lane)
        {
            int rawStart3 = ThreeXStartPos + cell * 3 + (width * 3 - 2) / 2;
            int rawEnd3 = rawStart3 + size;

            if (rawStart3 < UnwrappedMinPos || rawEnd3 > UnwrappedMaxPos)
            {
                pos = 0;
                return false;
            }

            pos = WrapPos(rawStart3);
            return true;
        }

        // Exact center of [29 + 2*cell, 29 + 2*cell + 2*width) is 29 + 2*cell + width; +/- 1 gives size=2.
        int rawStart = LowerHalfStartPos + cell * 2 + width - 1;
        int rawEnd = rawStart + size;

        if (rawStart < UnwrappedMinPos || rawEnd > UnwrappedMaxPos)
        {
            pos = 0;
            return false;
        }

        pos = WrapPos(rawStart);
        return true;
    }

    public static SatTraceColor MapTraceColor(string? rawColor, string sourceTag)
    {
        string c = (rawColor ?? string.Empty).Trim().ToUpperInvariant();
        return c switch
        {
            "RED" => SatTraceColor.Red,
            "PNK" or "PINK" => SatTraceColor.Pink,
            "ORN" or "ORANGE" => SatTraceColor.Orange,
            "YEL" or "YELLOW" => SatTraceColor.Yellow,
            "GRN" or "GREEN" => SatTraceColor.Green,
            "AQA" or "CYN" or "CYAN" or "SKY" => SatTraceColor.Sky,
            "BLU" or "BLUE" => SatTraceColor.Blue,
            "PPL" or "VIO" or "VIOLET" => SatTraceColor.Violet,
            "BLK" or "BLACK" => SatTraceColor.Black,
            "WHT" or "WHITE" or "GRY" or "NON" => SatTraceColor.White,
            "LIME" => SatTraceColor.Lime,
            _ => sourceTag switch
            {
                "ALD" => SatTraceColor.Violet,
                "SLA" => SatTraceColor.Sky,
                _ => SatTraceColor.Green
            }
        };
    }
}
