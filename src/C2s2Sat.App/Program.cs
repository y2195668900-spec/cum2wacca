using System.Globalization;
using System.Runtime.InteropServices;
using C2s2Sat.Core.Conversion;
using C2s2Sat.Core.Models;
using C2s2Sat.Core.Serialization;

namespace C2s2Sat.App;

internal static class Program
{
    [DllImport("kernel32.dll")]
    private static extern bool AttachConsole(int dwProcessId);

    private const int AttachParentProcess = -1;

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length > 0)
        {
            AttachConsole(AttachParentProcess);
            return RunCli(args);
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
        return 0;
    }

    private static int RunCli(string[] args)
    {
        string? inputPath = null;
        string? outputPath = null;
        var options = new ConvertOptions();

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            switch (arg)
            {
                case "-h":
                case "--help":
                    PrintHelp();
                    return 0;
                case "-o":
                case "--output":
                    if (i + 1 >= args.Length) { Console.Error.WriteLine("Missing path after -o/--output."); return 1; }
                    outputPath = args[++i];
                    break;
                case "--difficulty":
                    if (i + 1 >= args.Length) { Console.Error.WriteLine("Missing value after --difficulty."); return 1; }
                    options.Difficulty = args[++i];
                    break;
                case "--title":
                    if (i + 1 >= args.Length) { Console.Error.WriteLine("Missing value after --title."); return 1; }
                    options.TitleOverride = args[++i];
                    break;
                case "--designer":
                    if (i + 1 >= args.Length) { Console.Error.WriteLine("Missing value after --designer."); return 1; }
                    options.NotesDesignerOverride = args[++i];
                    break;
                case "--level":
                    if (i + 1 >= args.Length) { Console.Error.WriteLine("Missing value after --level."); return 1; }
                    options.LevelOverride = args[++i];
                    break;
                case "--offset":
                    if (i + 1 >= args.Length || !double.TryParse(args[++i], NumberStyles.Float, CultureInfo.InvariantCulture, out double off))
                    {
                        Console.Error.WriteLine("Invalid number after --offset.");
                        return 1;
                    }
                    options.AudioOffset = off;
                    break;
                case "--no-trace":
                    options.IncludeTrace = false;
                    break;
                case "--no-damage":
                    options.IncludeDamage = false;
                    break;
                case "--no-sky-chain":
                    options.ConvertSkyNotesToChain = false;
                    break;
                case "--no-speed":
                    options.RestoreSpeeds = false;
                    break;
                case "--3x":
                    options.ScaleMode = LaneScaleMode.Scale3x48Lane;
                    break;
                case "--60lane":
                    options.ScaleMode = LaneScaleMode.Scale4x60Lane;
                    break;
                case "--scale":
                    if (i + 1 >= args.Length) { Console.Error.WriteLine("Missing value after --scale."); return 1; }
                    switch (args[++i])
                    {
                        case "2":
                            options.ScaleMode = LaneScaleMode.Scale2x32Lane;
                            break;
                        case "3":
                            options.ScaleMode = LaneScaleMode.Scale3x48Lane;
                            break;
                        case "4":
                            options.ScaleMode = LaneScaleMode.Scale4x60Lane;
                            break;
                        default:
                            Console.Error.WriteLine("Invalid value after --scale (expected 2, 3, or 4).");
                            return 1;
                    }
                    break;
                case "--truncate-top":
                    options.TruncateAtTopSeam = true;
                    break;
                default:
                    if (arg.StartsWith('-'))
                    {
                        Console.Error.WriteLine($"Unknown argument: {arg}");
                        return 1;
                    }
                    inputPath ??= arg;
                    break;
            }
        }

        if (string.IsNullOrWhiteSpace(inputPath) || !File.Exists(inputPath))
        {
            Console.Error.WriteLine("Input .c2s file not found.");
            return 1;
        }

        outputPath ??= Path.ChangeExtension(inputPath, ".sat");
        try
        {
            var (sat, report) = SatConverter.ConvertFile(inputPath, options);
            string? outDir = Path.GetDirectoryName(Path.GetFullPath(outputPath));
            if (!string.IsNullOrEmpty(outDir))
                Directory.CreateDirectory(outDir);
            SatV3Writer.WriteToFile(outputPath, sat);

            Console.WriteLine(
                $"OK: {outputPath} ({report.ElapsedMs} ms, Total={report.TotalOutputNotes}, " +
                $"Touch={report.TouchCount}/{report.TouchRCount}R, Hold={report.HoldCount}/{report.HoldRCount}R, " +
                $"Chain={report.ChainCount}, SnFwd={report.SnapForwardCount}/{report.SnapForwardRCount}R, " +
                $"SnBwd={report.SnapBackwardCount}/{report.SnapBackwardRCount}R, " +
                $"Damage={report.DamageCount} (OOB dropped {report.DiscardedOobDamageCount}), " +
                $"Trace={report.TraceCount}, Layers={report.LayerCount})");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"ERROR: {ex.Message}");
            return 1;
        }
    }

    private static void PrintHelp()
    {
        Console.WriteLine("Usage: c2s2sat.exe <input.c2s> [-o <output.sat>] [--difficulty EXPERT] [--offset 0.0] [--title ...] [--designer ...] [--level ...] [--scale <2|3|4>] [--3x] [--60lane] [--truncate-top] [--no-trace] [--no-damage] [--no-sky-chain] [--no-speed]");
    }
}
