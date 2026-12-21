using System.Diagnostics;
using System.Globalization;
using C2s2Sat.Core.Conversion;
using C2s2Sat.Core.Models;
using C2s2Sat.Core.Parsing;
using C2s2Sat.Core.Serialization;

namespace C2s2Sat.App;

public sealed class MainForm : Form
{
    private readonly Panel _dropPanel;
    private readonly Label _dropTitleLabel;
    private readonly Label _dropSubLabel;
    private readonly Label _fileSummaryLabel;
    private readonly Button _browseButton;
    private readonly Button _exportButton;
    private readonly Button _toggleAdvancedButton;
    private readonly Panel _advancedPanel;
    private readonly ComboBox _difficultyCombo;
    private readonly TextBox _levelBox;
    private readonly TextBox _titleBox;
    private readonly TextBox _designerBox;
    private readonly TextBox _offsetBox;
    private readonly CheckBox _traceCheck;
    private readonly CheckBox _damageCheck;
    private readonly CheckBox _skyChainCheck;
    private readonly CheckBox _speedCheck;
    private readonly ComboBox _scaleModeCombo;
    private readonly CheckBox _truncateTopCheck;
    private readonly TextBox _statusBox;
    private readonly Button _openDirButton;

    private string? _loadedPath;
    private C2sChart? _loadedChart;
    private string? _lastOutputPath;
    private bool _advancedExpanded;
    private bool _isBusy;

    private const int CollapsedHeight = 420;
    private const int ExpandedHeight = 615;

    public MainForm()
    {
        Text = "Chunithm (.c2s) → WACCA (.sat) 谱面转换器";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        AllowDrop = true;
        BackColor = Color.FromArgb(248, 249, 252);
        Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular);
        ClientSize = new Size(640, CollapsedHeight);

        DragEnter += OnFormDragEnter;
        DragDrop += OnFormDragDrop;

