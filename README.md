# cum2wacca (C2s2Sat)

将 **CHUNITHM (`.c2s`)** 谱面一键转换为 **WACCA / SaturnEdit (`.sat` v3)** 自制谱的本地开源桌面工具。

基于 C# / .NET 8 开发，支持全本地离线运行、可视化拖拽导入导出以及命令行批处理，完整保留 BPM 变化、多图层变速（`SFL`/`SLP`/`SLA`）、Air 装饰线与各类组合抬手/滑条音符映射。

---

## 目录

- [一、主要特性](#一主要特性)
- [二、下载与安装](#二下载与安装)
  - [方式 1：直接下载便携版（推荐）](#方式-1直接下载便携版推荐)
  - [方式 2：从源码编译](#方式-2从源码编译)
- [三、使用说明](#三使用说明)
  - [可视化窗口操作](#可视化窗口操作)
  - [高级选项说明](#高级选项说明)
  - [命令行用法（CLI）](#命令行用法cli)
- [四、坐标与轨道映射规则](#四坐标与轨道映射规则)
  - [默认模式：下半区 32 轨对称映射（2×）](#默认模式下半区-32-轨对称映射2)
  - [60 轨转制模式（4×）](#60-轨转制模式4)
  - [TRACE 装饰线中心对齐](#trace-装饰线中心对齐)
- [五、音符、Air、装饰线与变速对应表](#五音符air装饰线与变速对应表)
  - [1. 地面音符与组合键](#1-地面音符与组合键)
  - [2. Hold 与 Slide（长条 / 滑条）](#2-hold-与-slide长条--滑条)
  - [3. Air 抬手、悬空天键与装饰线](#3-air-抬手悬空天键与装饰线)
  - [4. TRACE 颜色映射表](#4-trace-颜色映射表)
  - [5. 节拍、BPM 与多图层变速](#5-节拍bpm-与多图层变速)
- [六、源码结构](#六源码结构)
- [七、开源协议](#七开源协议)

---

## 一、主要特性

- **开箱即用**：提供独立便携版压缩包，内置 .NET 8 运行时，Windows 10/11 x64 解压即可直接运行，无需安装 Python 或其他运行库。
- **三档轨宽倍率模式**：
  - 默认支持将中二 16 轨精确映射至 WACCA 下半区 32 轨（`pos 29` 起，宽度 `×2`）；
  - 可在高级选项中切换 **「3倍大小（48轨对称）」**（`pos 21` 起，宽度 `×3`）；
  - 可切换 **「4倍大小（60轨转制，0-60全轨）」**（宽度 `×4`，并可选勾选 **「左右截断」** 将超出正上方 12 点钟 `pos = 15` 的部分抛弃）。
- **完整规则还原**：支持 `TAP`、`CHR` (ExTap)、`FLK`、`HLD`/`HXD`、`SLD`/`SLC`/`SXD`/`SXC`、D 型滑条判定节点 `CHAIN`、叠键不去重、`Air` 上下抬手转 `SNFWD`/`SNBWD`、悬空天键转 `CHAIN`、`MNE` 转 `DAMAGE`（超 60 轨自动抛弃）、`ALD`/`ASC`/`ASD`/`AHD`/`AHX`/`SLA` 转 `TRACE` 装饰线及 `SFL`/`SLP` 多图层变速。
- **高性能异步架构**：$O(N)$ 滑条/装饰线串链、零装箱 `SatV3Writer` 直写、后台线程转换与 JIT 预热，数千条装饰线的谱面也可在数十毫秒内完成转换且界面不卡顿。

---

## 二、下载与安装

### 方式 1：直接下载便携版（推荐）

1. 前往本仓库的 **[Releases](https://github.com/y2195668900-spec/cum2wacca/releases)** 页面，下载最新的 `c2s2sat-win-x64-portable.zip`。
2. 将压缩包**完整解压**到任意目录（支持中文及空格路径）。
3. 双击运行目录内的 `c2s2sat.exe`。
   - *提示*：由于可执行文件未进行商业数字签名，首次运行时 Windows Defender SmartScreen 可能弹出拦截提示，点击 **「更多信息 → 仍要运行」** 即可。

### 方式 2：从源码编译

运行/编译环境要求：**.NET 8.0 SDK**（Windows x64）。

```powershell
# 1. 克隆仓库
git clone https://github.com/y2195668900-spec/cum2wacca.git
cd cum2wacca

# 2. 编译解决方案
dotnet build C2s2Sat.sln -c Release

# 3. 如需发布自包含单文件 exe（无需目标机器安装 .NET 8）
dotnet publish src/C2s2Sat.App/C2s2Sat.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:PublishReadyToRun=true -p:DebugType=none -p:DebugSymbols=false -o publish_out
```

---

## 三、使用说明

### 可视化窗口操作

1. 双击启动 `c2s2sat.exe`。
2. 将单个 `.c2s` 谱面文件直接拖入窗口虚线框内，或点击 **「选择 .c2s 文件」** 浏览导入。
3. 导入后界面会显示主 BPM、分辨率、原谱语句数与谱师信息。
4. （可选）点击右上角 **「高级选项 ▸」** 展开附加参数。
5. 点击 **「导出 .sat」**，选择输出路径与文件名（默认同名 `.sat`）即可保存，在 **SaturnEdit** 中直接打开即可编辑或导出。

### 高级选项说明

| 选项 | 默认值 | 说明 |
| :--- | :--- | :--- |
| **难度** | `EXPERT` | 写入 `.sat` 的 `@DIFFICULTY`（可选 `NORMAL` / `HARD` / `EXPERT` / `INFERNO`） |
| **定数** | 随原谱 `LEVEL` | 写入 `@LEVEL` |
| **音频偏移 (s)** | `0.000000` | 写入 `@AUDIO_OFFSET`（单位：秒） |
| **曲名 / 谱师** | 原文件名 / `CREATOR` | 写入 `@TITLE` 与 `@NOTES_DESIGNER` |
| **导出 TRACE 装饰线** | 开启 | 将 `ALD`/`ASC`/`ASD`/`AHD`/`AHX`/`SLA` 转为 `TRACE`（固定 `size = 2`） |
| **转换 DAMAGE** | 开启 | 转换 `MNE` 地雷为 `DAMAGE`，超出 60 轨范围自动抛弃 |
| **天键转普通 CHAIN** | 开启 | 将无地面宿主音符的悬空天键转换为普通 `CHAIN` |
| **完整还原 SFL/SLP 变速图层** | 开启 | 还原全局变速及按 `SLA` 触发框划分的独立变速图层 |
| **轨宽倍率** | `2倍大小（下半区32轨）` | 可选 `2倍大小（32轨）`、`3倍大小（48轨对称）`、`4倍大小（60轨转制，0-60全轨）` |
| **左右截断（超12点钟部分抛弃）** | 关闭 | 仅在 `4倍大小` 下可用；开启后将左/右侧超出 12 点钟 `pos = 15` 的部分截断抛弃（详见第四节） |

### 命令行用法（CLI）

向 `c2s2sat.exe` 传入参数即自动以无头命令行模式运行，适合批处理脚本：

```powershell
c2s2sat.exe <输入.c2s> [-o <输出.sat>] [--difficulty EXPERT] [--offset 0.0] [--title "曲名"] [--designer "谱师"] [--level 14.0] [--scale <2|3|4>] [--3x] [--60lane] [--truncate-top] [--no-trace] [--no-damage] [--no-sky-chain] [--no-speed]
```

---

## 四、坐标与轨道映射规则

WACCA 盘面共 **60 轨**（编号 `0..59`），`0` 位于 3 点钟方向并逆时针递增（`15` 为正上方 12 点、`30` 为 9 点、`45` 为正下方 6 点）。

### 默认模式：下半区 32 轨对称映射（2×）

- **映射公式**：
  - 起点：`rawStart = 29 + cell * 2`，`pos = ((rawStart % 60) + 60) % 60`
  - 宽度：`size = width * 2`
- **盘面分布**：
  - CHUNITHM 正常区 `cell ∈ [0, 15]` 精确映射到 `29..60`（即 `29..59` 接 `0`），以 6 点钟方向（`pos = 45`）**完全左右对称**；
  - 开场 `@LANE` 固定写入 `SHOW X 0 0 29 32`，仅点亮下半区 32 轨。
- **界外音符（如界外 `MNE` 地雷）与抛弃边界**：
  - 仍按 `rawStart = 29 + cell * 2`、`size = width * 2` 向上半区延伸；
  - 以正上方 12 点钟（`pos = 15`）为 60 轨圆环边界（合法展开区间 `[15, 75]`），凡是超出该范围（例如 `lane = 30` 等超出 60 轨的音符）或 `size > 60` 的音符一律**整颗抛弃**。

### 3 倍大小模式（48 轨对称）

选择 **「3倍大小（48轨对称）」** 后：
- **映射公式**：
  - 起点：`rawStart = 21 + cell * 3`，`pos = ((rawStart % 60) + 60) % 60`（保持 6 点钟 `cell = 8 → pos = 45` 左右对称）
  - 宽度：`size = width * 3`
- **盘面分布**：正常区 `cell ∈ [0, 15]` 精确映射到展开区间 `[21, 69)`（48 轨，距正上方 12 点钟左右各留 6 轨）；界外 `MNE` 同比例延伸，超出 `[15, 75]` 整颗抛弃。开场 `@LANE` 自动写入 `SHOW X 0 0 21 48`。

### 60 轨转制模式（4×）与左右截断

选择 **「4倍大小（60轨转制，0-60全轨）」** 后：
- **映射公式**：
  - 起点：`rawStart = 13 + cell * 4`，`pos = ((rawStart % 60) + 60) % 60`（保持 6 点钟 `cell = 8 → pos = 45` 对称）
  - 宽度：`size = min(60, width * 4)`（4 倍宽度，上限为 WACCA 最大值 `60`）
- **轨道范围**：开场 `@LANE` 自动写入 `SHOW X 0 0 15 60` 点亮整圈 60 轨。
  - **未勾选「左右截断」**：允许全部 `cell ∈ [0, 15]`（左右两侧各向 12 点钟外延 2 轨），界外超出 `[0, 15]` 的地雷抛弃；
  - **勾选「左右截断」**：将音符裁剪到 12 点钟单圈边界 `[15, 75]` 内，左侧或右侧超过 12 点钟方向的部分直接抛弃（例如 `cell=0, width=1` 从 `[13, 17)` 截断为 `pos=15, size=2`；`cell=15, width=1` 从 `[73, 77)` 截断为 `pos=13, size=2`；全宽 `width=16` 截断为 `pos=15, size=60`），完全落在边界外的音符直接丢弃。

### TRACE 装饰线中心对齐

所有 `TRACE` 装饰线统一固定 **`size = 2`**，并对齐到原音符映射区间的精确中心：
- 默认模式（2×）：`rawStart = 29 + cell * 2 + width - 1`
- 3 倍大小模式（3×）：`rawStart = 21 + cell * 3 + (width * 3 - 2) / 2`
- 4 倍大小模式（4×）：`rawStart = 13 + cell * 4 + width * 2 - 1`（开启「左右截断」时在裁剪后区间 `[clampedStart, clampedEnd)` 内居中，确保始终落在 `[15, 75]` 内）

---

## 五、音符、Air、装饰线与变速对应表

### 1. 地面音符与组合键

| `.c2s` 原音符 / 组合 | `.sat` (v3) 输出 | Bonus 标记 | 说明 |
| :--- | :--- | :--- | :--- |
| `TAP`（无伴随 Air） | `TOUCH` | `_ _` | 宽度按 2×（60 轨模式 4×） |
| `CHR`（ExTap，无伴随 Air） | `TOUCH` | `R _` | 转换为 R-Note Touch |
| `FLK`（无伴随 Air） | `CHAIN` | `_ _` | 转换为普通 Chain |
| `MNE`（地雷） | `DAMAGE` | `_ _` | 界外同比例延伸，超过 60 轨范围抛弃 |
| `TAP` + 上/斜上 Air（`AIR`/`AUL`/`AUR` 等） | `SNFWD` | `_ _` | 合并转换为前滑（上滑）Snap |
| `CHR` + 上/斜上 Air | `SNFWD` | `R _` | 保留 R-Note 的前滑 Snap |
| `TAP` + 紫下抬 Air（`ADW`/`ADL`/`ADR`） | `SNBWD` | `_ _` | 统一转换为后滑（下滑）Snap |
| `CHR` + 紫下抬 Air | `SNBWD` | `R _` | 保留 R-Note 的后滑 Snap |
| `FLK` + 上抬 / 紫下抬 Air | `SNFWD` / `SNBWD` | `_ _` | 随伴随 Air 方向转为对应 Snap |

### 2. Hold 与 Slide（长条 / 滑条）

| `.c2s` 原音符 / 情况 | `.sat` (v3) 处理方式 |
| :--- | :--- |
| `HLD` / `HXD`（长按） | 转换为两点普通 `HOLD`；若为 `HXD` 或头部同拍重叠有 `CHR`，将 `HOLD` 头部设为 R-Note（`HOLD R _`） |
| `SLD` / `SLC` / `SXD` / `SXC`（地面滑条） | 首尾连续组装为一条完整 `HOLD` 链；若首段为 `SXD`/`SXC` 或头部同拍有 `CHR`，头部设为 R-Note（`HOLD R _`） |
| **头部叠键处理** | **不去重**：与 Hold/Slide 头部叠放的 `TAP`、`CHR` 均独立保留输出 |
| **D 型滑条判定节点**（`SLD` / `SXD`） | 每段 D 型滑条段的终点（**包含整条 Slide 的末尾终点**）均在对应位置叠加一颗普通 `CHAIN`；C 型形变过渡段（`SLC`/`SXC`）节点不加 `CHAIN` |
| **Hold / Slide 尾部接 Air** | 保留完整 `HOLD`，同时在尾部位置额外叠加一颗 `SNFWD`（若接 `ADW`/`ADL`/`ADR` 则叠加 `SNBWD`） |

### 3. Air 抬手、悬空天键与装饰线

- **悬空天键 → 普通 `CHAIN`**：当 Air 音符（`AIR`/`AUL`/`AUR`/`ADW`/`ADL`/`ADR`/`ALR`/`AHD`/`ASD` 或带判定密度的 `ALD`）所在拍（`±1 tick` 容差）没有地面可击打宿主音符时，按天键识别规则在对应位置输出一颗普通 `CHAIN _ _`。
- **Air 线与 `SLA` → `TRACE` 装饰线**：
  - `ALD`、`ASC`、`ASD`、`AHD`、`AHX` 以及 `SLA`（演出装饰滑条）统一转换为 `TRACE` 装饰线，固定 `size = 2`、中心对齐，连续首尾相接且同色的段落自动串链；
  - **短线过滤**：沿用 0.2 拍阈值，过滤掉极短的 `AHD`/`AHX`/`ASD`/`ASC`、短 `SLA`（如仅用于触发 `SLP` 分层的 1 tick `SLA`）以及含判定密度（`col2 > 0`）的碎短 `ALD`；纯视觉装饰线（`col2 <= 0` 的 `ALD`）无论长短全部保留。

### 4. TRACE 颜色映射表

按原谱色码 1:1 映射至 `.sat` v3 原生 11 色（`WHITE`、`BLACK`、`GREEN`、`RED`、`SKY`、`ORANGE`、`YELLOW`、`VIOLET`、`LIME`、`BLUE`、`PINK`）：

| `.c2s` 色码 | `.sat` TraceColor | `.c2s` 色码 | `.sat` TraceColor |
| :--- | :--- | :--- | :--- |
| `RED` | `RED` | `BLU` | `BLUE` |
| `PNK` | `PINK` | `PPL` | `VIOLET` |
| `ORN` | `ORANGE` | `BLK` | `BLACK` |
| `YEL` | `YELLOW` | `WHT` / `GRY` / `NON` | `WHITE` |
| `GRN` | `GREEN` | `DEF`（`AHD`/`AHX`/`ASC`/`ASD`） | `GREEN` |
| `AQA` / `CYN` | `SKY` | `DEF`（`ALD` / `SLA`） | `VIOLET` / `SKY` |

### 5. 节拍、BPM 与多图层变速

- **BPM (`TEMPO`)**：完整保留原谱 `BPM_DEF` 与所有 `BPM` 变速点，精准换算到 `.sat` 的小节/刻（每小节固定 `1920 ticks`）。
- **拍号 (`METRE`)**：在 `.c2s` 中所有音符的 `(measure, offset)` 始终位于固定的 `4/4` 时间网格上，`MET` 仅影响中二节奏内部小节线视觉显示（存在诸如 `4/12`、`4/512`、`4/0` 等演出写法）；而在 `.sat` 中 `METRE` 会直接按 `分子/分母` 缩放每一小节的实际播放时长。因此转换器统一写入 `METRE 0 0 4 4`，确保与原曲音频时长严丝合缝。
- **变速 (`SFL` / `SLP` / `SLA`)**：
  - `SFL` 及通道号 `0` 的 `SLP` 写入 `@LAYER Main Layer`，并在每个变速段结束时刻自动回落恢复基准流速（完整支持 `0` 速与负流速）；
  - 非 `0` 通道的 `SLP` 自动生成 `@LAYER Channel <N>`，依据 `SLA` 的二维触发框（起止时间 + 轨道区间）将受控音符精准归入对应图层。

---

## 六、源码结构

```text
cum2wacca/
├── C2s2Sat.sln
├── README.md
├── LICENSE
└── src/
    ├── C2s2Sat.Core/                 # 纯转换内核（net8.0，零外部依赖）
    │   ├── Models/                   # C2sChart / SatChart / ConvertOptions / ConvertReport
    │   ├── Parsing/                  # C2sParser（ReadOnlySpan 零拷贝行解析）
    │   ├── Conversion/               # TimingMapper / CoordMapper / SlideAssembler / AirProcessor / LayerAssigner / SatConverter
    │   └── Serialization/            # SatV3Writer（@SAT_VERSION 3 零装箱直写）
    └── C2s2Sat.App/                  # WinForms 可视化窗口 + CLI 入口（net8.0-windows）
        ├── Program.cs
        └── MainForm.cs
```

---

## 七、开源协议

本项目基于 [MIT License](LICENSE) 开源。
