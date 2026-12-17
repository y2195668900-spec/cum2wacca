using System.Globalization;
using System.Text;
using C2s2Sat.Core.Models;

namespace C2s2Sat.Core.Serialization;

public static class SatV3Writer
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    public static void WriteToFile(string path, SatChart chart)
    {
        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 65536, FileOptions.SequentialScan);
        using var sw = new StreamWriter(fs, Utf8NoBom, 65536);
        WriteTo(sw, chart);
    }

    public static string WriteToString(SatChart chart)
    {
        int estimatedLines = 48 + chart.Tempos.Count + chart.Metres.Count + chart.LaneToggles.Count;
        foreach (var layer in chart.Layers)
        {
            estimatedLines += 4 + layer.Speeds.Count;
            foreach (var n in layer.Notes)
                estimatedLines += n.Points.Count > 1 ? n.Points.Count : 1;
        }

        var sb = new StringBuilder(Math.Max(128 * 1024, estimatedLines * 44));
        using var sw = new StringWriter(sb, CultureInfo.InvariantCulture);
        WriteTo(sw, chart);
        return sb.ToString();
    }

    public static void WriteTo(TextWriter writer, SatChart chart)
    {
        var inv = CultureInfo.InvariantCulture;

        writer.WriteLine("# Generated with C2s2Sat");
        writer.WriteLine("@SAT_VERSION    3");
        writer.WriteLine();

        writer.Write("@ID             "); writer.WriteLine(chart.Id);
        writer.Write("@TITLE          "); writer.WriteLine(chart.Title);
        writer.Write("@READING        "); writer.WriteLine(chart.Reading);
        writer.Write("@ARTIST         "); writer.WriteLine(chart.Artist);
        writer.Write("@BPM_MESSAGE    "); writer.WriteLine(chart.BpmMessage);
        writer.WriteLine();

        writer.Write("@REVISION       "); writer.WriteLine(chart.Revision);
        writer.Write("@NOTES_DESIGNER "); writer.WriteLine(chart.NotesDesigner);
        writer.Write("@DIFFICULTY     "); writer.WriteLine(chart.Difficulty);
        writer.Write("@LEVEL          "); writer.WriteLine(chart.Level);
        writer.Write("@CLEAR          "); writer.WriteLine(chart.ClearThreshold.ToString("0.00", inv));
        writer.WriteLine();

        writer.Write("@PREVIEW_BEGIN  "); writer.Write(chart.PreviewBegin.Measure); writer.Write("   "); writer.WriteLine(chart.PreviewBegin.Tick);
        writer.Write("@PREVIEW_END    "); writer.Write(chart.PreviewEnd.Measure); writer.Write("   "); writer.WriteLine(chart.PreviewEnd.Tick);
        writer.Write("@BACKGROUND     "); writer.WriteLine(chart.Background);
        writer.WriteLine();

        writer.WriteLine("@JACKET         ");
        writer.WriteLine("@AUDIO          ");
        writer.WriteLine("@VIDEO          ");
        writer.Write("@AUDIO_OFFSET   "); writer.WriteLine(chart.AudioOffset.ToString("0.000000", inv));
        writer.Write("@VIDEO_OFFSET   "); writer.WriteLine(chart.VideoOffset.ToString("0.000000", inv));
        writer.WriteLine();

        writer.Write("@END            "); writer.Write(chart.End.Measure); writer.Write(' '); writer.WriteLine(chart.End.Tick);
        writer.WriteLine();

        writer.WriteLine("@TUTORIAL       FALSE");
        writer.WriteLine("@AUTO_READING   FALSE");
        writer.WriteLine("@AUTO_BPM_MSG   FALSE");
        writer.WriteLine("@AUTO_CLEAR     TRUE");
        writer.WriteLine("@AUTO_END       TRUE");
        writer.WriteLine();

        writer.WriteLine("@BOOKMARKS");
        writer.WriteLine();

        writer.WriteLine("@EVENTS");
        Span<char> numBuf = stackalloc char[32];
        for (int i = 0; i < chart.Tempos.Count; i++)
        {
            var t = chart.Tempos[i];
            writer.Write("TEMPO     ");
            WriteIntPaddedRight(writer, t.Timestamp.Measure, 4, numBuf);
            writer.Write(' ');
            WriteIntPaddedRight(writer, t.Timestamp.Tick, 5, numBuf);
            writer.Write(' ');
            WriteDouble6(writer, t.Tempo, numBuf);
            writer.WriteLine();
        }
        for (int i = 0; i < chart.Metres.Count; i++)
        {
            var m = chart.Metres[i];
            writer.Write("METRE     ");
            WriteIntPaddedRight(writer, m.Timestamp.Measure, 4, numBuf);
            writer.Write(' ');
            WriteIntPaddedRight(writer, m.Timestamp.Tick, 5, numBuf);
            writer.Write(' ');
            WriteIntPaddedLeft(writer, m.Upper, 3, numBuf);
            writer.Write(' ');
            WriteIntPaddedLeft(writer, m.Lower, 6, numBuf);
            writer.WriteLine();
        }
        writer.WriteLine();

        writer.WriteLine("@LANE");
        for (int i = 0; i < chart.LaneToggles.Count; i++)
        {
            var lane = chart.LaneToggles[i];
            writer.Write("SHOW  ");
            writer.Write(lane.Direction);
            writer.Write("   ");
            WriteIntPaddedRight(writer, lane.Timestamp.Measure, 4, numBuf);
            writer.Write(' ');
            WriteIntPaddedRight(writer, lane.Timestamp.Tick, 4, numBuf);
            writer.Write(' ');
            WriteIntPaddedRight(writer, lane.Position, 4, numBuf);
            writer.Write(' ');
            WriteIntPaddedRight(writer, lane.Size, 4, numBuf);
            writer.WriteLine();
        }

        for (int li = 0; li < chart.Layers.Count; li++)
        {
            var layer = chart.Layers[li];
            writer.WriteLine();
            writer.Write("@LAYER ");
            writer.WriteLine(layer.Name);

            for (int i = 0; i < layer.Speeds.Count; i++)
            {
                var sp = layer.Speeds[i];
                writer.Write("SPEED     ");
                WriteIntPaddedRight(writer, sp.Timestamp.Measure, 4, numBuf);
                writer.Write(' ');
                WriteIntPaddedRight(writer, sp.Timestamp.Tick, 7, numBuf);
                writer.Write(' ');
                WriteDouble6(writer, sp.Speed, numBuf);
                writer.WriteLine();
            }

            if (layer.Speeds.Count > 0 && layer.Notes.Count > 0)
                writer.WriteLine();

            for (int i = 0; i < layer.Notes.Count; i++)
                WriteNote(writer, layer.Notes[i], numBuf);
        }
    }

    private static void WriteNote(TextWriter writer, SatNote note, Span<char> numBuf)
    {
        if (note.Kind == SatNoteKind.Trace)
        {
            string color = TraceColorName(note.TraceColor);
            string vis = note.TraceVisible ? "V" : "H";
            var p0 = note.Points.Count > 0
                ? note.Points[0]
                : new SatPoint(note.Timestamp, note.Position, note.Size);
            writer.Write("TRACE ");
            writer.Write(color);
            writer.Write(' ');
            writer.Write(vis);
            writer.Write(' ');
            WriteMeasureTickPosSize(writer, p0.Timestamp.Measure, p0.Timestamp.Tick, p0.Position, p0.Size, numBuf);

            for (int i = 1; i < note.Points.Count; i++)
            {
                var pt = note.Points[i];
                writer.Write(pt.RenderType == SatHoldPointRenderType.Hidden ? "|     H _ " : "|     V _ ");
                WriteMeasureTickPosSize(writer, pt.Timestamp.Measure, pt.Timestamp.Tick, pt.Position, pt.Size, numBuf);
            }
            return;
        }

        string bonus = BonusCode(note.BonusType);
        string judge = JudgeCode(note.JudgementType);

        if (note.Kind == SatNoteKind.Hold)
        {
            var p0 = note.Points.Count > 0
                ? note.Points[0]
                : new SatPoint(note.Timestamp, note.Position, note.Size);
            writer.Write("HOLD  ");
            writer.Write(bonus);
            writer.Write(' ');
            writer.Write(judge);
            writer.Write(' ');
            WriteMeasureTickPosSize(writer, p0.Timestamp.Measure, p0.Timestamp.Tick, p0.Position, p0.Size, numBuf);

            for (int i = 1; i < note.Points.Count; i++)
            {
                var pt = note.Points[i];
                writer.Write(pt.RenderType == SatHoldPointRenderType.Hidden ? "|     H _ " : "|     V _ ");
                WriteMeasureTickPosSize(writer, pt.Timestamp.Measure, pt.Timestamp.Tick, pt.Position, pt.Size, numBuf);
            }
            return;
        }

        string tag = note.Kind switch
        {
            SatNoteKind.Touch => "TOUCH ",
            SatNoteKind.Chain => "CHAIN ",
            SatNoteKind.SnapForward => "SNFWD ",
            SatNoteKind.SnapBackward => "SNBWD ",
            SatNoteKind.Damage => "DAMAGE ",
            _ => throw new ArgumentOutOfRangeException(nameof(note.Kind), note.Kind, null)
        };

        writer.Write(tag);
        writer.Write(bonus);
        writer.Write(' ');
        writer.Write(judge);
        writer.Write(' ');
        WriteMeasureTickPosSize(writer, note.Timestamp.Measure, note.Timestamp.Tick, note.Position, note.Size, numBuf);
    }

    private static void WriteMeasureTickPosSize(
        TextWriter writer,
        int measure,
        int tick,
        int pos,
        int size,
        Span<char> numBuf)
    {
        WriteIntPaddedRight(writer, measure, 4, numBuf);
        writer.Write(' ');
        WriteIntPaddedRight(writer, tick, 4, numBuf);
        writer.Write(' ');
        WriteIntPaddedRight(writer, pos, 4, numBuf);
        writer.Write(' ');
        WriteIntPaddedRight(writer, size, 4, numBuf);
        writer.WriteLine();
    }

    private static void WriteIntPaddedRight(TextWriter writer, int value, int width, Span<char> buf)
    {
        value.TryFormat(buf, out int len, provider: CultureInfo.InvariantCulture);
        writer.Write(buf[..len]);
        for (int i = len; i < width; i++)
            writer.Write(' ');
    }

    private static void WriteIntPaddedLeft(TextWriter writer, int value, int width, Span<char> buf)
    {
        value.TryFormat(buf, out int len, provider: CultureInfo.InvariantCulture);
        for (int i = len; i < width; i++)
            writer.Write(' ');
        writer.Write(buf[..len]);
    }

    private static void WriteDouble6(TextWriter writer, double value, Span<char> buf)
    {
        value.TryFormat(buf, out int len, "0.000000", CultureInfo.InvariantCulture);
        writer.Write(buf[..len]);
    }

    private static string TraceColorName(SatTraceColor color) => color switch
    {
        SatTraceColor.White => "WHITE",
        SatTraceColor.Black => "BLACK",
        SatTraceColor.Green => "GREEN",
        SatTraceColor.Red => "RED",
        SatTraceColor.Sky => "SKY",
        SatTraceColor.Orange => "ORANGE",
        SatTraceColor.Yellow => "YELLOW",
        SatTraceColor.Violet => "VIOLET",
        SatTraceColor.Lime => "LIME",
        SatTraceColor.Blue => "BLUE",
        SatTraceColor.Pink => "PINK",
        _ => "WHITE"
    };

    private static string BonusCode(SatBonusType b) => b switch
    {
        SatBonusType.Bonus => "B",
        SatBonusType.R => "R",
        _ => "_"
    };

    private static string JudgeCode(SatJudgementType j) => j switch
    {
        SatJudgementType.Fake => "F",
        SatJudgementType.Autoplay => "A",
        _ => "_"
    };
}
