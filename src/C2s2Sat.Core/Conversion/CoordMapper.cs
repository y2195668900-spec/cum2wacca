using C2s2Sat.Core.Models;

namespace C2s2Sat.Core.Conversion;

public static class CoordMapper
{
    public const int WaccaTotalLanes = 60;
    public const int LowerHalfStartPos = 29;
    public const int SixtyLaneStartPos = 13;
    public const int UpperSeamPos = 15;
    public const int UnwrappedMinPos = UpperSeamPos;                 // 15 (12 o'clock)
    public const int UnwrappedMaxPos = UpperSeamPos + WaccaTotalLanes; // 75 (12 o'clock)

    public static int WrapPos(int rawPos) =>
        ((rawPos % WaccaTotalLanes) + WaccaTotalLanes) % WaccaTotalLanes;

    public static bool TryMapNote(int cell, int width, out int pos, out int size) =>
        TryMapNote(cell, width, sixtyLaneMode: false, out pos, out size);

    public static bool TryMapNote(int cell, int width, bool sixtyLaneMode, out int pos, out int size)
    {
        if (sixtyLaneMode)
        {
            if (width <= 0)
            {
                pos = 0;
                size = 0;
                return false;
            }

            int rawStart60 = SixtyLaneStartPos + cell * 4;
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
        TryMapTraceCenter(cell, width, sixtyLaneMode: false, out pos, out size);

    public static bool TryMapTraceCenter(int cell, int width, bool sixtyLaneMode, out int pos, out int size)
    {
        size = 2;
        if (width <= 0)
        {
            pos = 0;
            return false;
        }

        if (sixtyLaneMode)
        {
            if (cell < 0 || cell >= 16)
            {
                pos = 0;
                return false;
            }

            int rawStart60 = SixtyLaneStartPos + cell * 4 + width * 2 - 1;
            pos = WrapPos(rawStart60);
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