        var titleLabel = new Label
        {
            Text = "Chunithm (.c2s) → WACCA (.sat) 谱面转换器",
            Font = new Font("Microsoft YaHei UI", 13.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(24, 30, 42),
            AutoSize = true,
            Location = new Point(22, 16)
        };

        var subtitleLabel = new Label
        {
            Text = "支持 2× / 3× / 4× 轨宽倍率与 12 点钟截断 · 单文件导入与 SaturnEdit (.sat v3) 一键导出",
            Font = new Font("Microsoft YaHei UI", 8.8f),
            ForeColor = Color.FromArgb(95, 105, 122),
            AutoSize = true,
            Location = new Point(24, 46)
        };

        _dropPanel = new Panel
        {
            Location = new Point(24, 76),
            Size = new Size(592, 104),
            BackColor = Color.White,
            Cursor = Cursors.Hand,
            AllowDrop = true
        };
        _dropPanel.Paint += DropPanel_Paint;
        _dropPanel.Click += async (_, _) => await BrowseC2sFileAsync();
        _dropPanel.DragEnter += OnFormDragEnter;
        _dropPanel.DragDrop += OnFormDragDrop;

        _dropTitleLabel = new Label
        {
            Text = "将 .c2s 谱面拖放到此处，或点击选择文件",
            Font = new Font("Microsoft YaHei UI", 11f, FontStyle.Bold),
            ForeColor = Color.FromArgb(45, 88, 210),
            TextAlign = ContentAlignment.MiddleCenter,
            Dock = DockStyle.Top,
            Height = 48,
            Padding = new Padding(0, 14, 0, 0),
            Cursor = Cursors.Hand
        };
        _dropTitleLabel.Click += async (_, _) => await BrowseC2sFileAsync();

        _dropSubLabel = new Label
        {
            Text = "仅支持单个 .c2s 文件 · 完全本地离线运行",
            Font = new Font("Microsoft YaHei UI", 8.8f),
            ForeColor = Color.FromArgb(120, 130, 148),
            TextAlign = ContentAlignment.TopCenter,
            Dock = DockStyle.Fill,
            Cursor = Cursors.Hand
        };
        _dropSubLabel.Click += async (_, _) => await BrowseC2sFileAsync();

        _dropPanel.Controls.Add(_dropSubLabel);
        _dropPanel.Controls.Add(_dropTitleLabel);

        _fileSummaryLabel = new Label
        {
            Text = "尚未加载谱面文件",
            ForeColor = Color.FromArgb(72, 82, 98),
            Location = new Point(24, 188),
            Size = new Size(592, 22),
            AutoEllipsis = true
        };

        _browseButton = new Button
        {
            Text = "选择 .c2s 文件",
            Location = new Point(24, 218),
            Size = new Size(132, 36),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.White,
            ForeColor = Color.FromArgb(40, 48, 64),
            Cursor = Cursors.Hand
        };
        _browseButton.FlatAppearance.BorderColor = Color.FromArgb(204, 212, 224);
        _browseButton.Click += async (_, _) => await BrowseC2sFileAsync();

        _exportButton = new Button
        {
            Text = "导出 .sat",
            Location = new Point(168, 218),
            Size = new Size(180, 36),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(45, 98, 232),
            ForeColor = Color.White,
            Font = new Font("Microsoft YaHei UI", 9.8f, FontStyle.Bold),
            Enabled = false,
            Cursor = Cursors.Hand
        };
        _exportButton.FlatAppearance.BorderSize = 0;
        _exportButton.Click += async (_, _) => await ExportSatAsync();

        _toggleAdvancedButton = new Button
        {
            Text = "高级选项 ▸",
            Location = new Point(504, 220),
            Size = new Size(112, 32),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.Transparent,
            ForeColor = Color.FromArgb(76, 88, 110),
            Cursor = Cursors.Hand
        };
        _toggleAdvancedButton.FlatAppearance.BorderColor = Color.FromArgb(215, 221, 230);
        _toggleAdvancedButton.Click += (_, _) => ToggleAdvancedPanel();

        _advancedPanel = new Panel
        {
            Location = new Point(24, 264),
            Size = new Size(592, 180),
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Visible = false
        };

        var lblDiff = new Label { Text = "难度:", Location = new Point(14, 15), AutoSize = true };
        _difficultyCombo = new ComboBox
        {
            Location = new Point(56, 11),
            Size = new Size(106, 26),
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        _difficultyCombo.Items.AddRange(new object[] { "NORMAL", "HARD", "EXPERT", "INFERNO" });
        _difficultyCombo.SelectedItem = "EXPERT";

        var lblLevel = new Label { Text = "定数:", Location = new Point(176, 15), AutoSize = true };
        _levelBox = new TextBox { Location = new Point(218, 12), Size = new Size(72, 25), Text = "0.0" };

        var lblOffset = new Label { Text = "音频偏移(s):", Location = new Point(304, 15), AutoSize = true };
        _offsetBox = new TextBox { Location = new Point(384, 12), Size = new Size(88, 25), Text = "0.000000" };

        var lblTitle = new Label { Text = "曲名:", Location = new Point(14, 50), AutoSize = true };
        _titleBox = new TextBox { Location = new Point(56, 47), Size = new Size(234, 25) };

        var lblDesigner = new Label { Text = "谱师:", Location = new Point(304, 50), AutoSize = true };
        _designerBox = new TextBox { Location = new Point(346, 47), Size = new Size(228, 25) };

        _traceCheck = new CheckBox
        {
            Text = "导出 TRACE 装饰线 (size=2)",
            Location = new Point(14, 86),
            AutoSize = true,
            Checked = true
        };
        _damageCheck = new CheckBox
        {
            Text = "转换 DAMAGE (超60轨抛弃)",
            Location = new Point(240, 86),
            AutoSize = true,
            Checked = true
        };
        _skyChainCheck = new CheckBox
        {
            Text = "天键转普通 CHAIN",
            Location = new Point(14, 115),
            AutoSize = true,
            Checked = true
        };
        _speedCheck = new CheckBox
        {
            Text = "完整还原 SFL/SLP 变速图层",
            Location = new Point(240, 115),
            AutoSize = true,
            Checked = true
        };
        var lblScaleMode = new Label { Text = "轨宽倍率:", Location = new Point(14, 146), AutoSize = true };
        _scaleModeCombo = new ComboBox
        {
            Location = new Point(82, 142),
            Size = new Size(236, 26),
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        _scaleModeCombo.Items.AddRange(new object[]
        {
            "2倍大小（下半区32轨，默认）",
            "3倍大小（48轨对称）",
            "4倍大小（60轨转制，0-60全轨）"
        });
        _scaleModeCombo.SelectedIndex = 0;

        _truncateTopCheck = new CheckBox
        {
            Text = "左右截断（超12点钟部分抛弃）",
            Location = new Point(330, 145),
            AutoSize = true,
            Checked = false,
            Enabled = false
        };
        _scaleModeCombo.SelectedIndexChanged += (_, _) =>
        {
            _truncateTopCheck.Enabled = _scaleModeCombo.SelectedIndex == 2;
        };

        _advancedPanel.Controls.AddRange(new Control[]
        {
            lblDiff, _difficultyCombo, lblLevel, _levelBox, lblOffset, _offsetBox,
            lblTitle, _titleBox, lblDesigner, _designerBox,
            _traceCheck, _damageCheck, _skyChainCheck, _speedCheck,
            lblScaleMode, _scaleModeCombo, _truncateTopCheck
        });

        _statusBox = new TextBox
        {
            Location = new Point(24, 268),
            Size = new Size(592, 106),
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = Color.White,
            ForeColor = Color.FromArgb(46, 54, 68),
            Font = new Font("Consolas", 9f),
            Text = "准备就绪。请导入 .c2s 谱面文件。"
        };

        _openDirButton = new Button
        {
            Text = "打开输出目录",
            Location = new Point(496, 382),
            Size = new Size(120, 28),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.White,
            Enabled = false,
            Cursor = Cursors.Hand
        };
        _openDirButton.FlatAppearance.BorderColor = Color.FromArgb(204, 212, 224);
        _openDirButton.Click += (_, _) => OpenOutputDirectory();

        Controls.AddRange(new Control[]
        {
            titleLabel, subtitleLabel, _dropPanel, _fileSummaryLabel,
            _browseButton, _exportButton, _toggleAdvancedButton,
            _advancedPanel, _statusBox, _openDirButton
        });
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _ = Task.Run(WarmupEngine);
    }

    private static void WarmupEngine()
    {
        const string sample =
            "RESOLUTION\t384\nBPM_DEF\t120.0\t120.0\t120.0\t120.0\nMET_DEF\t4\t4\n" +
            "TAP\t0\t0\t0\t2\nCHR\t0\t96\t2\t2\tUP\nAIR\t0\t96\t2\t2\tCHR\tDEF\n" +
            "SLD\t0\t192\t4\t2\t96\t6\t2\tSLD\nALD\t0\t0\t0\t2\t0\t1.0\t96\t4\t2\t1.0\tYEL\n";
        try
        {
            var c2s = C2sParser.ParseText(sample);
            var (sat, _) = SatConverter.Convert(c2s, new ConvertOptions());
            _ = SatV3Writer.WriteToString(sat);
        }
        catch
        {
            // Ignore warm-up failures
        }
    }

    private static void DropPanel_Paint(object? sender, PaintEventArgs e)
    {
        if (sender is not Panel panel) return;
        using var pen = new Pen(Color.FromArgb(148, 174, 232), 1.5f)
        {
            DashStyle = System.Drawing.Drawing2D.DashStyle.Dash
        };
        e.Graphics.DrawRectangle(pen, 1, 1, panel.Width - 3, panel.Height - 3);
    }

    private void OnFormDragEnter(object? sender, DragEventArgs e)
    {
        if (!_isBusy &&
            e.Data?.GetDataPresent(DataFormats.FileDrop) == true &&
            e.Data.GetData(DataFormats.FileDrop) is string[] files &&
            files.Length == 1 &&
            string.Equals(Path.GetExtension(files[0]), ".c2s", StringComparison.OrdinalIgnoreCase))
        {
            e.Effect = DragDropEffects.Copy;
        }
        else
        {
            e.Effect = DragDropEffects.None;
        }
    }

    private async void OnFormDragDrop(object? sender, DragEventArgs e)
    {
        if (_isBusy) return;
        if (e.Data?.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
        {
            await LoadC2sFileAsync(files[0]);
        }
    }

    private async Task BrowseC2sFileAsync()
    {
        if (_isBusy) return;
        using var dlg = new OpenFileDialog
        {
            Title = "选择 Chunithm .c2s 谱面文件",
            Filter = "Chunithm 谱面 (*.c2s)|*.c2s|所有文件 (*.*)|*.*",
            Multiselect = false
        };
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            await LoadC2sFileAsync(dlg.FileName);
        }
    }

    private void SetBusyState(bool busy, string? statusText = null)
    {
        _isBusy = busy;
        _browseButton.Enabled = !busy;
        _exportButton.Enabled = !busy && _loadedChart is not null;
        Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
        if (statusText is not null)
            _statusBox.Text = statusText;
    }

    private async Task LoadC2sFileAsync(string path)
    {
        if (_isBusy) return;
        if (!File.Exists(path))
        {
            MessageBox.Show(this, "文件不存在，请重新选择。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (!string.Equals(Path.GetExtension(path), ".c2s", StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show(this, "请选择 .c2s 格式的谱面文件。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        SetBusyState(true, $"正在读取: {Path.GetFileName(path)} ...");
        try
        {
            var sw = Stopwatch.StartNew();
            var chart = await Task.Run(() => C2sParser.ParseFile(path));
            sw.Stop();

            _loadedPath = path;
            _loadedChart = chart;

            string stem = Path.GetFileNameWithoutExtension(path);
            string creator = chart.Header.GetValueOrDefault("CREATOR", string.Empty);
            string bpm = chart.Bpms.Count > 0
                ? chart.Bpms[0].Bpm.ToString("0.###", CultureInfo.InvariantCulture)
                : chart.Header.GetValueOrDefault("BPM_DEF", "-").Split(' ')[0];

            _titleBox.Text = stem;
            _designerBox.Text = creator;
            _levelBox.Text = chart.Header.GetValueOrDefault("LEVEL", "0.0");

            _dropTitleLabel.Text = Path.GetFileName(path);
            _dropSubLabel.Text = "已加载完成，点击此处可更换文件";
            _fileSummaryLabel.Text = $"路径: {path}";
            _statusBox.Text =
                $"已加载 ({sw.ElapsedMilliseconds} ms): {Path.GetFileName(path)}\r\n" +
                $"主 BPM: {bpm} | 分辨率: {chart.Resolution} | 原谱语句数: {chart.Notes.Count} | 谱师: {(string.IsNullOrEmpty(creator) ? "-" : creator)}\r\n" +
                $"点击「导出 .sat」即可保存转换结果。";
        }
        catch (Exception ex)
        {
            _loadedChart = null;
            _statusBox.Text = $"读取 .c2s 失败: {ex.Message}";
            MessageBox.Show(this, $"读取 .c2s 失败:\n{ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            SetBusyState(false);
        }
    }

    private async Task ExportSatAsync()
    {
        if (_isBusy || _loadedChart is null || _loadedPath is null) return;

        if (!double.TryParse(_offsetBox.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double offset))
        {
            MessageBox.Show(this, "音频偏移格式无效，请输入数字（例如 0.000000）。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using var dlg = new SaveFileDialog
        {
            Title = "导出 WACCA (.sat) 谱面",
            Filter = "Saturn 谱面 (*.sat)|*.sat|所有文件 (*.*)|*.*",
            InitialDirectory = Path.GetDirectoryName(_loadedPath) ?? string.Empty,
            FileName = Path.GetFileNameWithoutExtension(_loadedPath) + ".sat"
        };
        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        var scaleMode = _scaleModeCombo.SelectedIndex switch
        {
            1 => LaneScaleMode.Scale3x48Lane,
            2 => LaneScaleMode.Scale4x60Lane,
            _ => LaneScaleMode.Scale2x32Lane
        };
        bool truncateAtTop = scaleMode == LaneScaleMode.Scale4x60Lane && _truncateTopCheck.Checked;

        var options = new ConvertOptions
        {
            Difficulty = _difficultyCombo.SelectedItem?.ToString() ?? "EXPERT",
            LevelOverride = _levelBox.Text.Trim(),
            TitleOverride = _titleBox.Text.Trim(),
            NotesDesignerOverride = _designerBox.Text.Trim(),
            AudioOffset = offset,
            IncludeTrace = _traceCheck.Checked,
            IncludeDamage = _damageCheck.Checked,
            ConvertSkyNotesToChain = _skyChainCheck.Checked,
            RestoreSpeeds = _speedCheck.Checked,
            ScaleMode = scaleMode,
            TruncateAtTopSeam = truncateAtTop
        };

        var loadedChart = _loadedChart;
        string fallbackTitle = Path.GetFileNameWithoutExtension(_loadedPath);
        string outPath = dlg.FileName;

        SetBusyState(true, "正在转换并导出 .sat ...");
        try
        {
            var totalSw = Stopwatch.StartNew();
            var result = await Task.Run(() =>
            {
                var (sat, report) = SatConverter.Convert(loadedChart, options, fallbackTitle);
                SatV3Writer.WriteToFile(outPath, sat);
                return report;
            });
            totalSw.Stop();

            _lastOutputPath = outPath;
            _openDirButton.Enabled = true;

            string modeLabel = options.ScaleMode switch
            {
                LaneScaleMode.Scale4x60Lane => options.TruncateAtTopSeam ? "60轨转制(4×·12点截断)" : "60轨转制(4×)",
                LaneScaleMode.Scale3x48Lane => "48轨对称(3×)",
                _ => "下半区32轨(2×)"
            };
            _statusBox.Text =
                $"导出成功 (转换 {result.ElapsedMs} ms / 总耗时 {totalSw.ElapsedMilliseconds} ms) [{modeLabel}]: {outPath}\r\n" +
                $"总音符: {result.TotalOutputNotes} | 图层: {result.LayerCount} | " +
                $"Touch: {result.TouchCount} (R: {result.TouchRCount}) | " +
                $"Hold: {result.HoldCount} (R: {result.HoldRCount})\r\n" +
                $"Chain: {result.ChainCount} (滑条节点: {result.SlideNodeChainCount}, 天键: {result.SkyChainCount}) | " +
                $"SnFwd: {result.SnapForwardCount} (R: {result.SnapForwardRCount}) | " +
                $"SnBwd: {result.SnapBackwardCount} (R: {result.SnapBackwardRCount})\r\n" +
                $"Damage: {result.DamageCount} (超界抛弃: {result.DiscardedOobDamageCount}) | " +
                $"Trace: {result.TraceCount} (短线过滤: {result.ShortTraceFilteredCount})";
        }
        catch (Exception ex)
        {
            _statusBox.Text = $"导出失败: {ex.Message}";
            MessageBox.Show(this, $"导出 .sat 失败:\n{ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            SetBusyState(false);
        }
    }

    private void ToggleAdvancedPanel()
    {
        _advancedExpanded = !_advancedExpanded;
        _advancedPanel.Visible = _advancedExpanded;
        _toggleAdvancedButton.Text = _advancedExpanded ? "高级选项 ▾" : "高级选项 ▸";

        int offsetY = _advancedExpanded ? 190 : 0;
        _statusBox.Location = new Point(24, 268 + offsetY);
        _openDirButton.Location = new Point(496, 382 + offsetY);
        ClientSize = new Size(640, _advancedExpanded ? ExpandedHeight : CollapsedHeight);
    }

    private void OpenOutputDirectory()
    {
        if (string.IsNullOrEmpty(_lastOutputPath)) return;
        string? dir = Path.GetDirectoryName(_lastOutputPath);
        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
        Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{_lastOutputPath}\"") { UseShellExecute = true });
    }
}
