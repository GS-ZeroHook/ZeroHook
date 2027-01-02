<div align="center">

<img src="assets/icon-preview.png" alt="ZeroHook logo" width="96">

# ZeroHook

**Stop overlays and background bloat from hooking into your games.**<br>
No background app, no tray icon, 100% reversible.

[![Release](https://img.shields.io/badge/dynamic/regex?url=https%3A%2F%2Fgithub.com%2FGS-ZeroHook%2FZeroHook%2Freleases.atom&search=releases%2Ftag%2Fv(%5B0-9.%5D%2B)%22&replace=%E1%B4%A0%241&label=release&style=for-the-badge&color=16a34a)](https://github.com/GS-ZeroHook/ZeroHook/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/GS-ZeroHook/ZeroHook/total?style=for-the-badge&color=16a34a)](https://github.com/GS-ZeroHook/ZeroHook/releases)
[![Stars](https://img.shields.io/github/stars/GS-ZeroHook/ZeroHook?style=for-the-badge&color=16a34a)](https://github.com/GS-ZeroHook/ZeroHook/stargazers)
[![Discord](https://img.shields.io/discord/1296187754979528747?label=Ultraplace&logo=discord&logoColor=white&style=for-the-badge&color=16a34a)](https://discord.gg/ultraplace)

[Download](https://github.com/GS-ZeroHook/ZeroHook/releases/latest) · [Quick Start](#quick-start) · [Benchmarks](#benchmarks) · [Features](#features) · [What It Blocks](#what-zerohook-blocks) · [Undo Everything](#undo-everything) · [Notes](#important-notes) · [Documentation](docs/ZeroHook-Documentation.pdf)

**Only available on GitHub and in [RHI](https://github.com/RankFTW/RHI)**

</div>

![A tour through ZeroHook's eight tabs: Bloat & Overlay Blocker, Tools, FPS & Latency Check, Live DLL Hooks, Interrupt Affinity, PC Health Check, Defender Exclusions and Windows Errors](assets/preview-tour.gif)

<details>
<summary><b>More screenshots</b>: all 8 tabs and 25+ windows (click to show them)</summary>

<blockquote>

<details>
<summary><b>Bloat &amp; Overlay Blocker: every option and window</b> (click to show the screenshots)</summary>

**The first tab**

![ZeroHook Bloat &amp; Overlay Blocker](assets/preview.png)

**First start, and what you want to keep**

![ZeroHook first start and the question what to keep](assets/preview-first-launch.png)

**Windows tweaks**

![ZeroHook Windows tweaks](assets/preview-tweaks.png)

**Power plan**

![ZeroHook Power plan](assets/preview-power-plan.png)

**CFG &amp; Core isolation, for the whole system or per game**

![ZeroHook CFG &amp; Core isolation](assets/preview-security.png)

**RGB protector**

![ZeroHook RGB protector](assets/preview-rgb.png)

**Game Mode list, Game launchers, Controllers**

![ZeroHook Game Mode list, Game launchers and Controllers](assets/preview-games.png)

**OC / UV &amp; GPU tools**

![ZeroHook OC / UV &amp; GPU tools](assets/preview-oc-tools.png)

**Overlay status, Steam Fossilize**

![ZeroHook Overlay status and Steam Fossilize](assets/preview-overlays.png)

**Exclusions List, Restore Selected**

![ZeroHook Exclusions List and Restore Selected](assets/preview-lists.png)

</details>

<details>
<summary><b>Tools</b> (click to show the screenshots)</summary>

**The Tools tab**

![ZeroHook Tools tab](assets/preview-more-tools.png)

**Overlay &amp; app FPS cost**

![ZeroHook Overlay &amp; app FPS cost](assets/preview-fps-cost.png)

**Shader Cache, NVIDIA App DLSS, Disk Writes, Change History**

![ZeroHook Shader Cache, NVIDIA App DLSS, Disk Writes and Change History](assets/preview-tools.png)

</details>

<details>
<summary><b>Live DLL Hooks</b> (click to show the screenshots)</summary>

**Ready view**

![ZeroHook Live DLL Hooks — Ready](assets/preview2.png)

**Watching a running game**

![ZeroHook Live DLL Hooks — Watching a game](assets/preview3.png)

</details>

<details>
<summary><b>FPS &amp; Latency Check</b> (click to show the screenshots)</summary>

**Ready**

![ZeroHook FPS &amp; Latency Check (ready)](assets/preview8.png)

**60 s results overview**

![ZeroHook FPS &amp; Latency Check (results)](assets/preview9.png)

**The rest of the results**

![ZeroHook FPS &amp; Latency Check (charts, drivers, timer and CPUs)](assets/preview-check-charts.png)

**Frame-time graph**

![ZeroHook FPS &amp; Latency Check (frame-time graph)](assets/preview-check-graph.png)

**Two past checks side by side: the same scene of the Wukong benchmark with its Cinematic and its High preset**

![ZeroHook FPS &amp; Latency Check (two past checks compared)](assets/preview-check-compare.png)

**Share, Past checks and your own hotkey**

![ZeroHook FPS &amp; Latency Check (Share, Past checks and hotkey)](assets/preview-check-share.png)

**How it works (technical details)**

![ZeroHook FPS &amp; Latency Check (How it works)](assets/preview-check-how-it-works.png)

</details>

<details>
<summary><b>Defender Exclusions</b> (click to show the screenshot)</summary>

![ZeroHook Defender Exclusions](assets/preview4.png)

</details>

<details>
<summary><b>Interrupt Affinity &amp; Live Interrupts</b> (click to show the screenshots)</summary>

**Interrupt Affinity**

![ZeroHook Interrupt Affinity](assets/preview5.png)

**Core Chart, Live Interrupts &amp; DPCs, the test in your game**

![ZeroHook Core Chart, Live Interrupts &amp; DPCs and the test in a game](assets/preview6.png)

**MSI Mode &amp; Interrupts**

![ZeroHook Interrupt Affinity — MSI Mode &amp; Interrupts](assets/preview10.png)

</details>

<details>
<summary><b>PC Health Check</b> (click to show the screenshot)</summary>

![ZeroHook PC Health Check](assets/preview7.png)

</details>

<details>
<summary><b>Windows Errors</b> (click to show the screenshot)</summary>

![ZeroHook Windows Errors](assets/preview11.png)

</details>

<details>
<summary><b>Guide, Patch notes, Help &amp; logs</b> (click to show the screenshot)</summary>

![ZeroHook Guide, Patch notes and Help &amp; logs menu](assets/preview-guide.png)

</details>

</blockquote>

</details>

---

ZeroHook is a free, open-source PowerShell utility for Windows 10 and 11 that finds and blocks third-party overlay DLLs, Vulkan implicit layers, Xbox Game Bar capture, telemetry, and the RGB, motherboard and other vendor software that keeps running in the background while you play (and yes, your RGB lighting still works with the **RGB protector** setting). It also shows you, live, which hook DLLs are actually loaded inside a running game or program, measures DPC/ISR interrupt latency and your game's frame times (**FPS & Latency Check**), checks your gaming PC's setup in the read-only **PC Health Check**, has a [Tools](#tools) tab for the rest (mouse polling rate, network lag, USB ports, drivers, what writes the most to your drives, power plan, Windows tweaks and more), explains your PC's crashes and driver errors in plain words, and can add your games to Windows Defender's exclusions.

- **Smoother frame pacing and better 1% and 0.1% lows:** no overlay hooks interfering with your game's presentation thread, no RGB or motherboard app polling sensors, and no random background CPU spikes while you play — so frame pacing and lows can still improve even in GPU-bound games, and steadier frame times can also help reduce VRR flicker on OLED and VA monitors. In the [benchmarks](#benchmarks) below, 1% lows went up 4–8%, 0.1% lows 7–16% and average FPS up to 8%, and freeing up to 1.3 GB of VRAM can stop constant stuttering in games hitting a card's VRAM limit.
- **More free RAM:** about 2 to 7 GB more at idle on PCs with 16 to 64 GB of RAM (6.8 GB median / 7.2 GB at 5 minutes on a 64 GB desktop). How much you get depends on what's installed (RGB suites, motherboard software, launchers, Widgets, Copilot); see the [benchmarks](#benchmarks).
- **Less background work for the CPU and GPU:** fewer hidden web apps (Microsoft Edge WebView2) using the GPU next to your game, and far fewer background wake-ups interrupting your CPU. In the 5-minute idle [time-lapse](#benchmarks), Vanilla kept spiking to 11–24% CPU (8% median, 5.37 GHz boost) and ended at 228 processes, while ZeroHook stayed at 0–4% CPU (0% median) and ended at 101 processes, with less than half the threads and handles.
- **Faster startup:** with fewer services, startup apps and tasks starting with Windows, your PC should boot up faster. How much depends on what's installed.
- **Overlays stay out, even the ones that are "off":** Steam, Discord, NVIDIA and other overlays that load into games while switched off in their own settings are blocked at the file level, and Auto-Run blocks again whatever an update puts back. The NVIDIA telemetry that DLSS brings along can be blocked too.
- **Helps you find out why a game stutters:** the [FPS & Latency Check](#fps--latency-check) measures your game's FPS, lows and stutters while you play, and says what fits each stutter best: shaders being compiled, full video memory, loading from the disk, another program, a driver or the game itself.
- **Checks your PC's setup for you:** [PC Health Check](#pc-health-check) looks at more than 20 things that matter for games, from RAM speed and monitor settings to what anti-cheats ask for, and it changes nothing on your PC. The [Tools](#tools) tab adds a mouse polling check, a network lag check, a map of your USB ports and a list of your drivers and firmware.
- **Easy to undo:** blocking never deletes or edits a file, and Restore Everything puts back everything ZeroHook blocked. A few tools, such as Interrupt Affinity, have their own undo button.

<details>
<summary><b>What ZeroHook's lists name</b>: 65 overlay and capture hooks, the Vulkan layers of 16 overlays and recorders and one mod, background software from over 40 vendors, 138 settings, 11 game launchers, 27 optional Windows tweaks and more</summary>

- **65 overlay and capture hooks from 12 apps:** Steam, Discord (including Discord Phoenix's `discord_clips.exe`), Epic Games (EOS), EA (Origin), Ubisoft Connect, GOG Galaxy, Overwolf, OBS and Streamlabs, Medal, RivaTuner (RTSS), NVIDIA and AMD, plus an FPS counter and DualSense controller tools.
- **The Vulkan layers of 16 overlays and recorders:** Steam, Discord, Epic, OBS, Medal, Overwolf, RTSS, Razer, GOG Galaxy, EVGA Precision X1, CapFrameX (left on while CapFrameX is set to draw its overlay inside the game), Bandicam, PlayClaw, iTop Screen Recorder, FPS Monitor and Mirillis Action. And of one mod: DLSS 5 Vulkan Bridge, which is loaded into every Vulkan game (untick it under **What to block** if you play one with it).
- **Steam Fossilize & Steam web helper:** Steam's shader-recording Vulkan layer and its DLLs, plus Steam's two Chromium web-view hardware-acceleration settings (`GPUAccelWebViewsV3`, `H264HWAccel`; smooth scrolling is left alone), both on by default.
- **Xbox Game Bar and Game DVR:** background recording, Game Bar's 'Show tips when I start a game' startup popup, the controller's Xbox button opening Game Bar over your game, and Game Bar (plus Windows 11's Edge Game Assist widget) starting on its own in the background if you tick it. Game Bar itself stays installed (`Win+G` still works), AMD's 3D V-Cache / PPM services aren't touched, and dual-CCD Ryzen core parking keeps working. Windows Game Mode is never touched.
- **NVIDIA and AMD extras, if you tick them:** the NVIDIA telemetry library that DLSS loads into games, RTX Dynamic Vibrance's AI colour filter, and AMD Software (Adrenalin) starting with Windows.
- **Background software from over 40 vendors:** RGB, peripheral and motherboard apps (MSI Center, ASUS Armoury Crate, Corsair iCUE, Gigabyte Control Center, ASRock Polychrome, Razer Synapse, Logitech G HUB, SteelSeries GG, Kingston FURY CTRL, HyperX NGENUITY, Turtle Beach Swarm II, OpenRGB, SignalRGB, and NZXT CAM if you tick it), cloud storage (OneDrive, Dropbox, Google Drive), browsers, Office, Microsoft Teams, Microsoft 365 Companions and the Microsoft Start feed starting at sign-in, Samsung Magician, HP's helper apps, Adobe Creative Cloud and BlueStacks, AI apps (Microsoft Copilot, Gemini, Claude, ChatGPT), telemetry from NVIDIA, Intel, Office, Visual Studio, Firefox, Autodesk, HP, AMD and Windows itself, and background updaters (Edge, Chrome, Firefox, Brave, NVIDIA App, AMD, Intel, Office, Zoom and more) when you tick that option.
- **138 Windows, browser and Steam settings:** Windows 11 AI policies (Recall, Click To Do, the Settings AI agent where Windows supports it, Paint AI, Notepad AI, Windows Copilot 23H2), the Copilot and Microsoft 365 Copilot apps in the background, Widgets and the news feed (including 24H2/25H2 lock-screen, board and background policies and your own lock-screen widgets setting), Phone Link and Cross-Device Resume, the phone panel in the Start menu, DiagTrack ETW boot loggers, Windows Search web/cloud results and highlights, Delivery Optimization P2P sharing, speech model updates, Windows/NVIDIA/Office/Visual Studio telemetry and tips/suggestions/nags (File Explorer, Start with its suggested websites, Settings, Share, lock screen, toast notifications), apps your motherboard's BIOS installs at every start (WPBT), Edge running in the background, Steam web-view acceleration, diagnostic data/log/dump limits, extra files after a crash report, Start app-launch tracking, cross-device cloud clipboard sync, language-list and linguistic telemetry, cloud files in File Explorer's Home, browser AI features (AI model downloads and built-in AI APIs, Gemini and AI Mode in Chrome, Leo in Brave), Edge privacy/shopping/recommendation/default-browser policies, Chrome's 'Make searches and browsing better' (sends the addresses of pages you visit to Google), optional Windows tweaks and more.
- **11 game launchers that start with Windows:** Steam, EA app, Epic Games Launcher, GOG Galaxy, Ubisoft Connect, Riot Client, Battle.net, Rockstar Games Launcher, the Xbox app, Playnite and Discord. You choose which ones.
- **27 optional Windows tweaks (all off by default, reversible):** Fault Tolerant Heap (FTH) off (x64), sleep and power diagnostic logs off, MMCSS background CPU reserve (`20% -> 10%`), Windows 11 Dynamic Lighting off, PCI network adapter (NIC) power-saving off (with exact per-adapter rollback), USB Selective Suspend and USB 3 Link Power Management off (AC power only), PCIe Link State Power Management (ASPM) off (AC power only; not with an Intel Arc card), Storage power-saving off: NVMe latency tolerance `0 ms`, SATA AHCI LPM `Active` and HDD turn-off `Never` (AC power only), Windows Fast Startup off (keeps Hibernate), File Explorer background preloading off (Windows 11), Win32 Long Paths enabled, Taskbar 'End task' button (Windows 11 23H2+), Startup app delay off (Explorer Serialize; best on SSDs, sign-in speed only), Communications audio ducking off (stop Windows lowering game volume by 80% during voice chat), Keep Windows from emptying the DirectX Shader Cache, Mouse acceleration off (Enhance pointer precision), Sticky, Toggle and Filter Keys shortcuts off (the features stay), keyboard layout shortcuts off (Alt+Shift and Ctrl+Shift; Win+Space still switches), Windows Search indexes less (Windows 11 24H2+), driver updates through Windows Update off (documented for Pro, Education and Enterprise), early Windows features off (only where switched on), stay on this Windows release (Windows 11; only by hand, no FPS effect), boot-time kernel logger off (GlobalLogger; only on PCs where other software switched it on), undo leftovers of tweak packs (only where one is set), Windows keeps back less video memory (only by hand; separate graphics cards with 4 GB or more), the Windows Health and Optimized Experiences service only when needed (desktops with Windows 11 24H2+; no FPS effect), and SysMain (SuperFetch) off (SSDs only; mostly 8-16 GB RAM).

</details>

Every item is listed in [What ZeroHook Blocks](#what-zerohook-blocks), and the complete reference is also available as a PDF: [ZeroHook-Documentation.pdf](docs/ZeroHook-Documentation.pdf).

> [!NOTE]
> **No tray icon, no background service. Everything is reversible with one click.**

---

## Quick Start

Open **PowerShell** and run:

```powershell
$p = "$env:TEMP\ZeroHook.exe"; curl.exe -fsSLo $p "https://github.com/GS-ZeroHook/ZeroHook/releases/latest/download/ZeroHook.exe"; if ($LASTEXITCODE -eq 0) { Start-Process $p }
```

To open it again later, tick **Start menu shortcut** under **Settings** at the top right (keeps working after the file in Temp is gone, with one UAC prompt — and you can right-click it in Start to pin it to the taskbar), or download **`ZeroHook.exe`** from the [Releases](../../releases) page and place it in a folder you keep.

<details>
<summary>Prefer to run the plain <code>ZeroHook.ps1</code> script directly? <i>(slower than ZeroHook.exe)</i></summary>

```powershell
$p = "$env:TEMP\ZeroHook.ps1"; curl.exe -fsSLo $p "https://github.com/GS-ZeroHook/ZeroHook/releases/latest/download/ZeroHook.ps1"; if ($LASTEXITCODE -eq 0) { if (([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { powershell -NoProfile -ExecutionPolicy Bypass -File $p } else { Start-Process powershell -Verb RunAs -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$p`"" } }
```

> **Note:** `ZeroHook.ps1` is noticeably slower to launch and open diagnostic tabs than `ZeroHook.exe` (especially with third-party real-time antivirus): there is no instant splash card, and its Win32 helpers compile on demand instead of being pre-compiled inside the exe.

Running the script also gives ZeroHook its own taskbar button and icon, so you can pin it straight to the taskbar or tick **Start menu shortcut** — both keep working after the file in Temp is gone.

</details>

---

## First Run

1. Click **Block Everything** *(recommended)*. It blocks overlay hooks, vendor services, startup apps and background tasks in one go, and you don't have to tick anything first. The first time, it asks which overlays and apps you want to keep (the Steam and Discord overlays, the NVIDIA app, RivaTuner (RTSS), RGB software and more; in a group with several apps, just the ones you use) — click **FPS cost** in that window (or beside **What to block**), or **Overlay & app FPS cost** in the **Exclusions List** or on the **Tools** tab, to see the typical FPS, frame-time and memory cost across **Overlays & hooks** and **Motherboard & background** (sorted with items found **On this PC** first, plus a reminder that turning an overlay off in its own app settings often still leaves its DLL hooking into games). In the same window you can also turn on options that are off by default (**Updaters**, **Browser AI** and others) for the same run; each says what you'd miss. On the very first launch, ZeroHook suggests this in a short welcome window, and after your first Block Everything finishes it offers a polite **Restart later / Restart now** prompt. The options are under **What to block** on the first tab. **NVIDIA telemetry** is fine to tick as long as you don't need to open the NVIDIA app: while it's ticked, the app shows an error instead of opening. Untick it in ZeroHook to open the app again. Leave **AMD Software** unticked if you tune your graphics card in it.
2. **Auto-Run** turns on with it, so your blocks are re-applied automatically after every sign-in; when Steam, Epic Games / Epic Online Services, GOG Galaxy, EA app, Ubisoft Connect or Discord is installed, it also registers a single companion task that re-applies their overlay and Vulkan layer blocks 20 seconds after they start. **Block Everything** and **Block Overlay Hooks Only** turn it on, unless you've turned it off yourself; the card at the top of the first tab says whether it is on. It re-applies the one you used last, so after **Block Overlay Hooks Only** it blocks only the overlay hooks again. If you used **Block Selected** instead and then turn Auto-Run on, ZeroHook asks whether to re-apply only your blocked items (leaving everything else alone) or block everything except your Exclusions List.
3. **Restart Windows** and check that everything still works: RGB lighting, mouse and keyboard software, controllers.
4. Something stopped working? Open **Restore Selected** to bring back just that item, and add it to the **Exclusions List** so it stays unblocked. Or click **Restore Everything** to undo it all. Nothing is deleted, so trying costs you nothing.

Using RGB lighting? Turn on **RGB protector** (for SignalRGB, OpenRGB, MSI, ASUS and Gigabyte); the first **Block Everything** offers it once, when it blocks your RGB apps. Your RGB app stays blocked, sets your lighting at sign-in and closes again, so it isn't polling your hardware while you play, which can help 1% lows. And once it's set up, you can close ZeroHook: it doesn't need to run in the background. **Auto-Run** does its work at sign-in, and with **Install updates automatically** ticked it also updates ZeroHook there and applies any new blocks.

Prefer a lighter touch? **Block Overlay Hooks Only** blocks just overlays, Vulkan layers and Game Bar, and leaves services, startup apps and tasks alone (apart from RivaTuner's own start with Windows), and so does the Auto-Run it turns on. Or open **Block Selected** to pick individual items yourself — turning **Auto-Run** on afterwards lets you choose **Keep only my N blocked items**, and later **Block Selected**, **Restore Selected** and the options you tick or untick update that list automatically. The options under **What to block** (Steam overlay, Steam Fossilize, Steam web helper, AI services, telemetry, Windows extras, WebView2 apps, background updaters, browser AI, privacy, Game Bar background) are explained in the **Guide** and under [Options](#options) below, and unticking one puts back what it changed. Worth knowing before you tick **Updaters**: Chrome, Edge and WebView2 (which many apps use) then no longer update in the background; open the browsers' About page to update Chrome and Edge.

---

## Benchmarks

Each test was run without ZeroHook and with it: built-in game benchmarks, a CapFrameX capture and Task Manager at idle, from my own PCs and from ZeroHook users. One run each unless noted. Gains depend on whether a game is CPU-limited or GPU-limited — see [CPU-bound vs GPU-bound games](#cpu-bound-vs-gpu-bound-games) below (compare Shadow of the Tomb Raider at 1080p vs 4K, and GPU-limited Black Myth: Wukong freeing 1.3 GB of VRAM).

![Windows at idle over time chart: Vanilla vs ZeroHook across 16 snapshots](assets/benchmarks/windows-idle-9800x3d-64gb-timeline.png)

*Windows at idle over time across 16 unmodified Task Manager snapshots per run (`0:01:29`–`0:04:56` uptime, Ryzen 7 9800X3D, 64 GB RAM). Full time-lapse GIF, screenshots and tables below.*

### My benchmarks

| Benchmark | With ZeroHook |
|:--|:--|
| Windows at idle (Ryzen 7 9800X3D, 64 GB) | 7.2 GB less memory in use (-62.6%), 127 fewer processes (6.8 GB / 125 median across 16 shots) |
| Assassin's Creed Valhalla (4K, RTX 5080) | +7.2% average FPS, +8.2% 1% lows, +7.2% 0.1% lows |
| Shadow of the Tomb Raider (1080p, RTX 5080) | +7.8% average FPS, +9.5% GPU 95% FPS, +3.9% CPU Game 95% FPS |
| Shadow of the Tomb Raider (4K, RTX 5080) | +5.6% average FPS, +4.5% GPU 95% FPS |
| Avowed (4K, RTX 5080, CapFrameX capture) | +4.6% average FPS, +8.3% 1% lows, +15.6% 0.1% lows |
| Black Myth: Wukong (4K Full RT, RTX 5080) | 1.3 GB less VRAM used (-11.6%), same 70 FPS average (GPU-limited) |
| Windows at idle (16 GB laptop) | 2.4 GB less memory in use (-23.8%) |

<details>
<summary><h3>Click to see my 7 benchmarks: screenshots and full tables</h3></summary>

Each image shows the same test without ZeroHook (Vanilla, left) and with ZeroHook (right).

#### Windows at idle (Task Manager) — Ryzen 7 9800X3D + NVIDIA GeForce RTX, 64 GB of RAM

![Vanilla vs ZeroHook time-lapse: Windows at idle from 1:30 to ~4:50 uptime](assets/benchmarks/windows-idle-9800x3d-64gb-timelapse.gif)

1:30 to ~4:50 uptime time-lapse (11 uptime-matched pairs from a 16-snapshot run): Vanilla briefly settles around 3:54 (`0%` CPU, `10.8 GB`) before background tasks wake back up at 4:04–4:56 (`11–24%` CPU, `31%` disk, `248` processes); ZeroHook drops to `0%` CPU and `101` processes and stays flat.

![Vanilla vs ZeroHook: Windows at idle (Task Manager), Ryzen 7 9800X3D + NVIDIA GeForce RTX, 64 GB of RAM](assets/benchmarks/windows-idle-9800x3d-64gb.jpg)

Task Manager's CPU page at ~5 minutes after Windows started (the final shot of the 16-snapshot run, full resolution).

|                                           |  Vanilla | ZeroHook |       Difference |
|:------------------------------------------|---------:|---------:|-----------------:|
| Memory in use (of 63.4 GB)                |  11.5 GB |   4.3 GB | -7.2 GB (-62.6%) |
| Processes                                 |      228 |      101 |    -127 (-55.7%) |
| Threads                                   |    4,276 |    1,722 |  -2,554 (-59.7%) |
| Handles                                   |  118,028 |   53,029 | -64,999 (-55.1%) |
| CPU use (at the moment of the screenshot) |      19% |       0% |       -19 points |
| CPU clock speed (at idle)                 | 5.38 GHz | 4.95 GHz |        -0.43 GHz |
| Up time                                   |  0:04:56 |  0:04:41 |   about the same |

**16-snapshot median & range (`0:01:29`–`0:04:56` uptime):** median and (min–max) range across all 16 unmodified Task Manager snapshots per run:

| Metric (16 snapshots each) |     Vanilla median (range) |     ZeroHook median (range) |       Difference |
|:---------------------------|---------------------------:|----------------------------:|-----------------:|
| Memory in use (of 63.4 GB) |        11.2 GB (10.8–11.5) |          4.4 GB (4.3–4.7)   | -6.8 GB (-60.7%) |
| Processes                  |              229 (219–248) |               104 (101–112) |    -125 (-54.6%) |
| Threads                    |        4,579 (4,087–5,454) |         1,931 (1,717–2,676) |  -2,648 (-57.8%) |
| Handles                    | 118,769 (113,504–125,422)  |      55,230 (53,029–63,614) | -63,539 (-53.5%) |
| CPU use                    |     8% (0–24%, avg 9.1%)   |       0% (0–4%, avg 0.7%)   |        -8 points |
| CPU clock speed (at idle)  |      5.37 GHz (5.06–5.41)  |       4.94 GHz (4.88–5.43)  |        -0.43 GHz |

#### Assassin's Creed Valhalla — Ryzen 7 9800X3D + RTX 5080, 4K

![Vanilla vs ZeroHook: Assassin's Creed Valhalla, Ryzen 7 9800X3D + RTX 5080, 4K](assets/benchmarks/assassins-creed-valhalla-9800x3d-rtx5080-2160p.jpg)

3840x2160, Ultra High, borderless, VSync off. The shader cache was cleared before each run, so both runs compiled their shaders fresh. Ryzen 7 9800X3D, RTX 5080 (driver 621.35), Windows 11. Apps in the background: Ubisoft Connect, NVIDIA App, Discord.

|                                  |       Vanilla |      ZeroHook |  Difference |
|:---------------------------------|--------------:|--------------:|------------:|
| Average FPS                      |           125 |           134 |  +9 (+7.2%) |
| 1% low FPS                       |            97 |           105 |  +8 (+8.2%) |
| 0.1% low FPS                     |            83 |            89 |  +6 (+7.2%) |
| Min FPS                          |            65 |            69 |  +4 (+6.2%) |
| Max FPS                          |           345 |           329 | -16 (-4.6%) |
| CPU frame time (avg / min / max) | 8 / 3 / 15 ms | 8 / 3 / 15 ms |        same |
| GPU frame time (avg / min / max) | 8 / 7 / 10 ms | 7 / 7 / 10 ms |   avg -1 ms |
| VRAM used                        |      6,684 MB |      6,684 MB |        same |

#### Shadow of the Tomb Raider — Ryzen 7 9800X3D + RTX 5080, 1080p

![Vanilla vs ZeroHook: Shadow of the Tomb Raider, Ryzen 7 9800X3D + RTX 5080, 1080p](assets/benchmarks/shadow-of-the-tomb-raider-9800x3d-rtx5080-1080p.jpg)

1920x1080, DirectX 12, Custom preset, DLSS Quality, borderless fullscreen, VSync off, HDR on. The shader cache was cleared before each run, so every run compiled its shaders fresh. Median of 3 runs each (middle run shown). Ryzen 7 9800X3D, RTX 5080 (driver 621.35), Windows 11. Apps in the background: Steam, NVIDIA App, Discord.

|                                        |               Vanilla |              ZeroHook |                                                        Difference |
|:---------------------------------------|----------------------:|----------------------:|------------------------------------------------------------------:|
| Average FPS                            |                   281 |                   303 |                                                       +22 (+7.8%) |
| GPU 95% FPS                            |                   242 |                   265 |                                                       +23 (+9.5%) |
| GPU Min FPS                            |                   233 |                   254 |                                                       +21 (+9.0%) |
| GPU Max FPS                            |                   485 |                   534 |                                                      +49 (+10.1%) |
| GPU Average FPS                        |                   293 |                   322 |                                                       +29 (+9.9%) |
| CPU Game FPS (avg / 95% / min / max)   | 412 / 306 / 290 / 580 | 425 / 318 / 303 / 606 | avg +13 (+3.2%), 95% +12 (+3.9%), min +13 (+4.5%), max +26 (+4.5%) |
| CPU Render FPS (avg / 95% / min / max) | 371 / 234 / 216 / 782 | 386 / 238 / 214 / 841 | avg +15 (+4.0%), 95% +4 (+1.7%), min -2 (-0.9%), max +59 (+7.5%)  |
| Frames rendered                        |                43,094 |                46,531 |                                                    +3,437 (+8.0%) |
| GPU Bound                              |                   86% |                   79% |                                                               -7% |

#### Shadow of the Tomb Raider — Ryzen 7 9800X3D + RTX 5080, 4K

![Vanilla vs ZeroHook: Shadow of the Tomb Raider, Ryzen 7 9800X3D + RTX 5080, 4K](assets/benchmarks/shadow-of-the-tomb-raider-9800x3d-rtx5080-2160p.jpg)

3840x2160, DirectX 12, Custom preset, DLSS Quality, borderless fullscreen, VSync off, HDR on. The shader cache was cleared before each run, so every run compiled its shaders fresh. Median of 3 runs each (middle run shown). Ryzen 7 9800X3D, RTX 5080 (driver 621.35), Windows 11. Apps in the background: Steam, NVIDIA App, Discord.

|                                        |               Vanilla |              ZeroHook |                                                         Difference |
|:---------------------------------------|----------------------:|----------------------:|-------------------------------------------------------------------:|
| Average FPS                            |                   125 |                   132 |                                                         +7 (+5.6%) |
| GPU 95% FPS                            |                   110 |                   115 |                                                         +5 (+4.5%) |
| GPU Min FPS                            |                   108 |                   113 |                                                         +5 (+4.6%) |
| GPU Max FPS                            |                   175 |                   190 |                                                        +15 (+8.6%) |
| GPU Average FPS                        |                   126 |                   133 |                                                         +7 (+5.6%) |
| CPU Game FPS (avg / 95% / min / max)   | 401 / 290 / 275 / 548 | 409 / 301 / 290 / 552 |   avg +8 (+2.0%), 95% +11 (+3.8%), min +15 (+5.5%), max +4 (+0.7%) |
| CPU Render FPS (avg / 95% / min / max) | 345 / 229 / 215 / 647 | 353 / 219 / 200 / 723 | avg +8 (+2.3%), 95% -10 (-4.4%), min -15 (-7.0%), max +76 (+11.7%) |
| Frames rendered                        |                19,471 |                20,742 |                                                     +1,271 (+6.5%) |
| GPU Bound                              |                  100% |                  100% |                                                               same |

#### Avowed — Ryzen 7 9800X3D + RTX 5080, 4K, CapFrameX capture

![Vanilla vs ZeroHook: Avowed, Ryzen 7 9800X3D + RTX 5080, 4K, CapFrameX capture](assets/benchmarks/avowed.jpg)

3840x2160, maxed-out settings, DLSS Performance, Frame Generation 3x. Captured with CapFrameX, 60 seconds each, on a Ryzen 7 9800X3D, RTX 5080 and 64 GB of RAM (2x32 GB, 6000 MT/s). Resizable BAR, Windows Game Mode and HAGS on in both runs. The shaders were compiled beforehand with [SCSKiller](https://github.com/BlueHeisenberg/SCSKiller), so both runs used a warm shader cache. Both runs also used [ReLimiter](https://github.com/RankFTW/ReLimiter), a frame pacing and FPS limiter add-on for ReShade.

|                            |  Vanilla | ZeroHook |       Difference |
|:---------------------------|---------:|---------:|-----------------:|
| Average FPS                |    168.4 |    176.2 |     +7.8 (+4.6%) |
| 1% low average FPS         |    133.1 |    144.2 |    +11.1 (+8.3%) |
| 0.1% low average FPS       |     99.9 |    115.5 |   +15.6 (+15.6%) |
| P1 FPS (1% percentile)     |    146.5 |    155.1 |     +8.6 (+5.9%) |
| P0.1 FPS (0.1% percentile) |    116.9 |    131.6 |   +14.7 (+12.6%) |
| Stuttering                 |      0 s |      0 s |             same |
| PC latency                 |  43.7 ms |  41.6 ms |  -2.1 ms (-4.8%) |
| VRAM used (average)        | 11.35 GB | 10.78 GB | -0.57 GB (-5.0%) |

#### Black Myth: Wukong — Ryzen 7 9800X3D + RTX 5080, 4K Full Ray Tracing (GPU-limited)

![Vanilla vs ZeroHook: Black Myth: Wukong, Ryzen 7 9800X3D + RTX 5080, 4K](assets/benchmarks/black-myth-wukong-9800x3d-rtx5080-2160p.jpg)

3840x2160, Cinematic preset, Full Ray Tracing High, DLSS 50, frame generation off, DirectX 12, borderless, using the [Ultra+ mod](https://theultraplace.com/). Ryzen 7 9800X3D, RTX 5080 (driver 621.35), Windows 11. Apps in the background: Steam, NVIDIA App, Discord. Heavily GPU-limited at 4K Full Ray Tracing, so FPS stays the same while blocking overlays and background GPU apps frees 1.3 GB of VRAM.

|                 | Vanilla | ZeroHook |        Difference |
|:----------------|--------:|---------:|------------------:|
| Average FPS     |      70 |       70 |              same |
| Low 5th FPS     |      58 |       58 |              same |
| Minimum FPS     |      54 |       55 |        +1 (+1.9%) |
| Maximum FPS     |      82 |       83 |        +1 (+1.2%) |
| Total VRAM used | 11.2 GB |   9.9 GB | -1.3 GB (-11.6%)  |

#### Windows at idle (Task Manager) — Laptop, 16 GB DDR4-3200, AMD Radeon graphics

![Vanilla vs ZeroHook: Windows at idle (Task Manager), Laptop, 16 GB DDR4-3200, AMD Radeon graphics](assets/benchmarks/windows-idle-laptop-16gb.jpg)

Task Manager's Memory page. Cached memory fills up the longer Windows runs, so it depends on when each screenshot was taken.

|                                           | Vanilla | ZeroHook |        Difference |
|:------------------------------------------|--------:|---------:|------------------:|
| Memory in use (of 15.3 GB)                | 10.1 GB |   7.7 GB |  -2.4 GB (-23.8%) |
| Available                                 |  5.3 GB |   7.7 GB |  +2.4 GB (+45.3%) |
| Committed                                 | 12.0 GB |   8.7 GB |  -3.3 GB (-27.5%) |
| Paged pool                                |  453 MB |   364 MB |   -89 MB (-19.6%) |
| Non-paged pool                            |  437 MB |   401 MB |    -36 MB (-8.2%) |
| Cached                                    |  2.1 GB |   332 MB | depends on uptime |
| CPU use (at the moment of the screenshot) |     10% |       3% |         -7 points |

</details>

### User benchmarks

| Benchmark | With ZeroHook | By |
|:--|:--|:--|
| Assassin's Creed Shadows (4K, RTX 4090) | +8.3% average FPS, +8.1% 1% lows, +7.3% 0.1% lows | Reknok |
| Assassin's Creed Shadows (1440p, RTX 4080, *only a few blocks on*) | +0.8% average FPS, +4.1% 1% lows, +7.9% 0.1% lows | bubthebozo |
| Windows at idle (32 GB PC) | 5.2 GB less memory in use (-44.8%) | a ZeroHook user |

<details>
<summary><h3>Click to see the 3 user benchmarks: screenshots and full tables</h3></summary>

Each image shows the same test without ZeroHook (Vanilla, left) and with ZeroHook (right).

#### Assassin's Creed Shadows — Ryzen 7 9800X3D + RTX 4090, 4K

![Vanilla vs ZeroHook: Assassin's Creed Shadows, Ryzen 7 9800X3D + RTX 4090, 4K](assets/benchmarks/assassins-creed-shadows-9800x3d-rtx4090-2160p.jpg)

Benchmark by Reknok. 3840x2160, Ultra High preset, DLSS Quality, borderless window, VSync off. Ryzen 7 9800X3D, RTX 4090 (driver 621.47), Windows 11.

|                                  |         Vanilla |        ZeroHook |                      Difference |
|:---------------------------------|----------------:|----------------:|--------------------------------:|
| Average FPS                      |              96 |             104 |                      +8 (+8.3%) |
| 1% low FPS                       |              86 |              93 |                      +7 (+8.1%) |
| 0.1% low FPS                     |              82 |              88 |                      +6 (+7.3%) |
| Min FPS                          |              78 |              82 |                      +4 (+5.1%) |
| Max FPS                          |             109 |             116 |                      +7 (+6.4%) |
| Stutter count                    |               0 |               0 |                            same |
| CPU frame time (avg / min / max) | 20 / 18 / 25 ms | 19 / 17 / 24 ms | avg -1 ms, min -1 ms, max -1 ms |
| GPU frame time (avg / min / max) | 18 / 15 / 23 ms | 17 / 15 / 26 ms |            avg -1 ms, max +3 ms |
| VRAM budget                      |        7,743 MB |        7,743 MB |                            same |

#### Assassin's Creed Shadows (*with only a few of ZeroHook's blocks on*) — Ryzen 7 5800X3D + RTX 4080, 1440p

![Vanilla vs ZeroHook: Assassin's Creed Shadows, with only a few of ZeroHook's blocks on, Ryzen 7 5800X3D + RTX 4080, 1440p](assets/benchmarks/assassins-creed-shadows-5800x3d-rtx4080-1440p.jpg)

Benchmark by bubthebozo, who had only a few of ZeroHook's blocks on. 2560x1440, custom preset, DLSS Performance, frame generation off, borderless, VSync off. Ryzen 7 5800X3D, RTX 4080 (driver 621.01), Windows 11. In the ZeroHook screenshot, the brown graph is the game's own overlay of the Vanilla run.

|                                  |       Vanilla |      ZeroHook |      Difference |
|:---------------------------------|--------------:|--------------:|----------------:|
| Average FPS                      |           119 |           120 |      +1 (+0.8%) |
| 1% low FPS                       |            73 |            76 |      +3 (+4.1%) |
| 0.1% low FPS                     |            63 |            68 |      +5 (+7.9%) |
| Min FPS                          |            54 |            60 |     +6 (+11.1%) |
| Max FPS                          |           161 |           157 |      -4 (-2.5%) |
| Stutter count                    |             0 |             0 |            same |
| CPU frame time (avg / min / max) | 8 / 6 / 18 ms | 8 / 6 / 16 ms |       max -2 ms |
| GPU frame time (avg / min / max) | 7 / 6 / 15 ms | 7 / 6 / 15 ms |            same |
| VRAM used                        |      7,246 MB |      6,705 MB | -541 MB (-7.5%) |

#### Windows at idle (Task Manager) — PC with 32 GB of RAM

![Vanilla vs ZeroHook: Windows at idle (Task Manager), PC with 32 GB of RAM](assets/benchmarks/windows-idle-32gb.jpg)

Benchmark by a ZeroHook user. Task Manager's CPU and Memory readings.

|                                           | Vanilla | ZeroHook |       Difference |
|:------------------------------------------|--------:|---------:|-----------------:|
| Memory in use (of 31.6 GB)                | 11.6 GB |   6.4 GB | -5.2 GB (-44.8%) |
| CPU use (at the moment of the screenshot) |      7% |       1% |        -6 points |

</details>

---

## Why ZeroHook?

### "Disabled" overlays can still load into your game
Turning off an overlay in Steam, Discord or another launcher often only hides its interface. The overlay DLL (`GameOverlayRenderer64.dll`, `DiscordHook64.dll`, ...) can still be injected into the game, where it hooks DirectX or Vulkan, sits in the path of every frame, and can add frame-time spikes or input latency. Steam, for one, keeps injecting `GameOverlayRenderer64.dll` into games with its overlay switched off, because the same DLL also carries other Steam features.

GPU software does the same. With the **NVIDIA App** or **GeForce Experience** installed, NVIDIA's capture DLL (`nvspcap64.dll`, or `nvspcap.dll` in 32-bit games) is loaded into your games from the Windows system folder **even when the in-game overlay is turned off** in the app. AMD Software injects its capture DLL (`amddvr64.dll`) in a similar way, and its overlay hook (`amdihk64.dll`) is loaded into games while AMD Software runs, even with AMD's In-Game Overlay switched off. You can see this for yourself in ZeroHook's **Live DLL Hooks** tab.

ZeroHook blocks those files at the Windows permission level, so they **can't be loaded** at all. AMD's overlay hook (`amdihk64.dll`) is only blocked with the **AMD overlay** option, which is off by default on most PCs.

> Blocking NVIDIA's or AMD's capture DLL also turns off their in-game overlay, Instant Replay and in-game recording. Your driver, game settings and performance features (DLSS, Reflex, G-Sync / FreeSync) are not affected.

### DLSS brings NVIDIA telemetry and unused AI plugins along
Even with the NVIDIA overlay blocked, games using DLSS (including Ray Reconstruction and Frame Generation) pull in extra NVIDIA libraries you don't need to play:
- **NVIDIA telemetry (`NvTelemetryAPI64.dll` and its bridge):** loaded directly by the DLSS runtime into your game process. Blocking it keeps DLSS, Frame Generation and Reflex working normally in my tests — the only trade-off is that the NVIDIA App shows an error while this option is ticked (untick it whenever you need to open the NVIDIA App).
- **RTX Dynamic Vibrance (`sl.deepdvc.dll`):** NVIDIA's AI colour-filter plugin, loaded by NVIDIA Streamline games alongside DLSS even when the filter is turned off (and an occasional source of crashes). ZeroHook blocks both the driver's downloaded NGX copy and per-game copies automatically as you install new games, with no impact on the NVIDIA App or DLSS.

Both options are opt-in (off by default), and **Live DLL Hooks** shows whenever a running game has either one loaded.

### Steam Fossilize can cost you every frame
Steam's Fossilize Vulkan layer (`SteamFossilizeVulkanLayer`) loads into Vulkan games — including DirectX games running through DXVK or VKD3D — to record shaders for Steam's shared cache. Normally it only does work when a new shader compiles, which is cheap. Since January 2026, however, Steam can silently turn on an extra per-frame recording mode (`STEAM_FOSSILIZE_PIPELINE_USE_DUMP_PATH`) on a launch, hooking `vkCmdBindPipeline` thousands of times **every frame**. In tests of Valve's Fossilize code on a small test machine, that added **+0.3 to 3.8 ms per frame** and **up to +11 ms** on the slowest 1% of frames (for scale, a full frame at 144 FPS is 6.9 ms; faster multi-core PCs see less, with the same pattern).

ZeroHook blocks both the Fossilize DLLs and Vulkan layer by default, and re-disables the layer 20 seconds after Steam starts. Your graphics driver keeps caching shaders as usual and Steam still downloads its shader pre-caches — only the recording on your PC stops. **Live DLL Hooks** also shows whether Steam turned that per-frame mode on for a running game.

### RGB, fan and monitoring apps hurt your 1% lows
Apps like Corsair iCUE, ASUS Armoury Crate, SignalRGB, MSI Center and NZXT CAM keep running while you play. To animate your lighting and show temperatures, they read sensors and talk to your RAM, motherboard, fans and GPU many times a second. Those reads often go over slow shared connections (the SMBus and the motherboard's embedded controller) or through the GPU driver, and a single read can take milliseconds and briefly hold up the driver or the CPU core your game is using.

Your average FPS barely changes, which is why this is easy to miss. The short stalls show up as **frame-time spikes**: uneven frame pacing, worse 1% and 0.1% lows and microstutter. Testers and vendors have traced stutter to exactly this, from sensor monitoring in iCUE to ASUS's lighting service and RGB sync apps. In How-To Geek's tests, SignalRGB running in the background gave worse 1% and 0.2% lows and less even frame times in several games.

ZeroHook sets these services to Manual and stops the apps starting with Windows, so they don't poll in the background unless you open them yourself. NZXT CAM is only blocked if you tick **Block NZXT CAM**, because it also runs fans and pumps. If your SignalRGB, OpenRGB, MSI, ASUS or Gigabyte lighting resets without its app, the **RGB protector** applies it at sign-in and closes the app again.

> Use an on-screen monitor or GPU tuning app like MSI Afterburner, ASUS GPU Tweak III, EVGA Precision X1, NV-UV Play or HWiNFO? Turning off sensors you don't need (especially GPU power and embedded controller sensors) helps in the same way — and **Tools > OC / UV & GPU tools** offers a 1-click GPU Power percent polling toggle for MSI Afterburner plus opt-in passive sign-in auto-close for Afterburner, GPU Tweak III and Precision X1 so your applied overclock or undervolt stays active with zero background polling. It can close NV-UV Play too, but Play applies game profiles only while it runs: for one static curve, choose **Use as startup profile** in Play and turn its Autostart off instead.

### Hidden web apps and background suites cost RAM, CPU and GPU time
Windows Widgets, Windows Search, the Microsoft Copilot app and the Xbox app keep Microsoft Edge WebView2 (`msedgewebview2.exe`) running in the background, and Microsoft Edge stays loaded after you close it (startup boost and background mode). Each WebView2 app runs its own set of browser processes, including a GPU process, so web pages you never look at keep holding memory and doing GPU work while you play. Add an RGB suite, motherboard software, a few launchers and Windows AI Components Host, which can keep gigabytes of AI models in memory for Recall and Click to Do, and a good part of your PC is busy before the game even starts.

In the benchmarks above, blocking them left **2.4 to 7.2 GB more RAM free** at idle across 16 to 64 GB PCs (6.8 GB median / 7.2 GB at 5 minutes on a 64 GB desktop), and stopped the random 11–24% background CPU wake-ups seen at idle on Vanilla Windows (median CPU use down from 8% to 0%, and 228 processes down to 101 at the end, with under half the threads and handles); how much you get depends on what's installed. It also takes that background work off your CPU and GPU. Edge's startup boost and background mode, Windows AI Components Host and the Copilot app are blocked by default. The **WebView2 apps** option covers Widgets, Search's WebView2 processes and Teams starting with Windows, and the **Game launchers** button the Xbox app and ten more launchers.

### CPU-bound vs GPU-bound games
ZeroHook cuts background CPU work, per-frame overlay hooks, sensor polling and background memory use — not raw GPU shader speed — so what you see depends on where a game is limited:

- **CPU-bound or high-FPS games** (1080p/1440p, competitive shooters, busy open worlds, upscaling without Frame Generation): every overlay hook (`Present()` / Vulkan layer), sensor read and background thread competes directly with the CPU and render thread, so ZeroHook can improve **both average FPS and 1% / 0.1% lows**.
- **GPU-bound games** (4K, heavy ray tracing / path tracing): average FPS gains shrink or disappear because the GPU's shaders are already maxed out — **but** cutting background CPU stutters and removing hooks from the presentation (`Present()`) thread can still help **1% / 0.1% lows and frame pacing**, and keeping injected 4K overlay/capture buffers (Steam, Discord, NVIDIA capture) and background WebView2/GPU apps out of memory frees **VRAM** (up to 1.3 GB in the Black Myth: Wukong test). On GPUs near their VRAM ceiling (especially 8–12 GB cards), that headroom can stop VRAM-spillover stuttering completely.
- **Mid-range & older PCs:** the game benchmarks above were run on high-end systems; on 6-core CPUs, 16 GB RAM or 8–12 GB VRAM systems there is less spare headroom, so freeing CPU, RAM and VRAM can matter even more for 1% / 0.1% lows — though it won't make a GPU-limited PC fast.

Not sure which one your game is? Run the **FPS & Latency Check** while you play it: it tells you whether the CPU, the graphics card or an FPS cap set the pace.

### Less VRR flicker on OLED and VA monitors
VRR brightness flicker on OLED and VA panels happens when frame times swing sharply — making the display's refresh rate jump up and down (or briefly dip into Low Framerate Compensation) and shifting dark-grey gamma for a flash. Because ZeroHook removes background frame-time spikes from overlay hooks, RGB/motherboard sensor polling, background WebView2 GPU apps and, for the games you exclude, Windows Defender scans (and keeps overlays from causing borderless-windowed VRR handoff hiccups), steadier 1% and 0.1% lows can help reduce background-induced VRR flicker. It won't fix flicker caused by the game engine itself (shader compilation, traversal stutters, loading screens or wide GPU-load swings) — pairing ZeroHook with a steady FPS cap your PC can hold consistently helps most there.

### Set it once, forget it
- **Nothing left running:** ZeroHook doesn't sit in the tray using CPU or RAM while you play.
- **Survives updates:** launcher updates can replace overlay files, and Steam, Epic / EOS, GOG Galaxy, EA app, Ubisoft Connect and Discord (including Discord Phoenix's `phoenix-*` builds) can re-enable their Vulkan layers or drop fresh overlay DLLs when they start or self-update. The **Auto-Run** task (turned on by **Block Everything** and **Block Overlay Hooks Only**, or with **Turn on** in the card at the top) re-applies your blocks 60 seconds after each sign-in and skips everything on your Exclusions List (wildcarding versioned folders like `app-*` and `phoenix-*` so exclusions survive updates). It follows your chosen scope: after Block Everything, everything under your ticked options; after Block Overlay Hooks Only, just the overlay hooks; or **selected items only** if you turned Auto-Run on after **Block Selected** and chose to keep only your blocked items (updated automatically by later Block Selected / Restore Selected actions). Turning it off (**Details** beside Auto-Run in the same card) asks first and lists what stops (the launcher relaunch task, RGB protector, OC / UV sign-in auto-close, or sign-in auto-updates if enabled) while keeping your current blocks and any selected-items list saved. When Steam, Epic Games / Epic Online Services, GOG Galaxy, EA app, Ubisoft Connect or Discord is installed, Auto-Run also registers a single lightweight companion task (`ZeroHook_LauncherReapply`, triggered by Windows' Process Creation event for `steam.exe`, `EpicGamesLauncher.exe`, `EpicGamesLauncherUpdate.exe`, `EpicOnlineServicesHost.exe`, `GalaxyClient.exe`, EA app's `EADesktop.exe`, Ubisoft Connect's `upc.exe` and Discord's `Update.exe`, `Discord.exe` and `updater_bootstrap.exe`) that re-applies their overlay/Fossilize DLLs, Vulkan layers and Ubisoft Connect's background update task (when Updaters is ticked) 20 seconds after they start (respecting your Exclusions List and selected-items scope, and self-syncing its triggers when EA app updates to a new versioned folder), so restarting a launcher mid-session, self-updates, or not starting Steam with Windows no longer leaves their overlays or Vulkan layers on. Turning Auto-Run off or running Restore Everything removes it and puts Windows' Process Creation audit policy back the way it was before. If Auto-Run was on and its scheduled task or `%ProgramData%\ZeroHook` copy later disappears unexpectedly (for example if antivirus quarantined it), ZeroHook alerts you at launch with a read-only **Protection history** link to Windows Security so you can review or restore it yourself (ZeroHook never adds itself to antivirus exclusions automatically). To turn the Vulkan layers off again right away, click the small round arrow beside the Vulkan layers in the card at the top (**Reapply Vulkan**).

---

## Features

### Bloat & Overlay Blocker
| What | How it's blocked | Restored to |
|---|---|---|
| **Overlay & hook DLLs**: Steam, Discord, Epic (EOS), EA, Ubisoft, GOG, Overwolf, OBS/Streamlabs, Medal, RTSS, NVIDIA and AMD capture, and more | Adds a *Deny Read & Execute* permission. No file is deleted or edited. | Permission removed |
| **Vulkan implicit layers** (machine-wide and per-user) | Layer marked as disabled in the registry | Enabled |
| **Xbox Game Bar / Game DVR** background capture & startup tips | Capture settings and Game Bar's 'Show tips when I start a game' popup turned off, and the controller's Xbox button no longer opens Game Bar over the game. **Windows Game Mode's switch is never touched**, and its list of games changes only when you click a game, **Remove** or one of the **Add** buttons in the **Game Mode list** window. | The values from before |
| **Vendor services**: MSI, ASUS, Corsair, Razer, Logitech, SteelSeries, Gigabyte, SignalRGB, HP, Samsung, OneDrive, Dropbox, Adobe... (NZXT CAM only if you tick it, since it also runs fan and pump curves) | Set to *Manual* and stopped | The start type it had before |
| **Startup entries & shortcuts** (RGB and peripheral apps, Logitech Download Assistant, LG Monitor App Installer, XboxStat from the old Xbox 360 Accessories, Overwolf, Adobe, OneDrive, Google Drive, Edge, Chrome, Opera and Opera GX auto-launch, Send to OneNote, Office Startup Boost...) | Disabled the same way Task Manager does; shortcuts moved to a backup folder | Enabled / moved back |
| **Vendor scheduled tasks** | Disabled | Enabled |
| **Microsoft Edge in the background**: background mode (keeps running after you close it) and startup boost (starts at sign-in) | Turned off with Microsoft's *Recommended* Edge policies, so you can still turn them back on in Edge's settings. Any policy makes Edge count as managed, which would turn off its Secure DNS, so ZeroHook keeps Secure DNS the way you set it in Edge (automatic, Edge's default, if you never did or more than one Windows account on the PC uses Edge) | Policies removed |

Restore puts each item back the way it was right before ZeroHook first blocked it, and leaves alone what was already off: see [Undo Everything](#undo-everything).

### Options
The options are under **What to block** on the first tab, in the four groups below. Each one applies straight away when you tick or untick it (**Steam Fossilize**, once ticked, with the next Block or Auto-Run), and Block Everything and Auto-Run follow your choices. Unticking puts back only what ZeroHook changed, and the log names what was already that way before ZeroHook and stays. The blocked files of **RTX Dynamic Vibrance**, **AMD overlay**, **NVIDIA telemetry**, **Bonjour** and **Steam Fossilize** are always unblocked, also one ZeroHook has no note for. When an item can't be put back, a red `[NOT RESTORED]` line says how many and how to try again.

| Option | Default | What it does |
|---|---|---|
| *Steam & games* | | |
| **Steam overlay** *(PCs with Steam)* | On | Blocks Steam's in-game overlay (`Shift+Tab`, screenshots, chat, FPS counter) while keeping Steam Input easy to re-enable with one click (untick here, or use **Controllers** / **Exclusions List**; a dash means only Steam Input's 2 DLLs are kept). Untick while playing Steam games with a non-Xbox controller (see [Important Notes](#important-notes)). Steam's own Game Recording may stop working while it's blocked. |
| **Steam web helper** *(PCs with Steam)* | On | Turns off Steam's two Chromium web-view hardware-acceleration settings (`GPUAccelWebViewsV3`, `H264HWAccel`), leaving smooth scrolling alone, lowering `steamwebhelper.exe` GPU and memory overhead. Store, library and chat keep working normally. Untick it if you use Steam's Big Picture mode. |
| **Steam Fossilize** | On | Blocks Steam's shader-recording Vulkan layer (`VkLayer_steam_fossilize`). Steam still downloads its shader pre-caches. |
| **DLSS 5 Vulkan Bridge** *(PCs with this mod's Vulkan layer)* | On | Turns off the Vulkan layer of the mod `dlss5-vk-bridge`. It is loaded into every Vulkan game, not only the one you installed it for, and in games that use DLSS it can run DLSS a second time. Untick it if you play a Vulkan game with DLSS 5 through it: the layer goes on your Exclusions List and is back on at once. |
| **CapFrameX Vulkan layer** *(PCs with CapFrameX 1.9 or newer)* | On | Turns off the Vulkan layer that CapFrameX's installer registers for every Vulkan game, where it is loaded even while CapFrameX is closed. Only CapFrameX's own overlay in Vulkan games needs it: recording works without it. ZeroHook leaves it on by itself while CapFrameX is set to draw its overlay inside the game (CapFrameX in-game), with the box unticked: tick it then to block the layer all the same. When you untick it yourself, the layer goes on your Exclusions List and stays on in any case. Both apply at once. |
| **Game Bar background** | Off | Keeps Xbox Game Bar and Windows 11's Edge Game Assist widget from starting on their own in the background (takes effect after sign-out/restart). `Win+G` still opens it; saves memory, not frames. |
| *Graphics card* | | |
| **NVIDIA telemetry** *(NVIDIA only)* | Off | Blocks `NvTelemetryAPI*.dll` for user apps/games (DLSS keeps working; NVIDIA's own system service keeps access). The NVIDIA app won't open while ticked — untick to open it right away. |
| **RTX Dynamic Vibrance** *(NVIDIA only)* | Off | Blocks NVIDIA's DeepDVC plugin (`sl.deepdvc.dll` and NGX driver copies) that games load with DLSS even when off. DLSS, Frame Generation and Reflex keep working; also prevents DeepDVC-related crashes. **Choose games** next to it allows it in the games you click. |
| **AMD overlay** *(AMD graphics only, not tested yet)* | Off *(on for CPU-only iGPU)* | Blocks `amdihk64.dll` / `amdihk32.dll` (System32, SysWOW64 and driver store). AMD Software keeps running, but its in-game overlay, metrics overlay and recording stop working. Auto-enabled on PCs where AMD graphics is only the CPU's iGPU beside an NVIDIA/Intel card. |
| **AMD Software** *(AMD Software only, not tested yet)* | Off *(on for CPU-only iGPU)* | Stops AMD Software (Adrenalin) starting with Windows while keeping the graphics driver active. Leave off if you tune your GPU in AMD Software; auto-enabled on CPU-only iGPU PCs alongside **AMD overlay**. |
| **AMD External Events** *(desktops with built-in AMD iGPU)* | Off *(on where shown)* | Sets `AMD External Events Utility` (`atieclxx.exe`) to Manual on desktops with an unused AMD iGPU and no display attached to it (never on laptops/handhelds). Once a display is connected to the AMD iGPU, the next ZeroHook start, Auto-Run or Block Everything sets it back. |
| *Windows* | | |
| **Telemetry** | On | Turns off telemetry services, tasks and opt-outs (Windows CEIP/FeatureConfig/AIT/PerfTrack/Install Tracing/tips & banners, NVIDIA, Intel SUR, AMD UEP, Office, Visual Studio, Firefox, Chrome, HP, Lenovo UDC, Canon, Autodesk, AppsFlyer). On Lenovo PCs, Lenovo's own notifications may stop. Full list in [What ZeroHook Blocks](#what-zerohook-blocks). |
| **Privacy** | Off | Turns off optional Windows, Edge and Chrome data sharing (diagnostic data/logs/dumps, extra files after a crash report, ad ID, tailored experiences, feedback, activity history, cloud clipboard sync, cloud files in File Explorer's Home on Windows 11, Edge shopping/Spotlight/default-browser prompts, Chrome's 'Make searches and browsing better'). About privacy, not FPS; Windows Insiders should leave it off. |
| **Windows extras** | On | Turns off Windows telemetry (`DiagTrack` + its ETW boot loggers), Compatibility Appraiser (`MareBackup`), disk diagnostic tasks, Phone Link / Cross-Device Resume in the background, the phone panel in the Start menu (your phone stays linked), Power Automate at startup, and Bing web/cloud search & highlights in Windows Search. |
| **WebView2 apps** | On | Stops hidden background Edge WebView2 apps: Widgets (taskbar, lock screen & background), Windows Search's WebView2 processes, and Teams, Microsoft 365 Copilot / Companions and Start feed at startup. WebView2 stays installed so apps you open work normally. |
| **Office push** *(PCs with Microsoft Office)* | Off | Disables `\Microsoft\Office\Office Background Push Maintenance` (`opushutil.exe`). Word, Excel and PowerPoint keep working; desktop comment/alert push notifications may stop while ticked. |
| *AI & other programs* | | |
| **AI services** | On | Sets Claude, ChatGPT (Codex) and Windows AI Components Host services to Manual, stops AI apps starting with Windows, turns off Office AI maintenance tasks, and uses Windows 11's own policies to turn off Recall (unless it has saved snapshots, which Windows would delete), Click To Do, the Settings AI agent (where Windows supports it), Paint AI, Notepad AI and Copilot background execution. Chat and Office keep working. |
| **Browser AI** | Off | Stops Chrome, Edge and Brave downloading on-device AI models (Chrome's Gemini Nano is ~4 GB), and turns off Chrome's and Edge's built-in AI web APIs (`BuiltInAIAPIsEnabled = 0`), Gemini and AI Mode in Chrome, and Leo in Brave, and looks after the browsers' Secure DNS, which policies would switch off. Saves disk space and memory, not frames. Chrome's and Brave's settings are only set on PCs that have the browser. |
| **Updaters** | Off | Turns off browser, driver and app background updaters (Edge, Chrome, Firefox, Brave, Opera, Vivaldi, NVIDIA App, AMD, Intel, Office, Overwolf, Zoom and more), Windows Update P2P sharing (Delivery Optimization), BIOS-installed apps (WPBT), auto-installed device companion apps and daily speech model checks. Full list in [What ZeroHook Blocks](#what-zerohook-blocks). |
| **Bonjour** *(PCs with Apple Bonjour)* | Off | Blocks `mdnsNSP.dll` so Windows stops loading Bonjour's `.local` name-lookup DLL into games. iTunes, iCloud and Bonjour printing keep working. |

- **Exclusions List:** items you tick are never blocked. What is already on it is listed at the top, in the card **On your list**. The first **Block Everything** on a PC asks which overlays and apps to keep and puts them here; **Overlay & app FPS cost** in this window (also **FPS cost** beside **What to block**, and in **Block Selected**, **Restore Selected** and on the **Tools** tab) shows ballpark FPS, frame-time and memory cost across **Overlays & hooks** and **Motherboard & background** — sorting apps found on your PC first under **On this PC** (with `(N on this PC)` tab counts) and reminding you that switching an overlay off inside its own app often still leaves its DLL hooking into games. Once you have compared two checks of the same game, its first card shows the difference you measured yourself (see **FPS & Latency Check** below). Keeping an app's startup entry also keeps that app's services, so it doesn't ask for admin permission at every start, and keeping RivaTuner's (RTSS) hook DLLs keeps its start with Windows. A switch shows `All`, `On your list`, `Blocked` or `Still on`, a box beside it one type (`Overlays & Vulkan`, `Services`, `Startup`, `Tasks`, `Settings`), and the quick selects tick a whole group with one click (RGB & peripherals, controllers, Steam and Discord overlays, recording & streaming, FPS counters, cloud storage, AI assistants, updaters, Edge and AMD Software; only the ones that find something on your PC). The groups fold, a line counts your changes, with **Reset**, and `Esc` clears the search and the filters before it closes the window.
- **Block Selected:** block only the items you tick, out of the ones that are still active, with a switch for `All` and `Ticked`, and the same types, quick selects and groups that fold. Items on your Exclusions List and the items of options you haven't ticked aren't listed. It doesn't turn Auto-Run on by itself; if you turn **Auto-Run** on afterwards, ZeroHook lets you choose **Keep only my N blocked items** (and later Block Selected, Restore Selected and the options you tick or untick update that list automatically).
- **Restore Selected / Restore Everything:** put single items or everything ZeroHook blocked back the way it was before, with a switch for `Blocked`, `Was off` (items that were already off before ZeroHook) and `All`, and the same types, quick selects and groups that fold. What was already off before ZeroHook is left alone unless you tick it yourself.
- **The card at the top:** a big number and one sentence say how things are, such as *254 blocked: Everything is blocked* or *3 still on: Almost everything is blocked*. When something is on, it says what, **Show them** lists only that, and **Choose what to block** above that list opens **Block Selected**. Under it are the numbers: overlay hooks, Vulkan layers, services, startup entries, settings, and what you kept on purpose. Click a number to see only those items in the list, and click it again for everything; the last one, what you kept on purpose, opens the **Exclusions List**. The small round arrow beside the Vulkan layers is **Reapply Vulkan**. Below the numbers, one line says whether **Auto-Run** is on and what it covers (from your first Block on), with **Turn on** while it is off, and **Details**, which opens its page: when it runs, what it did last, what to know for your next sign-in (only when there is something), and the button to turn it off. Items on your Exclusions List and unticked options aren't counted.
- **Overview & Activity log:** the list has one line per program: how many items ZeroHook found, how many of its processes run, and a green tick when everything is as you wanted. A few amber words show what isn't (`2 still on`). Gray words are your own choice: `1 kept` is on your **Exclusions List**, and `Starts with Windows` is a launcher you haven't ticked. Click a program to see all its items, folders and tips, and go back with **All items** or `Esc`. Pick a program in the box beside the search, or press `Ctrl+F` and type to search all items. **Activity log** shows the same items as plain text, and after a Block or Restore what it did, line by line (what Auto-Run did is in the **Change History**). **Show all**, there while the log is filtered or shows one action, shows all of it again. Block and Restore stay on the list and leave a notice with a **View log** button. **Full Rescan** scans everything again, your game libraries and the programs running now included.
- **What came back, and what Auto-Run blocked:** when an app, driver or Windows update switched something on again that ZeroHook had switched off, the card at the top names it the next time you open ZeroHook (*3 items are on again*), and **Show them** lists it. **Block Selected** has a **Came back** quick select for these items. When you block only some items by choice, a notice above the list says it instead, with **Review**. Close it with its X and it stays quiet about the same items, until they come back another time. When Auto-Run blocked something that ZeroHook had never blocked on your PC before, a notice names it once, with a button to the **Change History**.
- **Overlay status:** a link in the card **Running now**. It shows, per app, which overlay DLLs were found and whether each is blocked, excluded or optional (AMD's overlay hook and Steam's Fossilize layers are left alone, and counted apart, until you tick their option), and an Xbox Game Bar card: whether its recording is off, whether it may run in the background, and whether it's running now.
- **Running now:** the card with the watched programs that are open right now (in a low window, the link **Running apps** above the list). An amber sign shows only when one of them needs a look (such as Afterburner GPU Power percent polling, two hardware monitors running together, RTSS running while its hooks are blocked, or `discord_clips.exe` capturing in the background). A click lists the overlay, RGB, cloud and monitoring programs that are running, the ones with a warning first (Steam, Discord — including live Phoenix Clips / Game Overlay checks with a 1-click **[Set Clips Off in Discord]** / **[Restore Discord Clips]** fallback link, a note that Discord Phoenix raises its own GPU priority to Realtime while you screen share (Go Live), which can cost some FPS in GPU-bound games and has no Discord setting, and legacy Electron Hardware Acceleration checks — NVIDIA Overlay, NZXT CAM, SteelSeries GG, AMD Ryzen Master, MSI Afterburner, `mVolt+`, ASUS GPU Tweak III, EVGA Precision X1, NV-UV Play, Silicon Tuner, FanControl, Argus Monitor, hardware monitors such as HWiNFO/HWMonitor/GPU-Z/AIDA64, the Xbox app, HP's ad notifications ...), many with a tip on how to stop or tune them. For **MSI Afterburner**, ZeroHook reads `Profiles\MSIAfterburner.cfg` and offers a one-click **[Disable Power percent]** / **[Restore Power percent]** link if GPU Power percent polling is active, plus an inline **[Auto-close at sign-in]** toggle. **ASUS GPU Tweak III**, **EVGA Precision X1** and **NV-UV Play** also show inline **[Auto-close at sign-in]** toggles (with Power Detector+ / OSD warnings for GPU Tweak III and UV Pilot / DCC / Stabilizer notes for NV-UV Play). For **mVolt+**, ZeroHook never kills it and instead points to mVolt+'s built-in *Apply startup profile, then exit* setting (noting that custom fan curves need `Fan Curve Editor > Controller` set to `GPU` instead of `mVolt`). ZeroHook doesn't close open programs here on its own.
- **Game library detection:** finds Steam libraries on any drive, plus Epic, GOG, EA, Ubisoft, Battle.net, Rockstar and Xbox games. Steam tools that aren't games, such as 3DMark, Borderless Gaming, Lossless Scaling, Wallpaper Engine, SteamVR, VR utility overlays (OVR Advanced Settings, XSOverlay, OyasumiVR, VRCFaceTracking) and Game Compressor, are left out. The list is remembered between launches, so ZeroHook opens about twice as fast.

### Tools
Every tool that has no tab of its own, in four groups, with a search (`Ctrl+F`, then type what it is about: mouse, disk, power). Each tile says what the tool is for and what is set there now, such as `3 on`, `auto-close` or `2 connected`: green is in use, amber is worth a look, a gray word such as `3 ticked` means that you ticked them in the tool but none of them is applied right now (for example after **Restore Everything**), and **NEW** marks a tool that came with this version until you open it. Opening a tool changes nothing on your PC. Eight of them are also in the **Tools** card on the first tab: Windows tweaks, Power plan, RGB protector, Game launchers, Game Mode list, CFG & Core isolation, Controllers and OC / UV & GPU tools.

- **Find a problem.** These measure and explain, and change nothing:
  - **Network Lag Check:** tells you whether lag in online games starts at home or behind your router. It pings your router and two public addresses side by side, for 1 minute or for 10 while you play, and also shows when this PC's own downloads raise your ping. When most of that was Windows' own download service (updates, Microsoft Store, Xbox app), it says so and links to its speed limits. Nothing is sent before you click **Start check**, no network setting is changed, and the copied result has no addresses or network names.
  - **Mouse Polling Check:** shows how many times a second your mouse really reports (125 to 8,000 Hz), whether it keeps that rate in fast movements, and whether it pauses. You move it in quick circles for 10 seconds. When there are pauses, it says what to try, and also when it was the PC that was late and not the mouse. **Test buttons** counts your clicks for 15 seconds and shows whether a button clicks twice on one press. It reads only the mouse, only while its window is in front and a test runs, and keeps only the result, in ZeroHook's log on your PC.
  - **USB Port Map** (also linked from PC Health Check's **Mouse & controller USB** card and the **Interrupt Affinity** tab): read-only live map of every USB host controller (**CPU-direct** vs **Chipset**, MSI/Interrupt Affinity state, and free port counts), connected devices grouped under hubs, negotiated link speeds (flagging USB 3 devices that run slow, but not the hubs themselves), and live `Awake (D0)` / `Suspended (D2)` / `Off (D3)` power states. Plugging in or moving a USB device while open flashes it green with a 1-line verdict on which controller it landed on; uses cached queries so idle devices are never woken, and hides serial numbers and personal phone or Bluetooth names.
  - **Drivers & Firmware** (also linked from PC Health Check's **Device drivers** card): lists your graphics, chipset, network, Wi-Fi, Bluetooth and sound drivers with version and date, your SSDs' firmware, your BIOS and your monitors, and says something only when there is a reason, such as a driver with a known fault, a device without a driver, or an SSD whose maker fixed a serious problem. **Check for newer versions** compares GeForce and Radeon drivers and AMD Chipset Software with a small list that I keep in this repository. ZeroHook never downloads or installs a driver: the buttons open the maker's own page.
  - **Disk Writes:** shows which programs write the most to your drives since start and over the last minute (projected per hour and per day), plus per-drive SMART wear, lifetime/session writes and temperature, and for NVMe drives errors they couldn't correct and time they were too hot. Flags programs that keep writing `>= 20 GB/day` (not the usual heavy writers such as browsers, Steam and Windows itself) and the autumn 2026 high-write bugs in NVIDIA `621.14`/`621.24`, AMD `26.10.1`/`26.10.2` and NVIDIA App `11.0.9`. Nothing is measured while closed; includes **Copy**.
  - **Overlay & app FPS cost:** what overlays and background apps typically cost in FPS, frame time and 1% lows. The first card shows what you measured yourself with two checks of the same game; the others are typical ranges from independent testing and community captures, not measured on your PC.
  - **What changed?** (also behind the button of that name in **PC Health Check**): for "my games ran better last week". It lists by day what was updated, installed or set differently on your PC in the last 30 days: graphics and other drivers, Windows updates, Core isolation, programs, Steam games and what ZeroHook itself changed. Nothing has to be saved beforehand, because Windows notes most of it by itself. ZeroHook also compares each PC Health Check with the ones before it and shows the cards that looked different and a new BIOS. If you kept FPS & Latency Checks of a game from different days, it also says whether the game ran slower, faster or about the same. Read-only, with **Copy list**.
- **More FPS, less latency:**
  - **Windows tweaks** (none on by default): 27 optional, reversible tweaks grouped into **Latency & Power**, **Windows & QoL** and **Windows Update** with search, filter chips and live status (FTH off, sleep and power logs, MMCSS, Dynamic Lighting, NIC/USB/PCIe ASPM/Storage power saving, Fast Startup, Long Paths, End task, audio ducking, DirectX Shader Cache retention, mouse accel, Sticky Keys shortcuts, keyboard layout shortcuts, Search indexing, drivers through Windows Update, stay on this Windows release, early Windows features, GlobalLogger, leftovers of tweak packs, video memory, Windows Health and Optimized Experiences service, SysMain). See the [full 27-tweak table below](#what-zerohook-blocks).
  - **Power plan** (nothing changed by default): compares your power plan's settings with the numbers Windows and your CPU's maker have for your CPU, lets you switch to the **ZeroHook plan** (single-CCD desktop Ryzens; Intel desktops after a comparison in your game) or **Balanced + Best performance**, and includes **Compare in my game** to measure real vs chance differences.
  - **CFG & Core isolation** (off by default): optional system-wide switches for Control Flow Guard (CFG) and Core isolation (Memory integrity / HVCI & VBS), with clear FPS vs security/anti-cheat trade-offs (Riot Vanguard, FACEIT) and exact rollback. Block Everything and Auto-Run never touch these.
  - **OC / UV & GPU tools** (off by default): opt-in passive sign-in auto-close during Auto-Run for **MSI Afterburner** (plus 1-click **Disable / Restore GPU Power percent polling**), **ASUS GPU Tweak III** and **EVGA Precision X1** so overclocks/undervolts stay active with zero background polling, and for **NV-UV Play** (it applies game profiles only while it runs; for one static curve, use its own **Use as startup profile** with its Autostart off), plus live guidance for `mVolt+`, Silicon Tuner, FanControl, ThrottleStop and hardware monitors.
  - **NVIDIA App DLSS** (only on PCs with the NVIDIA App): stops the NVIDIA App resetting DLSS presets/versions on non-whitelisted games by clearing `Disable_*_Override` flags in `ApplicationStorage.json` and `fingerprint.db` with automatic backup, `fingerprint.db` Read-Only lock, 1-click **Unlock for driver update**, and **Restore defaults** (leaves unrecognized files untouched). Its tile shows **Limits off**, **Partial**, **Unlocked**, **Limits are back** when the NVIDIA App has set them again, or **Driver updated** when the GPU driver changes while locked, and **Drivers & Firmware** shows a 1-click unlock reminder next to **NVIDIA Graphics** while `fingerprint.db` is Read-Only.
  - **Shader Cache:** safely clears DirectX, NVIDIA, AMD and Intel game shader caches on demand (plus optional unticked NVIDIA Compute & OptiX and Steam caches — skips locked files and reparse points, never touches game saves/configs). Lets you clear only caches of uninstalled programs, shows NVIDIA's size limit and AMD's setting, and includes the tick box to keep Windows from emptying the DirectX Shader Cache automatically.
- **Control what runs:**
  - **Game launchers** (none by default): pick which of 11 game launchers shouldn't start with Windows (Steam, EA, Epic, GOG, Ubisoft, Riot, Battle.net, Rockstar, Xbox, Playnite, Discord). Games still open their launcher when launched; see [all 11 launchers below](#what-zerohook-blocks).
  - **RGB protector** (off by default): keeps your RGB apps blocked while letting Auto-Run launch selected apps at sign-in to apply lighting and close them again (`MSI Mystic Light`, `SignalRGB`, `ASUS Armoury Crate / Aura`, `OpenRGB`, `Gigabyte RGB Fusion / Control Center`). Includes **Test now** and per-app guidance for iCUE, G HUB, Synapse and NZXT CAM.
  - **Controllers:** checks connected gamepads, verifies Windows controller services (`XboxGipSvc`, `GameInputSvc`) are healthy, toggles Steam Input DLLs (2 core DLLs by default, optional 4 Vulkan overlay hooks) and the Xbox button shortcut independently, detects companion apps, and checks AC USB power saving.
  - **Game Mode list** (nothing added by default): manages Windows' per-account game list (same as *Remember this is a game* in Game Bar) with search, **Add all**, **Add a program (.exe)** and **Remove not installed** — most helpful on dual-CCD Ryzen 9 CPUs so AMD's driver keeps games on one CCD.
- **Backup & reports:**
  - **Change History:** what ZeroHook changed in the last 180 days, grouped by date and searchable, with **Open raw log**.
  - **Export / import profile:** your choices for a new PC or a friend. **Export Profile** and **Import Profile** save or load them as portable JSON with `%USERPROFILE%` normalized; before anything changes, it names what the file turns on and off on this PC and says how many of your own Exclusions List entries it takes off, and what a profile turns off is put back.
  - **Save Report** (also under **Help & logs**): one masked file for a bug report, with the whole log, the last three Auto-Runs, a self-check of ZeroHook's own installation and a timeline of the last 14 days.
  - **Share System Scan** (also under **Help & logs**): helps me add bloat and hooks I have never seen. It saves a privacy-masked zip of services, running programs, installed apps, tasks, startups, injectors, drivers, 30-day Windows errors, hardware summary, PC Health Check's results and options. ZeroHook's own report can go into the same zip, so one file is enough when something doesn't work. Installed games from the stores ZeroHook knows are only counted, but a game that is open during the scan, or that crashed in the last 30 days, is named. You can cancel it while it runs.

<details>
<summary><b>More details on RGB protector, Power plan, CFG &amp; Core isolation, Game Mode list and OC / UV &amp; GPU tools</b></summary>

- **RGB protector details:** closes orphaned ASUS Aura HAL helpers (`Aac3572MbHal_x86` / `extensionCardHal_x86`) after `LightingService` stops without touching fan/AIO/ROG Ally/GPU tools, and re-blocks any service/task/startup entry an RGB app re-enables (ASUS Armoury Crate, GIGABYTE Control Center). Offers **[Move to RGB protector]** for RGB apps already on your Exclusions List. Explains why other apps aren't started: **ASRock Polychrome**, **Kingston FURY CTRL** and **G.SKILL Trident Z Lighting** don't need it; **Logitech G HUB** works via On-Board Memory Mode (with Windows Dynamic Lighting off) or Exclusions List for headsets; **Corsair iCUE** devices revert to hardware lighting 1–2 min after iCUE closes (save lighting in Device Memory Mode / Hardware Lighting, or exclude iCUE for Murals/LCDs/fan curves); **Razer Synapse** and **SteelSeries GG** need their app running for custom effects; **Lian Li L-Connect 3** and **NZXT CAM** also run fans (ZeroHook leaves both running unless you tick **Block NZXT CAM** in RGB protector). Apps start non-elevated unless installed in Program Files (such as OpenRGB). MSI's `LEDKeeper2` runs without needing any other MSI Center service or startup entry on your Exclusions List.
- **CFG & Core isolation details:** Memory integrity off gives ~2–5% more FPS and better 1% lows in CPU-bound games on recent CPUs (5–10% or more on older ones) and little to no difference when GPU-limited; CFG off makes ~0% average FPS difference with slightly smoother 1% lows in a few stutter-prone DX12 games (safer per-game via **Defender Exclusions > CFG off per game**). Riot Vanguard won't start with CFG off (error VAN 9002) and can ask for Memory integrity; FACEIT may require VBS/HVCI for some players. Never changed by Block Everything or Auto-Run; exact rollback stored in `HKLM\SOFTWARE\ZeroHook\SecurityFeatures`. Greyed out when managed by Group Policy, UEFI-locked, Mandatory VBS, or already off outside ZeroHook (with direct links to Windows Security / Windows Features when Credential Guard, Hyper-V, WSL 2 or Sandbox keeps VBS/hypervisor active).
- **Power plan details:** **ZeroHook plan** copies Windows' Balanced with the High performance clock numbers Windows has for your CPU (mostly its maker's own), a lowest clock of 100% and AC USB/PCIe/disk power saving off (keeping PCIe ASPM untouched on Intel Arc GPUs; CPU still idles normally). Dual-CCD Ryzens stay on Balanced (AMD asks for it on the 9900X, the 9950X and the X3D models); laptops, handhelds and policy-managed plans are left alone. In my tests across three real games, average FPS changed 0 to +0.3% (+1 W) while a CPU-load test gained 5–6% on 1% lows; the window helps most when it spots a capped clock or bad plan setting (including plans that let short tasks start on any core, which can be toggled if **Compare in my game** shows a real gain). **Compare in my game** switches between Balanced, Balanced + Best performance, your own plan and (where offered) the ZeroHook plan while you stand still in-game (6–14 min) and reports real vs chance shifts, or that it can't tell because the FPS change too much by themselves, with **Copy result**. Undo via **Go back to my plan** or **Restore Everything**.
- **Game Mode list details:** shows every game as a tile: click it to add it, click it again to take it off. It finds games with only a launcher on the list (**Launcher listed**) and adds the game's real `.exe`. Most helpful on dual-CCD Ryzen 9 CPUs (`7900X3D`, `7950X3D`, `9900X`, `9950X`, `9900X3D`, `9950X3D`, `9950X3D2`, `7945HX3D`) where AMD's driver keeps games on one CCD only while Game Mode is active for that `.exe`. On other CPUs, gains are small (steadier 1% lows beside Discord/browsers, no driver installs mid-game); remove any CPU-heavy game that feels slower. Never touches Windows' Game Mode switch.
- **OC / UV & GPU tools details:** never touches the tool's Windows startup entry and never closes manual launches or during Block Everything. **MSI Afterburner** is left open while its own fan curve is on (`SwAutoFanControl=1`), or while `Profiles\MSIAfterburner.cfg` is missing or unreadable (stated on its card and prompt; with the rare fallback interactive Auto-Run task, ZeroHook only asks Afterburner to close normally, never by force, and leaves it open if it doesn't exit); **ASUS GPU Tweak III** warns about Power Detector+ per-pin alerts and custom fan curves (if kept open for pin safety, turn OSD off inside GPU Tweak III and keep it up to date: older versions can load `GTIII-OSD64.dll` into games anyway); **NV-UV Play** warns that closing turns off UV Pilot auto-profiles, DCC, Stabilizer, fan curves and overlay; **mVolt+** has built-in *Apply startup profile, then exit* (switch `Fan Curve Editor > Controller` from `mVolt` to `GPU` for custom fan curves). Also detects Silicon Tuner, AMD Ryzen Master, Intel XTU (`XTU3SERVICE` kept), FanControl, Argus Monitor, ThrottleStop, HYDRA, and warns when 2+ hardware monitors (HWiNFO, HWMonitor, GPU-Z, AIDA64) or 2+ RGB/vendor suites run together.

</details>

### Live DLL Hooks
Reads the actual list of DLLs loaded inside a running game or program, so you can confirm a block really worked.

- **Visual Overview + Log view toggle:** the card at the top shows how many overlays are loaded, the name of the game and what to do. Below it, the **Overview** has cards for the overlays (with **Block all**), **Mods & third-party DLLs**, **Game components**, **Game health & graphics** and **While watching**, and a 1-click **Log view** toggle shows the same as a plain log. When the game closes, its last scan stays and the card says **Game closed**. **Copy summary** copies a report without your user name.
- **Choose a process, use *Pick game window (3s)*, or tick *Auto-attach to games*** to start watching automatically when a game opens. **32-bit and 64-bit** are both supported. In the list of programs, a detected game shows its name from your game library, not its window's title, which many games show in the language they run in. The list is read again every time you open it.
- **A state for every hook ZeroHook can block:** **Not blocked** (with **Block** and **Exclude**), **Blocked, restart the game** (it was loaded before the block), or **Kept**, because it is on your Exclusions List or because the option that blocks it (**Steam Fossilize**, **AMD overlay** or **Bonjour**) is off. AMD's and Bonjour's have **Turn on**, which turns that option on after asking.
- **Colour-coded groups:** red for overlays and capture, amber for mods and third-party DLLs, blue for the game's own components (DLSS, FSR, XeSS / XeLL, DirectX 12 runtime, including the copies that come with your graphics driver) and NVIDIA's DLSS updates from your driver, whose files start folded.
- **Start watching** catches hooks that load mid-game (the ones ZeroHook knows even when they load and unload quickly) and lists them with the time under **While watching**. It also helps with a game whose anti-cheat hides its DLL list: Windows reports what the game loads, so an overlay that loads while you watch is listed there, with **Block**. While an FPS & Latency Check counts down and measures, the watch and **Auto-attach to games** wait, and a DLL that loads meanwhile is listed when the watch looks again. **Clear** resets the view and log.
- **Game Mode:** a row and a `[GAME MODE]` line say whether the program is on Windows' game list, with **Add to game list** if it isn't. While **Start watching** runs and you are in the game, they also say whether Windows really turned Game Mode on: **On** with the time it was last seen, or **Not on** after the game was in front for 10 seconds without it. Windows turns Game Mode on only while the game is the window in front, so **Scan once** can't see that part. It also works for games whose DLL list anti-cheat hides.
- **Fault Tolerant Heap (FTH) & Process runtime checks:** if Windows has Fault Tolerant Heap active on the scanned game after past crashes, Live DLL Hooks shows a row for it with **Clear FTH**. For a detected game, **Check its settings** there opens the same small window as on Defender Exclusions. It also runs read-only runtime health checks that work even on anti-cheat protected games: flags Windows Efficiency Mode (`EcoQoS`) or low process priority (`[PROCESS THROTTLED]`, with what can keep it low: a registry setting for that program, or Process Lasso), shows live system timer resolution and priority (`[PROCESS]`), and flags stale `AppCompatFlags\Layers` compatibility overrides on the `.exe` (`[COMPAT FLAGS]`, such as disabled Fullscreen Optimizations or old Windows compatibility shims).
- **Mods recognised:** ReShade with its add-ons, ReLimiter, Special K, OptiScaler, DXVK, Luma, REFramework, UE4SS, Ultra+, RED4ext, Cyber Engine Tweaks, SCSKiller's recorder, RTX Encore, Universal MFG Unlocker, MFG Unlock, DLSSG for SM86, DLSS Enabler, ANR, Gyro4All, Anti-Deadzone, ASI Loader (with its plugin count) and more. These are shown for information only and never blocked, with one exception: DLSS 5 Vulkan Bridge has an option under **What to block**. CapFrameX's overlay is listed with them, and its Vulkan layer has an option there too. The mark **Vulkan layer** beside a mod means that it is registered for every Vulkan game, not only for this one. Mods often take the name of a Windows file, such as `version.dll`: ZeroHook then looks at the file itself and at what lies beside it.
- **Mods that don't run:** a mod that lies in the game's folder but isn't loaded stands in gray at the end of the mods' card, with the reason when it is certain: the game loaded Windows' or NVIDIA's own file instead, the file is 32-bit and the game 64-bit, ReShade isn't loaded or left the add-on out, and more. ZeroHook looks into the folder of the game's `.exe`, and into the game's main folder when it is certain that the game doesn't run from there. It usually waits until the game has run for a minute, because some mods load late. A file that you switched off by giving it another ending isn't listed.
- **DLL from another game:** a mod in one game's folder can register itself for every game, for example as a Vulkan layer, and other games then load it too and can crash. Live DLL Hooks shows such a DLL in an amber card of its own, with the game it belongs to and what to do, also when ZeroHook doesn't know the mod. The card has no **Block**, because that would turn the mod off in the game it was made for. Only DLSS 5 Vulkan Bridge has an option for that, under **What to block** (ticked by default).
- **Other Third-Party DLLs:** flags DLLs from outside the program's own folder and Windows that aren't signed by Microsoft or the program's publisher, such as antivirus or recording tools.
- **Network add-ons:** Bonjour's name lookup add-on, and other programs' network add-ons (Winsock providers), which Windows loads into every program that uses the network, get groups of their own that say what they are. The **Bonjour** option can keep Bonjour's out; ZeroHook never blocks the others, because a program can lose its network when one can't load.
- **Anti-cheat aware:** games protected by Easy Anti-Cheat, BattlEye, Vanguard and similar usually hide their DLL list. ZeroHook detects this and tells you, instead of showing an error.
- **Exclude in Defender** adds the selected game's folder or executable to Windows Defender's exclusions (see below). For a program that isn't one of your detected games it shows a warning and starts with nothing ticked.

### FPS & Latency Check
Read-only: ZeroHook only measures here and changes no settings. Up to version 1.4.3 it was called DPC & Latency Check.

- **The kernel & latency check:** runs a 15, 30, 60 (default) or 120 second check using Windows' built-in kernel tracer (`logman` / `wpr`, no third-party driver) to measure system timer resolution, timer wake-up jitter (`1.25 ms` EcoQoS-free probe; when no game is open it asks Windows for the `1 ms` clock that games use, so the result doesn't depend on which programs run), per-CPU interrupt/DPC balance (marking pinned device and Network RSS CPUs), and per-driver DPC/ISR times against Microsoft's guidelines (`100 us` DPC, `25 us` ISR, with nested-ISR subtraction). Results open in a visual **Overview** with the average FPS (or the verdict) and the summary's first line right at the top (**Show details** has the other notes, your PC and what the check itself cost; what else needs a look stands in a card below), color-coded driver latency bars (the longest first) with fix tips, timer/spikes cards, per-CPU load, and a 1-click **Full text report** toggle. When a finding names one of ZeroHook's tools, a link under it opens that tool. Includes **Stop** (clean cancel), **Copy report** (ready to paste into any AI), **Save report (.txt)**, **Clear**, and **Live Interrupts & DPCs**.
- **Saved baselines, multi-run checks & Past checks:** click **Save as baseline** before a GPU driver update or interrupt change so later runs append a **Comparison vs Saved Baseline** table (idle and in-game baselines stay separate). Set **Runs** to `3` or `5` for automatic multi-run averages, ranges and outlier detection. **Past checks (N)** shows your live saved-check count and keeps your finished runs locally (the newest 100, at most 200 MB, plus any with a note), searchable with `Ctrl+F` to reopen, set as baseline, or **Compare** two runs side by side (**End comparison** returns to your baseline). **Open somebody else's recording** shows a file there like a check, until ZeroHook closes: an export from ZeroHook, a capture from CapFrameX, or a CSV file from PresentMon or NVIDIA FrameView. Compared with one of yours, it says how far apart the two are.
- **Share picture:** puts the whole check on one picture (`2560×1440`) and copies it straight to the clipboard for Discord (or **Save as PNG**). When Frame Generation is on, its top graph lane shows green **Display time - ms on screen** so it matches the headline FPS, median and longest-frame tiles. Names the game, drivers, your comparison notes and (optionally, a tick box each) your PC's parts and the mods and overlays in the game — never your Windows account, PC name or any other program.

<details>
<summary><b>Diagnostic notes &amp; edge cases handled automatically</b></summary>

- **Automatic Plain-English diagnostic flags:** the summary detects and explains these on its own:
  - *Power and timers:* **On battery** power, **PC slept** (the PC slept or stood still during the check, so run it again), **CPU speed** (in a game, the CPU was held below its base speed for a good part of the check, or set the pace without reaching it; without a game a low speed is normal, because many PCs save power while they have little to do), forced sub-1 ms idle timer resolution (running a 5-second `powercfg /energy` check afterwards to name the holding program, or noting ISLC / SetTimerResolution / TimerTool), `GlobalTimerResolutionRequests = 1` / forced HPET, and boot timer flags from optimizer guides (`useplatformclock`, `useplatformtick`, `disabledynamictick`; with the command that removes them).
  - *Drivers and devices:* **Timer match** (timer stalls coinciding with a driver spike), **Busy CPU** (one CPU spent a lot of its time on drivers' work, and which driver did most of it), **Hidden cause** (in a check without a game: repeated timer stalls that no driver work explains; they can come from the BIOS, a hypervisor or monitoring apps; tailored to whether VBS/HVCI is active), **Fixed rhythm** (a driver with long spikes at a fixed interval, as apps that poll your hardware cause them), **Stutter rhythm** (the same for stutters that no long driver spike explains), **Nested ISR** preemption, **Saved pin** loss (when a driver update resets a kept Interrupt Affinity layout), **USB drop-out** (a USB device left and came back during the check), and missing motherboard/chipset drivers (pointing to PC Health Check's **Device drivers** card). When one CPU does most of the interrupt and DPC work, a note says whether it was for the graphics card, with **Open Interrupt Affinity** beside it. Pins that only work after a restart stand in a line of their own.
  - *Windows, other programs and your game:* **Long freeze** (`> 1.0 s` stalls), **Windows Defender** (a scan ran during the check), **Graphics card use** (other programs took 5% of the graphics card or more while it set the pace), **Render queue** (finished frames waited in line for the graphics card, which adds input lag), **Frames not shown** (frames that never reached the screen although it could have shown them), **Video memory** (it was full for 10% of the time or more), and **Variable refresh** (the game ran below the range of your main screen's G-SYNC or FreeSync for 5% of the time or more).
  - *The recording itself:* **Trace drops** (dropped ETW events/buffers) and **GlobalLogger** conflicts (falling back to `wpr` and naming the Windows tweak that disables it).
- **Hardware header & game awareness:** records CPU, motherboard/BIOS date, RAM, online network adapter + driver version/date, Windows build, active power plan/mode, battery/VBS state and GPU driver version (zero serials or user/PC names). Detects open games (store libraries, Game Mode list, or foreground window via hotkey) so in-game runs are never mixed up with idle baselines; keeps the screen awake during runs and plays a falling beep when done.

</details>
- **Frame times in your game:** open a game (from your store libraries or Windows' Game Mode list under **Tools > Game Mode list**), click **Start check**, switch back to the game (you get 10 seconds) and play — or press **Ctrl+Shift+F10** inside any game (including standalone or custom games not on any list; the hotkey detects whichever game window is in front while skipping browsers, launchers and system tools): a rising beep comes right before it starts to count, and a falling one when it has ended. Next to the driver results, the report then shows the game's average FPS, 1% and 0.1% lows and stutters, worked out the same way as in CapFrameX, so you can compare the numbers with a CapFrameX capture, the number at the top is the average FPS, and the row of figures gets a fourth one with what limited them. It also shows:
  - **What was behind each stutter:** the check also records which programs ran, what was read from the disks, how full the graphics card's memory was and, in DirectX 12 games, which shaders were compiled. Every stutter then gets the cause that fits best: shaders being compiled, full video memory, the game loading from the disk, another program (by name, also an antivirus program that checked a file while the game waited), a driver (such as *2.10 ms ACPI.sys DPC on CPU 0*), a USB device that dropped out, the graphics card or the game itself, or *Unknown* when nothing fits. For `svchost.exe` it also says which Windows service it was, or that several share it. That is what fits, not proof, so run the check a second time before you blame a driver or a program. Windows doesn't report the shaders of DirectX 11 and Vulkan games, and the report says so. It also names the programs that read the most from the disk, had to wait for memory that was on the disk, and woke up the most.
  - **What the colors mean:** a driver's longest pause is green under `250 us`, blue under `1 ms` (longer than usual, but too short to hear or to make a game stutter), amber from `1` to `3 ms` (worth checking, because sound can crackle) and red over `3 ms`. Every driver counts the same, with and without a game; Microsoft's own media test draws its lines at `1` and `3 ms` too. The timer is blue when its delays are longer than usual, but nothing to fix, which is common on laptops. One CPU's time for drivers' work turns amber from `30%` on in a game, where the graphics card alone takes 5 to 16%, or when you pinned a device to it, and otherwise from `10%` on.
  - **What set the pace:** the CPU, the graphics card, an FPS cap or VSync, and what helps in that case. On PCs with two graphics chips it also says which one your game ran on, and how to change it when it was the slow one built into the CPU (I couldn't test that on such a PC).
  - **What else was going on:** how fast your CPU ran compared with its base speed and whether Windows reported a limit, how much of the graphics card other programs used, by name, and USB devices that dropped out and came back while you played. When one of them can cost you FPS or make the game hitch, the summary says so.
  - **How Windows showed the frames:** the present mode (such as *Hardware: Independent Flip*, or *Composed: Flip*, which adds latency), VSync and whether tearing is allowed. If 5% or more of the frames never reached the screen, the report says how many, and whether that is normal: without tearing, a screen can't show more frames than its refresh rate.
  - **Video memory:** how much of it the game used of what Windows gives it, and for how long it was full. Windows then moves some of the game's data to the much slower RAM, which can cause stutter; when that fits your stutters, or it was full for 10% of the time or more, the summary says so and what helps. Integrated graphics have no such line, because they use the PC's RAM.
  - **In the game:** which mods and overlays the game had loaded (the ones that **Live DLL Hooks** knows by name) and its versions of DLSS, FSR and XeSS. Loaded doesn't mean switched on. ZeroHook looks once, right after the recording, so it doesn't change what is measured, and it leaves out games that seem to have an anti-cheat. A comparison says which mods and overlays only one of the two checks had, and whether a version was another one.
  - **Frame-time graph:** five tabbed views (**Frame Time**, **FPS**, **CPU & GPU**, **PC Latency**, **All tracks**) with a **Y-axis** selector (**Auto-fit**, **Tight**, **Full (0-based)**). **Frame Time** overlays present/rendered frame time (blue) and on-screen display time (green) with clickable legend pills (including stutter hit counts) and an optional **Moving avg** dashed overlay (off by default, drawn on top when toggled on). **FPS** defaults to a single green line (with a **Rendered FPS** pill when Frame Generation is on), **CPU & GPU** adds clickable **CPU busy** / **GPU busy** toggles (in DX12 / Reflex games, CPU busy can include frame-pacing wait), and **All tracks** / **Share picture** stack frame pacing, CPU & GPU work, PC latency, other programs (large window) and events on one timeline — switching the top lane to green **Display time - ms on screen** when Frame Generation is on. Coral-red `2.5x` threshold lines and numbered dots mark the 12 longest stutters (listed underneath with length and cause; with Frame Generation on, stutters are counted on the rendered frames, so the red line and peaks are only in **Frame Time**, on the rendered frame time), with a callout strip, **Next stutter** cycling, **Reset view** (`Esc`, or `Home` in the large window), and a color-coded hover popup. **Open large** shows the graph in a window of its own, with the same legend pills: turn the mouse wheel to zoom down to a bar for every frame, drag to move, and use Page Up and Page Down to go from stutter to stutter. **Save as picture** saves what you see, with the names of its lines, and **Export for CapFrameX** saves the frame times as a CSV file that CapFrameX opens.
  - **Charts:** a horizontal **FPS breakdown** bar chart (`P95`, `Average`, `P1`, `1% low`, `P0.1`, `0.1% low`, plus `Rendered` with Frame Generation) with an **FPS / ms** toggle right on the card (also included in **Share**), the time lost by cause, your last checks of the same game (click a point to open that check; on a laptop or handheld it also shows which ones ran on battery; a dashed line marks another graphics driver, frame generation setting or DLSS version, and mods or overlays that came or went; **FPS / Latency / Stutters** beside its title switches the figure), the time spent at each frame rate, where the PC latency went and, with a baseline, this check next to it.
  - **PC latency:** roughly the time from your click reaching the PC to the frame going to the screen, averaged over the check, and how much of it went to the game, the graphics card and the way to the screen. The game has to report it, so you only see it in games with NVIDIA Reflex. Frames for which a game stopped reporting it, as can happen in menus and loading screens, don't count, and when too few are left, the report says so. It is measured with NVIDIA's test clicks, which land at random moments within a frame, and the graph leaves out the ups and downs that only come from that. Reading it doesn't cost FPS you would notice: 0.1% in a CPU-limited test on my PC. Games without Reflex get the **frame latency** instead (not with an FPS cap, VSync or frame generation): the time from the start of a frame until the screen gets it, without your input's part.
  - **Hotkey:** **Ctrl+Shift+F10** starts a check without leaving the game, as long as ZeroHook is open (minimized is fine), and also detects standalone or custom games in front even if they aren't in a store library or on Windows' Game Mode list. Press it again to end the check early: after 10 seconds you still get its report. While a part of Interrupt Affinity's test in your game waits for you, the keys start that part instead (for up to an hour). A low beep means that nothing was measured, or that a check can't start right now. **Change**, next to the hotkey's name beside **Past checks**, sets other keys, chooses between a **3-second** start delay (the default: a short tick says right away that the keys were heard, you have 3 seconds to put your hands back on your mouse and keyboard, and the rising beep comes a second before it counts) and **Instant** (it counts from about two seconds after the keys), or switches the hotkey off. A few games keep every key to themselves; use **Start check** there.
  - **How it works & plain-English tooltips:** hover any of the four figures at the top (**Timer jitter**, **Worst driver DPC / ISR**, **Busiest CPU**, **Limited by**), the five figures of the **Frame times** card (**Average**, **1% low**, **0.1% low**, **Stutters**, **PC latency**) or the Overview section headers for a short explanation of what each metric looks and feels like in games; **How it works** opens the full plain-English and technical breakdown of frame timing, kernel traces, stutter causes and comparisons.
  - **Before and after:** **Save as baseline** keeps an in-game baseline of its own. Change one thing, check again in the same scene, and the report compares FPS, lows, stutters and PC latency. It also lists what you changed in ZeroHook between the two checks (items blocked or restored, Interrupt Affinity, power plan and more) and which known apps ran in only one of them. For checks from different days (up to 30 days back), **What else changed on this PC?** opens **What changed?**. The **FPS cost** window then shows the difference you measured yourself above its typical figures.
  - **Real or chance:** with at least two runs on each side (set **Runs** to 3 or 5), the comparison also says which differences are real and which ones chance alone can explain. A real one also has to be larger than what restarting a game changes by itself: 2% of the average FPS, 5% of the 1% low and of PC latency, 10% of the 0.1% low and of the stutters. If you can, alternate: without, with, without, with. In **Past checks**, **Several on each side** puts more than one check of a game on the **Before** and the **After** side.
  - **What it costs:** with a test program that keeps every core of my CPU busy, a check cost 1% of the FPS at most. The 1% and 0.1% lows showed no difference that chance can't explain. Every report has a line with the CPU time the check used and the data it wrote (into temporary files, about 2.3 GB at most, which are deleted afterwards).

  The frame times come from Intel's free [PresentMon](https://github.com/GameTechDev/PresentMon), which reads them from Windows' own events; nothing is loaded into the game. In games with EA's anti-cheat it can't record: Windows refuses every recording until such a game is closed, and the check says so. ZeroHook doesn't include PresentMon: it uses the copy that came with Intel's PresentMon or CapFrameX, if it's version 2.4.1 or newer. Older ones can get the times on the screen wrong with frame generation on RTX 50 cards. If you have no such copy, your first click on **Start check** with a game open asks whether ZeroHook should download one from Intel's GitHub page (about 1 MB). The hotkey doesn't ask, but **Get PresentMon** on the check's **Overview** does it at any time. ZeroHook checks its SHA-256 and Intel's signature before using it. Nothing gets installed: no service and no driver. It runs only during a check or a power plan comparison. While a check records, ZeroHook reads no hardware sensors (temperatures, power, fan speeds) and asks PresentMon for none; the CPU's speed and the graphics card's use come from Windows' own performance counters, once every 5 seconds — keeping it lighter than CapFrameX's default setup.

  <details>
  <summary>Under the hood: how FPS &amp; Latency Check works (Present vs. Display, Flip Metering, overhead &amp; math)</summary>

  - **Present vs. Display timing:** PresentMon records both present time (`MsBetweenPresents`) and display time (`MsBetweenDisplayChange` / `MsUntilDisplayed`). With Frame Generation **off**, FPS, lows, percentiles and the graph use present times (`MsBetweenPresents`), matching CapFrameX's default. With Frame Generation **on**, ZeroHook detects it automatically from alternating sub-2 ms present gaps and switches FPS, lows, percentiles and the headline lane (**All tracks** / **Share picture**) to green display times (`MsBetweenDisplayChange`) so generated frames count with their true on-screen pacing — while the **Frame Time** tab overlays both Present (blue) and Display (green) streams and **Rendered** FPS is shown alongside. This is tested with NVIDIA's Frame Generation; AMD FSR 3 and Intel XeSS frame generation are untested and may count as normal FPS. With FSR's on a Radeon card, PresentMon (up to 2.6.1) can also count shown frames as lost, so ignore the note **Frames not shown** there.
  - **NVIDIA Hardware Flip Metering:** PresentMon `>= 2.4.1` reads NVIDIA driver flip-metering data and adds it to each frame's display time — the same mechanism used by CapFrameX and NVIDIA FrameView (which is why ZeroHook requires 2.4.1+ for accurate RTX 50 / DLSS MFG pacing).
  - **Lightweight by default:** ZeroHook polls zero hardware sensors (temps, power, fans) during capture (the CPU's speed and other programs' share of the graphics card come from Windows' performance counters, one sample every 5 seconds), injects zero DLLs into games and installs zero kernel drivers (`<= 1%` measured FPS cost in a full-core CPU-bound test on my PC).
  - **Percentiles, lows & stutters:** `1% low` and `0.1% low` are the averages of the slowest 1% / 0.1% of frames (`1000 / mean(slowest frames)` using MathNet R-8 cutoffs, matching CapFrameX's `1% / 0.1% Low Average`). `P95`, `P1` and `P0.1` in the FPS breakdown chart are single-frame percentiles (`1000 / Quantile(frameMs, 0.05 / 0.99 / 0.999)`). Stutters are rendered frames exceeding `2.5x` the moving average (window `round(sqrt(meanFrameMs) * 10)` frames).
  - **Kernel trace & stutter causes:** Uses Windows' built-in `logman` (`wpr` fallback) recording `dpc,isr,img` idle, plus `process,thread,cswitch,hf,disk` and an ETW trace of D3D12 shader compiles (`ZhShaderTrace`) and of Windows' video memory budget (`ZhVramTrace`: three DxgKrnl events, no polling) in-game, aligned on QPC (`Stopwatch.Frequency`), with nested-ISR subtraction on long DPC spikes. As a rule, a stutter cause counts when it explains `>= 30%` of the frame's extra time and `>= 2x` its usual share outside stutters; full video memory counts when the game used `>= 90%` of its budget and Windows moved `>= 16 MB` around the frame, at `>= 4x` the usual pace. A USB device that left or came back up to `0.25 s` before the frame or during it is named only when nothing else fits, and not if such changes were so frequent that chance explains it.
  - **Real or chance:** Two-sided Welch's t-test at 95% confidence (`>= 2` runs per side) plus minimum game-restart variance floors (`2%` average FPS, `5%` 1% low / PC latency, `10%` 0.1% low / stutters). The timer's and the drivers' rows of a comparison use the same test. Two checks with two different FPS caps, or with frame generation in only one of them, count as neither a gain nor a loss, because that alone can explain the difference. Different screen resolutions, refresh rates or VSync settings get a note, and so do a CPU that ran much slower and other programs that took much more of the CPU or the graphics card in one of them. A single run with under 3,000 frames gets one too, because its lows rest on few of them.

  </details>

### Defender Exclusions
Adds your games to Windows Defender's exclusions, so Defender doesn't scan game files and shader caches while you play, which can cause stutter.

- **Detected games and libraries:** your game libraries and installed games load automatically the first time you open the tab, with a live search (`Ctrl+F`) and a store filter. Each game is a tile with its icon: click it to have Defender skip it, click it again to have it scanned. **Whole libraries** does the same for a whole game library (a Steam library's `steamapps\common`, for example). A right click on a game, or its three dots, has more: **Choose its .exe files**, from a list of the `.exe` files in its folder (non-game helper EXEs such as crash reporters, uninstallers, updaters and redistributables are skipped automatically), **Skip only its folder** (**Skip its folder too** when only its `.exe` is excluded), CFG for this game, **Check its settings** (one small window with what Windows and ZeroHook have set for the game, whether it crashed or froze in the last 7 days, and what is worth a look), and **Open its folder**. **+ Add something else > Only the .exe files of several games** lists every game with its most likely `.exe` (a launcher only when the game's folder has nothing else), with live search (`Ctrl+F` and `Esc` clear), for you to tick the ones to exclude.
- **Folder and executables at once:** **Also skip the .exe file itself** (on by default) also adds a file exclusion for an excluded process `.exe` whenever its folder isn't excluded, and **Also skip what the games open outside their folder** is on by default, so a click on a game or a library, and **Skip all**, also exclude every `.exe` of each detected game in that folder, the files that **Choose its .exe files** lists. While it is ticked, removing a folder's exclusion also removes the `.exe` exclusions ZeroHook added for the games in that folder, except where another excluded folder still covers the game. `Program Files` on any drive is never offered as a library: it holds much more than games. Untick it to exclude only folders; **+ Add something else > A folder** always adds only the folder.
- **Control Flow Guard (CFG) per game:** **CFG off per game** at the bottom of the tab shows your games as tiles with whether CFG is off for them (the `.exe` is in the tooltip), and turns CFG off for the games you click, from each game's next start (no restart needed); another click turns it back on. It writes the same exact-file entry as Windows Security > App & browser control > Exploit protection > Program settings, so the game shows up there too, and it leaves a program alone when something else has put its own Image File Execution Options settings on it. **Also turn Control Flow Guard (CFG) off for them** (off by default) does it for every game `.exe` you exclude on the tab or with **Exclude in Defender** on Live DLL Hooks, and removing that exclusion turns CFG back on. Riot Vanguard games keep CFG on (they won't start without it, error VAN 9002), launchers and anti-cheat programs are skipped, and other anti-cheats might not like it either: if a game misbehaves, turn CFG back on for it. What ZeroHook changed is noted in `HKLM\SOFTWARE\ZeroHook\CfgPrograms`, **Restore Everything** turns it all back on, and PC Health Check's CFG card, the **CFG & Core isolation** window and Save Report count the games.
- **Running games:** **+ Add something else > A game that is running now** lists the detected games that are running now, under their names in your game library.
- **Anything else:** **+ Add something else > A folder** and **A program (.exe)** cover games ZeroHook didn't detect.
- **Folder or executable:** a folder exclusion skips every file in that folder. An executable (process) exclusion skips the files that game opens while it runs, wherever they are. Excluding both covers the most, and the tab says so at the top: with the folder excluded, the executable adds what the game opens outside it, such as shader caches and DLSS files the NVIDIA driver keeps elsewhere. The window of **Choose its .exe files** says so too when a game's folder is already excluded.
- **Every exclusion Windows Defender has** shows on the tab: on the tile of its game or library, whose tooltip lists them, or with a **Remove** link under **Also skipped** when it belongs to neither. **Remove Selected** (searchable with `Ctrl+F`, just like **CFG off per game**) lists all of them and removes the ones you tick. The tab says which ones were added with ZeroHook, **Clean up uninstalled** (there when there is something to clean up) removes ZeroHook exclusions whose folders or `.exe` files no longer exist on disk, and **Remove ZeroHook Exclusions** removes all ZeroHook-added ones. A bar in the tab's message bar shows how far it has got when many exclusions are added or removed at once. Tick **Also remove what ZeroHook added here** if Restore Everything should remove them too.
- **Nothing is excluded by itself:** every exclusion needs your click. Whole drives, Windows folders and broad folders such as Program Files, Downloads or your user folder can't be excluded. For a detected game in `AppData`, `ProgramData` or the Temp folder, where games are rarely installed, ZeroHook shows the folder and asks first.
- **Know the cost:** Defender doesn't check files in an excluded folder, so a virus there isn't caught. That includes mods and anything else you download into it. For security, only exclude games you trust and play now, and remove a game's exclusion when you stop playing it. The tab says so at the top.

### Interrupt Affinity
An optional, beginner-friendly, 100%-reversible tab for moving your GPU and mouse/controller USB interrupts off Windows' busy Core 0 onto your quietest Performance cores (strictly GPU, USB host controllers, Network and Audio only — NVMe/Storage and PCIe/system bridges stay locked out). It helps most in [CPU-bound games](#cpu-bound-vs-gpu-bound-games), where the CPU sets your FPS: there an interrupt that holds up a game thread costs frame time, and moving it to a quiet core shows in your 1% and 0.1% lows, most of all with 2,000–8,000 Hz mice. When the graphics card is the limit, expect little or no difference.

- **Recommended layout & live Core Ranking Chart:** shows your **Recommended** targets (GPU + dedicated mouse/controller USB; the line under a USB controller says whether it is direct to the CPU or through the chipset) alongside a live **CPU Core Scheduler Ranking** bar chart (Amber = Core 0 / preferred cores to avoid, Blue = mid P-cores, Green = quietest targets), a **USB Port Map** button for live port inspection, and a full **How it works & Core Chart** guide. Other USB hubs, Network and Audio stay tucked behind a Show/Hide button.
- **Live Device Map & Live Interrupts:** shows a live diagram of which CPU handles each device's interrupts (updated every 2 s) and a read-only **Live Interrupts & DPCs** monitor (switchable between **Interrupts/s** and **DPCs/s** to filter high-Hz mouse wake-up noise) with pinned cores in green, CPU 0 in amber, and Network RSS cores in violet.
- **Auto-Optimize (Guided) & Test in your game:** applies a topology- and scheduler-aware **Safe Layout** (at most 2 already-MSI-enabled devices: 1 GPU + 1 dedicated mouse/controller USB; never auto-flips legacy Line IRQ to MSI), lets you test **In your game** (4 × 30 s before and after restart, separating real shifts from chance) or **On the desktop** (60 s), and finishes with a 1-click **Keep** or **Revert to Original Defaults**. On shared USB controllers, it names the sharing device and offers a live **Find a clean port** helper.
- **Network RSS (optional):** moves wired PCIe Ethernet receive work (`ndis.sys` / `tcpip.sys`) off CPU 0, preferred cores and pinned device cores onto quiet neighbouring P-cores (backed up to `network-rss-backup.json`; never touched by Auto-Run, Block, Safe Layout or Auto-Optimize).
- **Preview, rollback & lost-pin warnings:** toggleable **Preview Safe Layout**, atomic reboot-only Apply (never hot-restarts GPU or mouse live), automatic pre-change backup (`backup-manifest.json` + Safe Mode `Restore-Interrupt-Defaults.reg`), opt-in **Reapply after driver updates (via Auto-Run)**, and automatic warnings on both this tab and FPS & Latency Check if a driver update resets a kept pin.
- **MSI Mode & Interrupts:** the second page of the tab; the two names at its top switch between them. A read-only overview of your live **CPU topology** (physical cores, SMT, P/E cores, AMD CCD L3 groups), PCI GPU/USB/network/audio/storage controllers (**MSI / MSI-X** or an interrupt line, and which CPUs do their work), plugged-in mice/keyboards/controllers/audio/cameras/drives traced to their exact PCI USB controller (direct to the CPU or through the chipset), plain-English guidance in the card **Worth checking**, and **Copy summary**. It shows how each device really runs right now, not only its setting: MSI or which interrupt line it is on, and whether an MSI change still waits for a restart. Hover over a row for the number of interrupts and the devices on the same line; **Copy summary** has both too. **Interrupt Affinity** and the **USB Port Map** show it too.

<details>
<summary><b>Safety guardrails, Network RSS rules &amp; recovery details</b></summary>

- **Network RSS rules:** on `< 5 Gbps` links, uses 2 quiet neighbouring physical P-cores (2 receive queues); on `>= 5 Gbps` links, uses 4 quiet contiguous P-cores (4 queues) when available, falling back to 2 cores with a note on 5 Gbps and refusing a 4-to-2 queue drop on `>= 10 Gbps`. V-Cache CCD only on dual-CCD X3D CPUs; leaves Wi-Fi, USB adapters, Hyper-V virtual switches/teams, single-queue/Balanced RSS, already-pinned NICs, CPUs with `< 8` cores or `> 64` threads, symmetric dual-CCD CPUs and VPN work untouched. **Restart adapter now** drops the connection briefly; **Restore original RSS** (or **Restore All Defaults**) puts everything back.
- **System Restore & USB/MSI lockouts:** creates a System Restore point before your first Apply when System Protection is already on (never turns it on; asks if unavailable or > 3 min). Refuses enabling MSI Mode on USB controllers with a keyboard or drive connected (including a mouse's keyboard interface or USB DVD/floppy drives) or when connected devices can't be read — connect everything (and switch KVMs to this PC) first. Refuses disabling MSI Mode on MSI/MSI-X-only hardware or devices with unreadable interrupt types.
- **Driver updates, CPU changes & existing pins:** **Reapply after driver updates** (stored in admin-locked `%ProgramData%\ZeroHook\InterruptAutoReapply.json`) only reapplies layouts you clicked **Keep** on and only when a device's driver version/install changed (stops safely on System Restore rollbacks, Safe Mode, or CPU changes). **Turning SMT off or changing your CPU? Click Restore All Defaults first** — if forgotten, ZeroHook restores devices whose pinned CPUs vanished at next sign-in or launch. Devices already pinned outside ZeroHook show a **Pinned outside ZeroHook** badge with a checkbox on Reset/Revert/Restore All Defaults to return them to Windows OS Default. On > 64-thread CPUs, only Windows processor group 0 is covered.

</details>

### PC Health Check
Strictly read-only hardware and Windows checks — ZeroHook changes nothing here. Only the link **Restart to BIOS** does something: on cards that name a BIOS setting (XMP / EXPO, Resizable BAR on a desktop, an NVMe SSD on a desktop at a much lower PCIe generation than it supports, Secure Boot or TPM 2.0 off) it restarts your PC and opens the BIOS, and it asks first. ZeroHook changes nothing in the BIOS. If your drive is encrypted, have its recovery key at hand before you change Secure Boot, CSM or the TPM.

- **At a glance:** runs 23+ gaming PC checks. The card at the top says how many things look good, or how many to check and which ones. Each card has an icon, and the words above the cards (`worth a look`, `info`, `good`) show only those. **Copy summary** copies everything as text. The checks:
  - *Hardware & PCIe:* RAM speed (XMP/EXPO) & channel layout (also when two modules seem to sit in the same channel or don't match), Resizable BAR (ReBAR / SAM), GPU PCIe link width & generation (flagging `x8`/`x4` drops on desktop PCs; no card where Windows doesn't give the slot's link, as on most Radeon cards from the RX 5000 series on and on Intel Arc), NVMe PCIe link width & generation per SSD model and, on desktop PCs, which slot each one uses, CPU or chipset (for games that makes no difference), and dual-CCD Ryzen 9 X3D core parking (Windows' AMD Processor Driver, Balanced plan & Game Mode, plus `amd3dvcacheSvc` & Game Bar where only one CCD has 3D V-Cache).
  - *Display & VRR:* each monitor's refresh rate vs max/EDID Hz (shown as calm info on laptops/handhelds running on battery at 60 Hz) and the signal it gets (HDR, automatic color management, bits per color, and full color or the reduced 4:2:2 / 4:2:0 that makes small colored text blurry), a virtual screen that a remote play, streaming or VR program left on, desktop monitor connection (GPU vs motherboard iGPU copy-through), HAGS (with how much video memory a game may use right now, how much Windows keeps back and how much the desktop and open programs use), Windowed games optimizations, live NVIDIA G-SYNC (`nvapi64.dll`), AMD FreeSync (`amdadlx64.dll`) and Windows VRR status, the range in which your main monitor can do it, and whether overlay planes (MPO) are available or turned off in the registry.
  - *Power, USB & Audio:* active power plan gaming settings (clock cap, boost, core parking, power mode), desktop AC USB/PCIe ASPM/Fast Startup & Wi-Fi power saving, how you are connected (a cable that runs below 1 Gbps although your network adapter can do more, or your Wi-Fi's band and signal; never the network's name), mouse & controller USB topology (direct vs hub vs shared controller vs Bluetooth) + mouse acceleration, and default audio output connection/format/APO effects (flagging Bluetooth latency, and notes when the default or communications mic also uses the same headset's Hands-Free profile, and noting virtual audio and sample rates above 96 kHz; with USB sound on an Intel 500, 600 or 700 series board that has a separate TPM chip, it links to Microsoft's fix for crackling). The mouse card also says when Windows' pointer speed is above its default.
  - *Windows & Security:* Windows Game Mode, Core isolation (VBS / Memory integrity), Control Flow Guard (CFG, noting Riot Vanguard's error VAN 9002 when it is off for the whole system), what anti-cheats ask for (Secure Boot, TPM 2.0, UEFI, IOMMU and Memory integrity, and Control Flow Guard when it is turned off, with the games that need them), Fault Tolerant Heap (FTH), Windows Error Reporting (`WerSvc`), and page file size/peak usage (also when it is on a hard disk although an SSD has room, when memory nearly ran out, or when drivers hold unusually much of it).
  - *Storage, Caches & Drivers:* SMART drive health (flagging known high-write GPU driver bugs, too little free space, TRIM turned off, SSDs that get no memory from Windows any more because of an old way around blue screens, and drivers that block BypassIO), NVIDIA/AMD/DirectX shader cache status, Windows Search index size/folder & backoff policy, and Device Manager driver health, also a graphics card that runs without its own driver (plus AMD Chipset Software check on AMD PCs).
  - *Only when there is something to say:* a restart that Windows waits for, virus protection that is off, out of date or paused, Windows' desktop compositor (`dwm.exe`) holding 2 GB of memory or more or a program that has kept a CPU core busy at a very high priority, an old WinRing0 driver (Defender can remove it, and its sensor or RGB program then stops working), and leftover program settings (Image File Execution Options: a changed priority, or a program that can't start any more; and values of tweak packs that do harm, such as processor threads that programs are kept off, which *Windows tweaks* can undo).

### Windows Errors
A dedicated tab (loaded on first click) showing crashes, freezes, graphics driver resets, blue screens, bad shutdowns, hardware errors (also the ones the hardware corrected by itself), low memory, drive errors (bad blocks, retried reads, drives that stopped answering, file system damage), CPU slowdowns from power or heat limits, network adapters that stopped working and were reset, and Windows services that crashed or stopped with an error, recorded by Windows and explained in plain words.

- Repeats of the same problem are grouped on one card that says how many times it happened. The colors: red for crashes and blue screens, blue for the graphics driver, amber for freezes, bad shutdowns, hardware, drives, network resets and low memory, gray for services and CPU slowdowns. There is a **Show more** pagination when more than 30 groups match.
- The card at the top says how many problems there are, how many are new and of which kinds, and a row of days shows when they happened: a small square for each problem, or a number per day for 30 days.
- Each card says in one sentence what happened. The area with the colored edge says where it happened and what helps: amber means you can do something, green that ZeroHook blocks that file already, gray that only the usual causes are known.
- Each crash shows how long the program had been running, so a crash at launch is easy to tell apart from one after hours of play.
- **Blue screens** name their stop code (49 codes are explained in plain words, some of them down to the kind of error the code's values describe) and show what Windows' crash file says: the program Windows was working for and the drivers in the crash, each driver from another company with its maker, since one of them is often the cause. ZeroHook reads only those names, codes and times from the file. **Copy crash file to Desktop** puts the file on your Desktop for whoever is helping you, as Windows keeps crash files in a folder only admins can open; a crash file holds part of what was in memory, so only send it to someone you trust. Without a crash file, the card says why when a setting is behind it (crash files turned off, no page file, or only the one big `MEMORY.DMP`) and how to get one next time. A note shows when Intel XTU, ThrottleStop or HYDRA runs on the PC: an unstable undervolt or overclock is a common cause. The card for a restart without a proper shutdown names the stop code too when Windows noted one, or the blue screen it belongs to. A power button that was held down counts as a bad shutdown, not as a blue screen.
- **Corrected hardware errors (HW corrected):** the hardware errors Windows logs as warnings because the hardware found and fixed them by itself (WHEA-Logger): a PCIe link that had to send data again, a CPU core's cache, memory ECC. Nothing was lost, but regular ones mean a part isn't fully stable, and a steady stream can cause small stutters. Each card names the part from the event's own fields (the graphics card, NVMe SSD, network card or other device on that PCIe link, found from its bus location; the CPU core by its APIC ID, with a count per core; the memory module) and says what usually causes it there: a riser cable, a card that isn't fully seated or a PCIe generation the link can't hold, a Curve Optimizer value or FCLK on Ryzen, an overclock, undervolt or XMP/EXPO profile, and the BIOS update for 13th and 14th gen Core desktop CPUs. Repeats are grouped per part, and when Windows logged more than the newest 300 that ZeroHook reads, the card says the real count is higher.
- Click a kind at the top (crashes, freezes ...) to show only that type, or use the search box (`Ctrl+F` with inline `×` clear) to filter by app, game, DLL or error code.
- Each card has an icon in the color of its kind of problem. A small red number on the tab counts the kinds of problem that are new since you last looked. It leaves out apps you hid and what is harmless, and goes away when you open the tab.
- **Hide this app** for programs you don't care about; **New** marks problems since you last looked. **Show details** opens the whole explanation and what Windows recorded, **Copy** confirms with `Copied!`, and **Open Event Viewer** opens Windows Event Viewer directly.
- **Repair Windows files** has Windows check its own files and repair damaged ones, for when crashes point at Windows' own files. It runs the two commands you would otherwise type into a console, `DISM /Online /Cleanup-Image /RestoreHealth` and then `sfc /scannow`, shows how far each one is, and says in one plain sentence what came of it and what to do next. It usually takes 10 to 30 minutes and can download files from Windows Update. **It can't be undone:** what Windows has replaced stays replaced, also after Restore Everything. You can stop it at any time; Windows may still finish the part it is on by itself. It never starts on its own, and not while Windows waits for a restart or installs updates.
- **Mod logs:** when a modded game crashes or freezes, ZeroHook reads the **ReLimiter**, **UE4SS** (noting active **Ultra+** mods), **REFramework**, **ReShade** and **RED4ext** (Cyberpunk 2077) logs in the game's folder (Xbox app / Game Pass games included) and shows the warnings and errors from the session that crashed, the loaded mods/add-ons and installed REFramework plugins/scripts, and any crash dump UE4SS or REFramework saved. RED4ext's row names the plugins it left out because they don't fit the game's version; when **Special K** caught the crash itself, its row leads to its report. For **RHI** crashes, freezes or .NET errors, it reads RHI's crash and session logs in `%LOCALAPPDATA%\RHI\logs` under **App log** (redacting user names, SIDs and tokens). Copy, Copy All and Save Report take only the type of the error, RHI's version, the log's file name and counts from it; its messages and activity stay on your PC. Each log has its own row; **Show lines** opens what its log says and **Show dump** shows the crash dump.
- **Graphics driver resets:** when the graphics card or a part of it didn't answer in time, Windows has it reset. ZeroHook knows it from Windows' own entry, from the words of NVIDIA's driver ("TDR occurred"), or, where the event logs have neither, from Windows' own reports in `C:\Windows\LiveKernelReports` (only their code and time are read). One reset is one entry, whoever noted it. When a game crashes or freezes right after one, its card says so.
- **Snipping Tool:** its crashes and freezes are explained.
- **Explorer crashes in the taskbar:** when Explorer crashes in a Windows file that draws the taskbar (such as `Windows.UI.Xaml.dll`), the card names the program that changes the taskbar from inside Explorer, if there is one (TranslucentTB, Windhawk, ExplorerPatcher, StartAllBack, StartIsBack, Start11, Start10 or Open-Shell), and says what to try. ZeroHook looks at what Explorer has loaded now, not at the time of the crash, so a program you removed since then isn't named.
- **More crashes in plain words:** crashes of Windows' desktop (`dwm.exe`), of sound drivers and effects in Windows' audio engine, in Microsoft's toolkit for app windows, in ReShade add-ons and Special K, in SCSKiller's recorder, of the part of Windows that installs updates (`TiWorker.exe`), and in files a program had already unloaded, plus crashes of a program Windows couldn't identify (`bad_module_info`). A freeze of a Store app that Windows was only pausing says so.
- **Steam's crash reporter:** Steam loads `crashhandler64.dll` into its games to write crashes down, so Windows often names it as the crashed file. The card says so, and that the cause is usually the game itself or something loaded into it.
- **NVIDIA's RTX Dynamic Vibrance plugin:** a crash in it, in the copy NVIDIA's driver downloads or in a game's own `sl.deepdvc.dll`, is named and points to the **RTX Dynamic Vibrance** option. For a copy you allowed, it points to **Choose games**.
- **The NVIDIA driver's own DLSS:** a crash in `160_E658700.bin`, the copy of DLSS the NVIDIA driver downloads to `ProgramData\NVIDIA\NGX\models`, is named. Games run it in place of their own DLSS, mostly when the NVIDIA app's DLSS override is on for them; turning the override off for that game, or a driver update, is what helps. The files for NVIDIA Streamline that the driver downloads the same way (`1B0_E658703.dll` and the like, one name for all of them) are named by their folder, such as DLSS Frame Generation or Reflex.
- **Microsoft GameInput and Xbox Service:** their crashes and service errors get a note saying what they are, which versions are installed, and what helps (a newer version, not uninstalling). Crashes of **XBoxStat.exe**, old Xbox 360 controller software, are explained too.
- **Fault Tolerant Heap (FTH) diagnostic:** whenever Windows has put programs on its Fault Tolerant Heap list after repeated crashes, Windows Errors shows an amber card at the top listing the affected programs with a one-click **Clear FTH list** button (and notes FTH on matching crash cards). When FTH itself is switched off, the card says that the programs are left on the list from before.
- Read-only for event logs: ZeroHook never clears or changes Windows' event logs or the games' logs.

### Help, updates & troubleshooting
- **Guide:** a modeless accordion window (you can keep it open beside ZeroHook while toggling options) explaining every option, tool and everything ZeroHook can block — with collapsible cards and **Expand all / Collapse all**, **Options** filters (`All options`, `On this PC`, `ON`, `OFF`), a **Tabs & tools** quick-jump bar, collapsible long reference lists, live search (`Ctrl+F`, first `Esc` clears) showing `(N)` match badges on every tab, clickable cross-tab jump pills and sky-blue keyword highlights inside matching items — plus common questions and tips, such as which Steam settings to turn off and why to unplug controllers you don't use when you play with mouse and keyboard.
- **Keyboard shortcuts:** `Ctrl+F` focuses the search box on the active tab (Bloat & Overlay Blocker, Tools, Defender Exclusions — a second `Ctrl+F` goes to the search under **Also skipped**, which is there from ten entries on — and Windows Errors) or in Guide, Windows tweaks, Exclusions List, Block/Restore Selected, Game Mode list, Choose games (RTX Dynamic Vibrance), Past checks, Defender pickers (**Only the .exe files of several games**, **CFG off per game**, **Remove Selected**) and Change History; `F5` refreshes the active tab (except Tools and FPS & Latency Check); `Esc` clears active search/filters first, then closes dialogs; `Ctrl+Shift+F10` starts and ends an FPS & Latency Check, also from inside a game (you can change these keys).
- **Technical documentation:** how every block works, every option, tool, file and log, and the full block list, in one PDF: [ZeroHook-Documentation.pdf](docs/ZeroHook-Documentation.pdf).
- **Updates:** checks this repository's Releases in the background when it opens using lightweight `ETag` (`304 Not Modified`) checks (can be turned off), verifies every download against GitHub's digest / `SHA256SUMS.txt` (a release without a checksum is refused) and version checks off the UI thread with automatic retry, and installs after you agree or automatically if you tick **Install updates automatically**. If an antivirus or Windows' Smart App Control removes or blocks the new version right after that, the one from before comes back by itself. With automatic updates, Auto-Run also keeps its own copy up to date at sign-in (checked at most every 12 hours, and not again for 2 hours after a check that couldn't reach GitHub) and applies the new version's blocks straight away, so new blocks reach PCs where ZeroHook is rarely opened. **Patch notes** (under **Help & logs**) show what changed, newest version first: each change is a card with its title and a short preview (**Show more** opens the rest), and earlier versions are folded into one row each. In the newest version's notes, **Open** beside a title opens the place it is about, and **NEW** marks a tool that came with this version.
- **Start menu shortcut & taskbar:** ticking **Start menu shortcut** (under **Settings**, top right) works in both `ZeroHook.exe` and `ZeroHook.ps1` and adds ZeroHook to your Start menu (right-click it in Start to pin it to Start or the taskbar). Run as `ZeroHook.ps1`, ZeroHook also has its own taskbar button and icon instead of Windows PowerShell's, so you can pin it straight to the taskbar. Both start ZeroHook's protected copy in `C:\ProgramData\ZeroHook` (the one Auto-Run uses, which only admins can change and which ZeroHook brings up to date whenever you run a newer version; an older version never replaces a newer copy), ask for administrator rights straight away with one UAC prompt, and keep working after the file in Temp is deleted. In script mode the PowerShell console stays hidden and the taskbar button's right-click menu has no PowerShell entries.
- **Settings and Help & logs (top right):** **Settings** has three tick boxes: **Check for updates on start**, **Install updates automatically** and **Start menu shortcut**. **Help & logs** has **Patch notes**, **Save Report**, **Open Logs** (the folder with ZeroHook's logs), **Debug Mode** (detailed logging for 24 hours including the next Auto-Run; the button is yellow while it is on) and **Share System Scan**.
- **Privacy on screen (`%USERNAME%`):** ZeroHook masks your Windows user name on screen so screenshots stay private (click `%USERNAME%` in logs or Defender Exclusions to reveal/hide it locally; saved logs, reports and scans always mask user/display names, emails, cloud orgs, UNC servers, computer names, VPN tunnel names, MAC addresses, home network addresses (192.168.x.x, 10.x.x.x and so on), IPv6 addresses, Steam IDs and secondary/signed-in accounts).

---

## What ZeroHook Blocks

Everything below comes straight from the lists in `ZeroHook.ps1`. **Block Everything** blocks the first group. The options under **What to block** add the rest, only while they're ticked, and unticking one puts back what it changed. Items on your Exclusions List are always left alone. Click a heading to open it.

### Blocked by Block Everything

<details>
<summary><b>Overlay and capture hooks</b>: 65 files from 12 apps and a few tools</summary>

| App | Files |
|---|---|
| Steam | `GameOverlayRenderer.dll`, `GameOverlayRenderer64.dll`, `SteamOverlayVulkanLayer.dll`, `SteamOverlayVulkanLayer64.dll`, `VkLayer_steam_fossilize.dll`, `VkLayer_steam_fossilize64.dll` |
| Discord | `DiscordHook.dll`, `DiscordHook32.dll`, `DiscordHook64.dll`, `DiscordOverlay.dll`, `discord_clips.exe` |
| Epic / EOS | `EOSOVH-Win32-Shipping.dll`, `EOSOVH-Win64-Shipping.dll` |
| EA / Origin | `IGO32.dll`, `IGO64.dll` |
| Ubisoft Connect | `overlay.dll`, `overlay32.dll`, `overlay64.dll` |
| GOG Galaxy | `GalaxyOverlay.dll`, `OverlayInjector.dll`, `overlay_mediator_x64_Release.dll`, `overlay_mediator_Win32_Release.dll`, `overlay_mediator_x64_ReleaseWithLogging.dll`, `overlay_mediator_Win32_ReleaseWithLogging.dll`, `swhx_injection_helper_x64_Release.dll`, `swhx_injection_helper_Win32_Release.dll`, `swhx_injection_helper_x64_ReleaseWithLogging.dll`, `swhx_injection_helper_Win32_ReleaseWithLogging.dll`, `proxyvulkan_x64_Release.dll`, `proxyvulkan_Win32_Release.dll`, `proxyvulkan_x64_ReleaseWithLogging.dll`, `proxyvulkan_Win32_ReleaseWithLogging.dll` |
| Overwolf | `OWClient.dll`, `OWExplorer.dll`, `OWUtils.dll`, `ow-graphics-hook.dll`, `ow-graphics-hook32.dll`, `ow-graphics-hook64.dll`, `ow-graphics-vulkan.dll`, `ow-vulkan-overlay32.dll`, `ow-vulkan-overlay64.dll`, `ow-obs-vulkan32.dll`, `ow-obs-vulkan64.dll` |
| OBS / Streamlabs | `graphics-hook32.dll`, `graphics-hook64.dll`, `obs-vulkan32.dll`, `obs-vulkan64.dll` |
| Medal | `medal-hook32.dll`, `medal-hook64.dll`, `medal-vulkan32.dll`, `medal-vulkan64.dll`, `medal-vulkan64-v2.dll` |
| RTSS / RivaTuner | `RTSSHooks.dll`, `RTSSHooks64.dll`, `RTSSVkLayer32.dll`, `RTSSVkLayer64.dll` |
| NVIDIA | `nvspcap.dll`, `nvspcap64.dll` |
| AMD | `amddvr64.dll`, `amdihk64.dll`, `amdihk32.dll` |
| FPS counter, DualSense controller tools | `k_fps.dll`, `k_fps64.dll`, `DualSenseWirelessController.dll`, `PS5Controller.dll` |

Blocked with a *Deny Read & Execute* permission for Everyone, so no program can load them. No file is deleted or edited. Steam's Fossilize files follow the **Steam Fossilize** option (on by default), and AMD's overlay hook (`amdihk64.dll`, `amdihk32.dll`) the **AMD overlay** option. ZeroHook also finds these apps in custom install folders (from their uninstall entries, running launchers and Vulkan manifests). The copies of NVIDIA's capture DLL that the NVIDIA App keeps in its update folder (`C:\ProgramData\NVIDIA Corporation\NVIDIA App\UpdateFramework`) are left alone, and ZeroHook puts back any that an earlier version blocked: games never load them, and blocking them can make NVIDIA App updates fail with error `0x80070005`.

</details>

<details>
<summary><b>Vulkan implicit layers</b>: the overlay and recording layers of Steam, Discord, Epic, OBS, Medal, Bandicam, Mirillis Action, PlayClaw, iTop Screen Recorder, FPS Monitor, Overwolf, RTSS, Razer, GOG Galaxy, EVGA Precision X1 and CapFrameX, and the layer of the mod DLSS 5 Vulkan Bridge</summary>

Layers whose manifest file name contains `steam`, `discord`, `epic`, `eos`, `obs`, `medal`, `rtss`, `rivatuner`, `razer`, `galaxy_overlay`, `dlss5-vk-bridge`, `cfx_osd_vklayer`, `bdcamvk`, `playclaw`, `isr-overlay-vulkan`, `fpsmon` or `mirillisaction`, and Overwolf's and EVGA Precision X1's layers, found by their folder (`overwolf`, `precision x1`). A layer that is only kept in such a folder, such as a game's own layer in a Steam library, is left alone.

`dlss5-vk-bridge` is DLSS 5 Vulkan Bridge, a mod and no overlay: it adds DLSS 5 to Vulkan games, but its layer is loaded into every Vulkan game, and in games that use DLSS it can run DLSS a second time. If you play a Vulkan game with it, untick **DLSS 5 Vulkan Bridge** under **What to block** on the first tab. The mod's page also has a ReShade add-on, which only loads in the game you put it into.

`bdcamvk`, `playclaw`, `isr-overlay-vulkan` and `mirillisaction` belong to the recorders Bandicam, PlayClaw, iTop Screen Recorder and Mirillis Action (found by its folder `Mirillis` too), `fpsmon` to FPS Monitor. Their layers are loaded into every Vulkan game, also while the program is closed. Without its layer, a program may not show its overlay in Vulkan games or record them in its game mode; recording the screen or a window usually still works. If you need one, put it on the **Exclusions List**. The first **Block Everything** asks too: the recorders are under **Recording & streaming**, FPS Monitor under **RTSS app and overlay**.

`cfx_osd_vklayer` belongs to CapFrameX's overlay. Its installer registers the layer for every Vulkan game, so it is loaded there even while CapFrameX is closed, but only CapFrameX's own overlay in Vulkan games needs it: recording works without it. While CapFrameX is set to draw its overlay inside the game (CapFrameX in-game), ZeroHook leaves the layer on by itself. To keep it on in any case, put it on your Exclusions List; unticking **CapFrameX Vulkan layer** under **What to block** on the first tab does that too. While the layer is blocked, CapFrameX's Info page shows it as not registered and suggests reinstalling CapFrameX: you don't need to.

The layers are registered for the whole PC or for your account:

- `HKLM:\SOFTWARE\Khronos\Vulkan\ImplicitLayers`
- `HKLM:\SOFTWARE\WOW6432Node\Khronos\Vulkan\ImplicitLayers`
- `HKCU:\SOFTWARE\Khronos\Vulkan\ImplicitLayers`
- `HKCU:\SOFTWARE\WOW6432Node\Khronos\Vulkan\ImplicitLayers`

Each layer is marked as disabled in its registry entry; the manifest file stays where it is. Steam, Epic and GOG Galaxy can turn their layers back on when they start, so with Auto-Run on ZeroHook turns them off again after every sign-in and 20 seconds after those launchers start, and the small round arrow beside the Vulkan layers on the first tab (**Reapply Vulkan**) does it right away.

</details>

<details>
<summary><b>Xbox Game Bar and Game DVR</b>: background capture, startup tips and the Xbox button</summary>

- Background recording (`AppCaptureEnabled`, `GameDVR_Enabled`), so Windows doesn't record your gameplay in the background.
- Startup tips (`ShowStartupPanel`), turning off Game Bar's 'Show tips when I start a game' popup banner (independently excludable via Exclusions List).
- The controller's Xbox button opening Game Bar over your game (`UseNexusForGameBarEnabled`, separate setting from Game DVR so it can be allowed independently in **Controllers** (Tools tab) or the **Exclusions List**). Steam can use the button instead. If you keep **Recording & streaming** in the first Block Everything's window, the Xbox button stays too. On a gaming handheld (ROG Ally, Legion Go, MSI Claw and others) that window has a line of its own for it, ticked already, because most handhelds have no Windows key for `Win+G`.
- Game Bar itself stays installed and updated (`Win+G` still opens it, it just doesn't record while the block is on). The **Game Bar background** option (off by default) only keeps Game Bar (and Windows 11's Edge Game Assist widget) from starting on their own in the background.
- **Windows Game Mode's switch and AMD's 3D V-Cache / PPM services are never touched**, so dual-CCD Ryzen core parking keeps working (verified via Windows' Effective Power Mode API, even with **Game Bar background** ticked). Windows' list of games changes only when you click a game, **Remove** or one of the **Add** buttons in the **Game Mode list** window, and the **Live DLL Hooks** tab can verify live that Game Mode turns on while you play.

</details>

<details>
<summary><b>Vendor background services</b>: 55 names and patterns in 16 groups, set to Manual</summary>

| Vendor | Service names (`*` matches anything) |
|---|---|
| MSI (MSI Center, Mystic Light) | `MSI_*`, `MSICenter*`, `MysticLight*`, `Mystic_Light*`, `LightKeeper*`, `VoiceControlService` |
| ASUS (Armoury Crate, Aura, ROG) | `ArmouryCrate*`, `AsusCertService`, `ASUS*`, `LightingService*`, `ROGLiveService*`, `ROG Live Service*`, `Aac3572MbHal*`, `GameSDK Service`, `SONiXDDRService` |
| Corsair (iCUE) | `Corsair*`, `iCUE*` |
| Gigabyte (Control Center, RGB Fusion, EasyTune) | `Gigabyte*`, `GBT_*`, `RGBFusion*`, `SelLed*`, `EasyTuneEngineService`, `GBTECService` |
| ASRock (Polychrome) | `ASRock*`, `AsrPolychrome*` |
| Kingston (FURY CTRL) | `Kingston*`, `FuryCtrl*`, `FURYcontroller*`, `FURY_controller*`, `KCCService*` |
| Samsung (Magician, Data Migration) | `SamsungMagician*`, `Samsung Magician*`, `CMigrationService` |
| Logitech (G HUB) | `LGHUB*`, `logi_lamparray*` |
| Razer (Synapse, Cortex) | `Razer*`, `CortexLauncherService` |
| SteelSeries | `SteelSeries*` |
| OpenRGB, SignalRGB | `OpenRGB*`, `SignalRgb*` |
| ATK HUB, ATK V HUB | `AtkHub*`, `AtkVHub*` |
| HP (myHP / HP Support helpers, Print and Scan Doctor) | `HPAppHelperCap`, `HPDiagsCap`, `HPNetworkCap`, `HPSysInfoCap`, `HP Comm Recover`, `HPPrintScanDoctorService`, `HPAppPrintScanDoctorService` |
| Cloud storage | `OneDrive`, `Dropbox` |
| Adobe updaters | `Adobe*Update*`, `Adobe*Updater*`, `ARMservice` |
| AOC (G-Menu) | `AOCDTAOCGMenuService` |

Set to *Manual* and stopped, so they no longer start with Windows; the app can still start them when you open it. NZXT CAM's services (`NZXT*`, `CAMHelper*`, `CAMService`) are only blocked with **Block NZXT CAM**, because CAM also runs fan and pump curves. MSI OLED Care (burn-in protection for OLED screens) is never blocked. ASUS GPU Tweak and GIGABYTE's AORUS Engine are never blocked either, because they set your graphics card's overclock, undervolt and fan curve at sign-in. On laptops and handhelds, ASUS Optimization (`ASUSOptimization` and its hotkey task) is kept, because it can run the Fn keys. On a ROG Ally (where Armoury Crate SE is installed, which ASUS supports only on the ROG Ally series), Armoury Crate SE's service (`ArmouryCrateSEService`), `ArmouryCrateControlInterface`, ROG Live Service and its Aura lighting service (`LightingService`) are kept, and ROG Screen Manager keeps starting with Windows: the Command Center and Armoury Crate buttons, Desktop Mode and the joystick lights need them. MyASUS's helpers are blocked there too, unless you tick **MyASUS** when the first Block Everything asks what to keep.

</details>

<details>
<summary><b>Startup apps, startup shortcuts and vendor scheduled tasks</b>: 86 names in 27 groups</summary>

Startup entries with one of these words in their name or program, Startup-folder shortcuts with one in their name, and scheduled tasks (not Windows' own) with one in their name or folder:

| Vendor or app | Words |
|---|---|
| MSI | `msi center`, `msicenter`, `msi companion`, `msi_tracefps`, `msi_gamebar`, `mystic light`, `mysticlight`, `mystic_light`, `dragon center`, `lightkeeper`, `ledkeeper2` |
| ASUS | `armoury crate`, `armourycrate`, `asus aura`, `aura sync`, `asus`, `rog live`, `rogscreenmanager` |
| Corsair | `corsair`, `icue`, `cuepkg` |
| Gigabyte | `gigabyte`, `gcc`, `rgb fusion`, `rgbfusion`, `easytune` |
| ASRock | `asrock`, `polychrome` |
| Kingston | `kingston`, `fury ctrl`, `furyctrl`, `furycontroller` |
| G.SKILL (Trident Z Lighting Control) | `trident z lighting` |
| Samsung | `samsung magician`, `samsungmagician` |
| Logitech (G HUB, Logitech Download Assistant) | `lghub`, `logitech g hub`, `logitech download assistant`, `logi download assistant`, `logilda`, `logi_download_assistant`, `logidownloadassistant` |
| Razer | `razer` |
| SteelSeries | `steelseries` |
| HyperX (NGENUITY) | `ngenuity` |
| OpenRGB, SignalRGB | `openrgb`, `signalrgb` |
| RivaTuner (RTSS): its own start with Windows, turned off with its hook DLLs and kept while they are on your Exclusions List | `rtss`, `rivatuner` |
| ATK HUB, ATK V HUB, VGN HUB | `vgn hub`, `vgnhub`, `atk hub`, `atkhub`, `atk v hub`, `atkvhub` |
| Cloud storage (OneDrive, Dropbox, Google Drive) and Adobe | `onedrive`, `dropbox`, `googledrivefs`, `drive file stream`, `adobe`, `creative cloud` |
| Browsers starting at sign-in (Edge, Chrome, Opera, Opera GX) | `microsoftedgeautolaunch`, `googlechromeautolaunch`, `opera stable`, `opera gx stable`, `opera gx browser assistant`, `browser_assistant.exe` |
| Microsoft Office (Send to OneNote, Office Startup Boost) | `send to onenote`, `onenotem.exe`, `office startup boost` |
| Overwolf | `overwolf` |
| BlueStacks | `bluestacks services`, `bluestacksservices`, `bluestackshelper` |
| MuseHub | `musehub` |
| HP Support Assistant, HP Print and Scan Doctor, McAfee upgrade prompt | `hp support assistant`, `hp print scan doctor`, `mcafeetsk\oobeupgrader` |
| AMD (StartDVR recording task, legacy Dual-Core Optimizer) | `startdvr`, `amd_dc_opt` |
| LG Monitor App Installer | `lg monitor app installer` |
| AOC G-Menu | `aoc g-menu`, `displaytune` |
| Turtle Beach (Swarm II; Waves audio driver untouched) | `turtle beach swarm`, `turtle beach device service` |
| XboxStat (Xbox 360 Accessories, 2009) | `xboxstat` |

Short words (`gcc`, `rtss`) only match as whole words, and `asus` only at the start of a word (*AsusUpdateCheck*, not *AtlasUserUpgrade*). Startup entries are switched off the way Task Manager does it, shortcuts are moved to a backup folder, and tasks are disabled. NZXT CAM's entries follow **Block NZXT CAM**. A OneDrive or Dropbox folder in a program's path doesn't count, so a program kept in your OneDrive Documents isn't taken for OneDrive, and a task of your own that only has OneDrive, Dropbox or Adobe in its name is left alone. The Microsoft Store version of MSI Center is stopped from starting with Windows too (its Store startup task, matched by its name). MSI Center can also leave tasks of its own updates behind (`MSI Task Host - Push` and a number, found by the `PushCast` folder of their program) that start it again at every sign-in, even when its services are blocked: they're turned off too.

</details>

<details>
<summary><b>Microsoft Edge in the background</b>: 2 settings</summary>

- Microsoft Edge running after you close it
- Microsoft Edge startup boost (starts Edge at sign-in)

Set as Microsoft's *Recommended* Edge policies, so you can still turn them back on in Edge's settings. Any policy makes Edge count as managed, which would turn off its Secure DNS, so ZeroHook keeps Secure DNS the way you set it in Edge: off, only the provider you chose, or automatic, Edge's default (always automatic when more than one Windows account on the PC uses Edge). The same goes for Chrome and Brave with **Browser AI** or **Privacy**. The **Guide** says how to change it while ZeroHook's settings are in the browser (**Options > Secure DNS in Chrome, Edge and Brave**).

</details>

### Options that are on by default

<details>
<summary><b>Steam Fossilize</b> (on): Steam's shader-recording Vulkan layer</summary>

- **Files:** `VkLayer_steam_fossilize.dll`, `VkLayer_steam_fossilize64.dll`
- **Vulkan layer:** Steam's Fossilize layer

In some launches Steam makes Fossilize run thousands of times every frame, which hurts 1% lows. Steam still downloads its shader pre-caches.

</details>

<details>
<summary><b>Steam web helper</b> (on, PCs with Steam): Steam's Chromium web-view hardware acceleration</summary>

- **Steam settings (`HKCU\Software\Valve\Steam`):** GPU accelerated rendering (`GPUAccelWebViewsV3 = 0`), hardware video decoding (`H264HWAccel = 0`)

Lowers `steamwebhelper.exe` GPU and memory overhead during games. Restart Steam afterwards; store, library and chat keep working normally. Untick it if you use Steam's Big Picture mode (on a handheld or a TV): the CPU then draws all of it, so it can scroll less smoothly and use more power.

</details>

<details>
<summary><b>AI services</b> (on): AI apps and services that run in the background</summary>

- **Services (Manual):** `CoworkVMService*`, `CodexSandboxService*`, `WSAIFabricSvc` (Claude, ChatGPT, Windows AI Components Host)
- **Startup:** `Gemini`, `*\Google\Gemini\GeminiAppLauncher.exe*`, `Microsoft.Copilot_*`, `Claude`, `*\AnthropicClaude\*`, `Claude_*`, `AnthropicPBC.Claude_*`, `OpenAI.Codex_*` (Gemini app, Microsoft Copilot app, Claude app and its Microsoft Store versions, ChatGPT / OpenAI Codex Store app)
- **Scheduled tasks:** `\Microsoft\Office\Office Actions Server`, `\Microsoft\Office\Office Startup Maintenance`
- **Windows settings (Windows 11):** Windows Recall (`DisableAIDataAnalysis`, `AllowRecallEnablement`); Click To Do (`DisableClickToDo`); Windows Settings AI agent (`DisableSettingsAgent`); Paint AI (`DisableCocreator`, `DisableImageCreator`, `DisableGenerativeFill`); Notepad AI (`DisableAIFeatures`); Windows Copilot 23H2 policy (`TurnOffWindowsCopilot`); Microsoft Copilot app running in the background (`LetAppsRunInBackground_ForceDenyTheseApps`)

Chat and Office keep working. The Claude and ChatGPT apps' local agent workspace or sandbox may need this unticked.

</details>

<details>
<summary><b>Telemetry</b> (on): usage data, tips and suggestions</summary>

- **Services:** `HpTouchpointAnalyticsService`, `Autodesk CER Service`, `AUEPLauncher`, `UDCService` (Lenovo's Universal Device Client, set to Manual), `IJPLMSVC` (Canon's printer Extended Survey Program), `ESRV_SVC_*`, `USER_ESRV_SVC_*`, `SystemUsageReportSvc_*`, `Intel(R) SUR QC SAM`, `IntelCollectorService`, `IntelTelemetryAgent` (Intel Computing Improvement Program)
- **Startup:** `AF_counter_*`, `AF_uuid_*` (AppsFlyer tracking IDs), `StartAUEP` (AMD User Experience Program)
- **Scheduled tasks:** `\Mozilla\*Default Browser Agent*`, `\GoogleUserPEH\*`, `\Microsoft\Office\OfficeTelemetryAgent*`, `\Microsoft\Office\Office Performance Monitor`, `\NvTmRep*`, `\NvTmMon*`, `\HP\Consent Manager Launcher*`, `\Microsoft\Office\Office ClickToRun Service Monitor`, `\StartAUEP`, `\AMDInstallUEP`, `\Microsoft\Windows\Customer Experience Improvement Program\*`, `\Microsoft\Windows\Feedback\Siuf\*`, `\Microsoft\Windows\Flighting\FeatureConfig\UsageDataReporting`, `\Microsoft\Windows\Flighting\FeatureConfig\BootstrapUsageDataReporting`, `\Microsoft\Windows\Flighting\FeatureConfig\GovernedFeatureUsageProcessing`, `\Microsoft\Windows\Flighting\FeatureConfig\UsageDataFlushing`, `\Microsoft\Windows\Flighting\FeatureConfig\UsageDataReceiver`, `\Microsoft\Windows\Sustainability\SustainabilityTelemetry`, `\SoftLanding\*`, `\Lenovo\UDC\*`, `\Intel\Intel Telemetry*`, `\IntelSURQC-Upgrade-*`, `\USER_ESRV_SVC_*`
- **Windows settings:** Windows tips and suggestions (SoftLanding); Windows tips for your account (SoftLanding); Get tips and suggestions when using Windows; Suggested apps Windows installs by itself; 'Finish setting up your device' screen after updates; Windows welcome screen after updates; App suggestions in Start; Suggested content in Settings (recommendations, tips, offers); Fun facts, tips and promotional overlays on the lock screen; OneDrive and Microsoft 365 banners in File Explorer; Tips, shortcuts, app recommendations and account/OneDrive nags in Start (Windows 11); Suggested websites in Start (Windows 11); Account-related notifications in Windows Settings; Suggested apps in Windows Share dialog (Windows 11); Windows 'Suggested' promotional toast notifications; Windows CEIP policy; Malicious Software Removal Tool telemetry reporting; Windows responsiveness telemetry (PerfTrack); Application Impact Telemetry (AIT); Windows Application Compatibility inventory collector (never `DisableEngine`); Microsoft's diagnostics of program installs, of the Windows functions in use, and of file and registry use (Install Tracing, API Sampling and Application Footprint, Windows 11 24H2+); NVIDIA Control Panel telemetry opt-out (on NVIDIA PCs); Microsoft Office telemetry policies (when Office is installed); Visual Studio CEIP and survey prompts opt-out (on Visual Studio PCs)

</details>

<details>
<summary><b>Windows extras</b> (on): Windows telemetry, Phone Link, Cross-Device Resume, Power Automate at startup, Windows Search web/cloud/highlights</summary>

- **Services:** `DiagTrack`, `MapsBroker`, `IpOverUsbSvc` (DiagTrack is set to Disabled; Downloaded Maps Manager and Windows Phone IP over USB Transport to Manual)
- **Startup:** `Microsoft.PowerAutomateDesktop_*`, `Microsoft.YourPhone_*`, `MicrosoftWindows.CrossDevice_*` (Power Automate's, Phone Link's and Cross Device Experience's startup tasks)
- **Scheduled tasks:** `\Microsoft\Windows\Application Experience\MareBackup`, `\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser*`, `\Microsoft\Windows\Application Experience\ProgramDataUpdater`, `\Microsoft\Windows\Application Experience\StartupAppTask`, `\Microsoft\Windows\Diagnosis\UnexpectedCodepath`, `\Microsoft\Windows\Autochk\Proxy`, `\Microsoft\Windows\DiskDiagnostic\Microsoft-Windows-DiskDiagnosticDataCollector`
- **Windows settings:** Phone Link and Cross Device running in the background; Cross-Device Resume and OneDrive Resume (Windows 11); Phone panel in the Start menu (your phone stays linked, Windows 11); Windows DiagTrack ETW boot loggers (`AutoLogger-Diagtrack-Listener`, `Diagtrack-Listener`); Bing web results, cloud content search and search highlights in Windows Search

To keep the phone panel, put it on the **Exclusions List**. It also stays when *Phone Link running in the background* is on that list.

</details>

<details>
<summary><b>WebView2 apps</b> (on): Widgets and the news feed, Windows Search's WebView2 processes, Teams, Microsoft 365 Copilot and the Microsoft Start feed at startup</summary>

- **Startup:** `MSTeams_*`, `MicrosoftTeams_*`, `*\WindowsApps\MSTeams_*\ms-teams.exe*`, `Microsoft.StartExperiencesApp_*`, `Microsoft.M365Companions_*`, `Microsoft.MicrosoftOfficeHub_*` (Microsoft Teams' unified and personal startup tasks and Run entry, the Microsoft Start feed app's startup task, Microsoft 365 Companions' Calendar/Files/People startup tasks, and Microsoft 365 Copilot / Office Hub's `WebViewHostStartupId` startup task)
- **Windows settings:** Widgets board and news feed (Windows 11, with local Group Policy fallback on Pro/Enterprise); Widgets on the lock screen and Widgets board (Windows 11 24H2+); Lock screen widgets in your own Windows settings (Windows 11 24H2+); Widgets board and Widgets service running in the background (Windows 11); News and interests on the taskbar (Windows 10); Windows Search's WebView2 background processes (Windows 11); Microsoft 365 Copilot app running in the background (Windows 11)
- **If you untick it:** ZeroHook asks first and says what these hidden browsers cost while you play: usually 200 to 700 MB of RAM, some video memory, and GPU and CPU time

</details>

### Options that are off by default

<details>
<summary><b>Background updaters</b> (off): browser, driver and app updaters</summary>

- **Services:** `edgeupdate`, `edgeupdatem`, `GoogleUpdaterService*`, `GoogleUpdaterInternalService*`, `gupdate`, `gupdatem`, `MozillaMaintenance`, `brave`, `bravem`, `NordUpdaterService`, `OverwolfUpdater`, `FoxitReaderUpdateService*`, `FoxitPDFReaderUpdateService*`, `FoxitPhantomPDFUpdateService*`, `FoxitPDFEditorUpdateService*`, `PlexUpdateService`, `OneDrive Updater Service`, `IntuitUpdateService*`, `CloudflareWARPUpdater`, `DellClientManagementService`, `EaseUS UPDATE SERVICE`, `DSAService`, `DSAUpdateService`, `ONLYOFFICE Update Service`
- **Startup:** `GoogleUpdaterTaskUser*`, `*\GoogleUpdater\*\updater.exe*`, `BrotherSoftwareUpdateNotification`, `*\Brother\SoftwareUpdateNotification\*`, `CometUpdaterTaskUser*`, `BraveSoftware Update`, `*\BraveSoftware\Update\*\BraveUpdateCore.exe*`, `Autodesk Access`, `*\AdODIS\V1\Access\AdskAccessCore.exe*`, `SunJavaUpdateSched`, `*\Java\Java Update\jusched.exe*`, `nefarius_*_Updater`, `*\Nefarius Software Solutions\*_Updater.exe*`, `Gaijin.Net Updater`, `*\Gaijin\*\gjagent.exe*`
- **Scheduled tasks:** `\MicrosoftEdgeUpdate*`, `\GoogleSystem\GoogleUpdater\*`, `\GoogleUser\GoogleUpdater\*`, `\GoogleUpdateTask*`, `\Mozilla\Firefox Background Update*`, `\Opera GX scheduled*`, `\Opera scheduled*`, `\BraveSoftwareUpdateTask*`, `\AMD Install Manager*`, `\Ubisoft\Ubisoft Connect Background Update*`, `\AMDInstallLauncher`, `\AMDLinkUpdate`, `\ModifyLinkUpdate`, `\AMDScoSupportTypeUpdate`, `\NvDriverUpdateCheckDaily*`, `\NVIDIA App SelfUpdate*`, `\PerplexityUser\CometUpdater\*`, `\ZoomUpdateTaskUser*`, `\Microsoft\VisualStudio\Updates\BackgroundDownload`, `\Microsoft\VisualStudio\VSIX Auto Update`, `\Overwolf Updater Task*`, `\klcp_update*`, `\AMDAutoUpdate`, `\MEGA\MEGAsync Update Task*`, `\EqualizerAPOUpdateChecker`, `\AmdX3DInstaller`, `\Microsoft\Office\Office Feature Updates*`, `\Microsoft\Office\Office Automatic Updates*`, `\Microsoft\Office\Office Serviceability Manager`, `\Microsoft\VisualStudio\Updates\*`, `\nefarius_*_Updater*`, `\HidHide_Updater*`, `\ViGEmBus_Updater*`, `\Mozilla\Zen Background Update*`, `\VivaldiUpdateCheck-*`, `\FxSound\Update`, `\GyazoUpdateTask*`, `\AWCC\Update`, `\NefariusVirtualPadDriverServiceUpdater*`, `\CorelUpdateHelperTask*`, `\Microsoft\Windows\Speech\SpeechModelDownloadTask`
- **Windows settings:** Windows Update peer-to-peer sharing (Delivery Optimization, `DODownloadMode = 0`); Apps installed by the motherboard's BIOS at every start (WPBT); Apps Windows installs by itself when you plug in a device (monitors, mice ...); Windows speech model updates (voice typing and speech voices, `AllowSpeechModelUpdate = 0`)

Firefox and Opera still update when opened. Chrome, Edge and WebView2 (which many apps use) stop updating in the background: open the browsers' About page to update Chrome and Edge. Office updates from File > Account > Update Options. Windows and Store updates still download directly from Microsoft. The speech models you have keep working; untick this before you add a speech language, which may need that download.

</details>

<details>
<summary><b>Browser AI</b> (off): AI models and assistants in Chrome, Edge and Brave</summary>

- **Browser settings:** Chrome downloading its on-device AI model (Gemini Nano, about 4 GB); Chrome built-in on-device AI APIs for websites (`BuiltInAIAPIsEnabled = 0`); Microsoft Edge downloading its on-device AI model; Microsoft Edge built-in on-device AI APIs for websites (`BuiltInAIAPIsEnabled = 0`); Gemini in Chrome (`GeminiSettings = 1`); AI Mode in Chrome (`AIModeSettings = 1`); Brave's on-device AI models (`BraveLocalAIEnabled = 0`); Leo in Brave (`BraveAIChatEnabled = 0`)

Chrome and Edge remove a model that was already downloaded. Chrome's and Brave's are only set on PCs that have the browser. If you're signed in to Edge with a Microsoft account, Edge may ignore the switch for websites.

</details>

<details>
<summary><b>Privacy</b> (off): data Windows, Edge and Chrome send about you</summary>

- **Settings:** Optional diagnostic data (Windows sends only the required data); Limit diagnostic log collection sent to Microsoft; Limit crash dump collection sent to Microsoft; Extra files Microsoft asks for after a crash report (`DontSendAdditionalData = 1`); Advertising ID for personalized ads in apps; Tailored experiences (tips, ads and offers based on your diagnostic data); Windows asking for your feedback; Activity history; Windows tracking app launches to improve Start and search results; Cross-device cloud clipboard sync (keeps local `Win+V` history); Websites accessing your Windows language list; Inking, typing and dictionary linguistic telemetry; Online tips and help cards fetched by Windows Settings; Cloud files and account activity in File Explorer's Home (Windows 11, `DisableGraphRecentItems = 1`); Microsoft Edge optional diagnostic data (sites you visit, how you use it); Microsoft Edge sending your browsing data to personalize ads and Microsoft services; Microsoft Edge third-party search engine telemetry; Microsoft Edge promotional tips, Spotlight and feature recommendations; Microsoft Edge Shopping assistant (coupons and price tracking); Microsoft Edge web service for mistyped or failed URLs; Microsoft Edge prompts to make it your default browser; Chrome sending the addresses of pages you visit to Google ('Make searches and browsing better', `UrlKeyedAnonymizedDataCollectionEnabled = 0`, only on PCs that have Chrome)

About data sharing, not speed. Most are set as policies, and unticking gives back your own choices. Chrome's price tracking needs the last one and stops working until you untick Privacy. The first small crash report still goes to Microsoft; crash dumps on your PC and Event Viewer aren't touched.

</details>

<details>
<summary><b>Game Bar background</b> (off): Xbox Game Bar running in the background</summary>

- **Windows settings:** Game Bar running in the background (`Microsoft.XboxGamingOverlay_8wekyb3d8bbwe`) and Windows 11's Edge Game Assist in-game widget (`Microsoft.Edge.GameAssist_8wekyb3d8bbwe`), added to the `LetAppsRunInBackground_ForceDenyTheseApps` policy list (the same list ZeroHook uses for Phone Link)

Win+G still opens Game Bar; pinned widgets, party chat and Xbox notifications stop while it isn't running. Takes effect after you sign out or restart. About memory, not frames: Game Bar's recording and the Xbox button are already off with Block Everything. **Overlay status** shows whether it's blocked, and so does the list when you click the overlay hooks in the card at the top of the first tab.

</details>

<details>
<summary><b>NVIDIA telemetry</b> (off, NVIDIA only): the telemetry library DLSS loads into games</summary>

- **Files:** `NvTelemetryAPI64.dll`, `NvTelemetryAPI32.dll`, `NvTelemetryBridge64.dll`, `NvTelemetryBridge32.dll` in `Program Files\NVIDIA Corporation\NvTelemetry`

Blocked only for programs you start, such as games and launchers: NVIDIA's own LocalSystem Container service crashes without it. The NVIDIA app and GeForce Experience need the library too: while it's blocked, the NVIDIA app shows "There was a problem with NVIDIA App" and won't open until you untick the option. Ticking or unticking it restarts NVIDIA's LocalSystem Container (`NvContainerLocalSystem`), so the change applies right away instead of at the next sign-in.

</details>

<details>
<summary><b>RTX Dynamic Vibrance</b> (off, NVIDIA only): NVIDIA's AI colour filter plugin</summary>

- **Files:** `sl.deepdvc.dll` in game folders, and the copy your driver downloads to `ProgramData\NVIDIA\NGX\models\sl_deepdvc_*`

Games load it together with DLSS even when the effect is off. DLSS, Frame Generation and Reflex keep working. A broken NVIDIA update of the plugin can crash games that never use the effect; Windows Errors names the plugin when that happens. **Choose games** next to the option allows the plugin in the games you click, out of those that come with a copy of their own, and keeps it blocked in all others. The NVIDIA App's own filter is a different file, which ZeroHook doesn't block.

</details>

<details>
<summary><b>AMD overlay</b> (off, AMD only; on where the only AMD graphics is built into the CPU): AMD's overlay hook</summary>

- **Files:** `amdihk64.dll`, `amdihk32.dll` (System32, SysWOW64 and the driver folder)

AMD Software keeps running; its in-game overlay, metrics overlay and recording stop working. On by default on a PC whose only AMD graphics is the one built into the CPU, next to an NVIDIA or Intel card, also without AMD Software, after an update too unless you ticked or unticked it yourself or unticked AMD Software; a notice above the list says so when it happens.

</details>

<details>
<summary><b>AMD Software</b> (off, AMD only; on where the only AMD graphics is built into the CPU): AMD Software (Adrenalin) starting with Windows</summary>

- **Startup:** `*AMDRadeonSoftware*`, `AMDNoiseSuppression`, `*\AMD\ANR\AMDNoiseSuppression.exe*`
- **Scheduled tasks:** `\StartCN`, `\StartCNBM`, `\AMDRyzenMasterSDKTask`

Your graphics driver keeps working. Leave it off if you tune your graphics card in AMD Software. On by default on a PC whose only AMD graphics is the one built into the CPU, next to an NVIDIA or Intel card, where your games run on that card, after an update too unless you ticked or unticked it yourself, and AMD overlay with it; a notice above the list says so when it happens. When you put in an AMD graphics card later, ZeroHook unticks what it had ticked itself and puts it back (ticks from 1.4.6 or earlier stay on, with a line in the activity log).

</details>

<details>
<summary><b>AMD External Events</b> (off; on for desktops whose only AMD graphics is built into the CPU and has no screen on it): AMD's External Events Utility</summary>

- **Service:** `AMD External Events Utility` (set to Manual)

Shown only on a desktop whose only AMD graphics is the one built into the CPU, next to an NVIDIA or Intel card, while no screen is connected to the AMD graphics; never on laptops, handhelds or all-in-ones. ZeroHook looks at your screens at every launch, sign-in and Block Everything, and sets the service back to Automatic and starts it as soon as a screen is connected to the AMD graphics; with no screen found, nothing changes. On by default where it's shown, after an update too unless you ticked or unticked it yourself; a notice above the list says so when it happens.

</details>

<details>
<summary><b>Bonjour</b> (off, PCs with Apple's Bonjour): Bonjour's network name lookup add-on</summary>

- **Files:** `mdnsNSP.dll` (`Program Files\Bonjour` and `Program Files (x86)\Bonjour`)

Windows loads it into every program that looks up a network name; it only answers names that end in `.local`. iTunes, iCloud and Bonjour printing keep working. Shown only when Bonjour is installed. While it's off, Live DLL Hooks shows the add-on as `KEPT`, with **[Turn on]**.

</details>

<details>
<summary><b>Office push</b> (off, PCs with Microsoft Office): Office's background push notification task</summary>

- **Scheduled tasks:** `\Microsoft\Office\Office Background Push Maintenance` (`opushutil.exe`)

Word, Excel and PowerPoint keep working. Office and Outlook desktop push notifications (such as live document comments or alerts) may stop until you untick this. Shown only when the task is present.

</details>

<details>
<summary><b>NZXT CAM</b> (off, in the RGB protector window): NZXT CAM, only if you use it just for lighting</summary>

- **Services:** `NZXT*`, `CAMHelper*`, `CAMService`
- **Startup:** `NZXT.CAM`, `*\NZXT CAM\*`, and `NZXT CAM*.lnk` in the Startup folder
- **Scheduled tasks:** `\NZXT*`

CAM also runs fan and pump curves, so it is only blocked when you tick it.

</details>

<details>
<summary><b>Game launchers</b> (none by default, <b>Game launchers</b> button): 11 launchers starting with Windows</summary>

| Launcher | Startup entry (name or program) |
|---|---|
| Steam | `Steam`, `*\steam.exe*` |
| EA app | `EADM`, `*\EA Desktop\EALauncher.exe*` |
| Epic Games Launcher | `EpicGamesLauncher`, `Epic Games Launcher`, `*\EpicGamesLauncher.exe*` |
| GOG Galaxy | `GalaxyClient`, `*\GOG Galaxy\GalaxyClient.exe*` |
| Ubisoft Connect | `Ubisoft Game Launcher`, `*\UbisoftConnect.exe*` |
| Riot Client | `RiotClient`, `*\RiotClientServices.exe*` |
| Battle.net | `Battle.net`, `*\Battle.net Launcher.exe*`, `*\Battle.net\Battle.net.exe*` |
| Rockstar Games Launcher | `RockstarGamesLauncher`, `*\Rockstar Games\Launcher\*` |
| Xbox app | `Microsoft.GamingApp_*` (the Xbox app's startup task) |
| Playnite | `Playnite.lnk` in the Startup folder |
| Discord | `Discord`, `DiscordPTB`, `DiscordCanary`, `*\SquirrelMachineInstalls\Discord.exe*` |

Games still open their launcher when you start them, and with Auto-Run on, Steam, Epic, GOG Galaxy, EA app, Ubisoft Connect and Discord overlay and Vulkan layer blocks are still re-applied 20 seconds after they start.

</details>

<details>
<summary><b>Windows tweaks</b> (none by default, <b>Windows tweaks</b> button): 27 optional, reversible Windows settings</summary>

| Tweak | What it changes | Good to know |
|---|---|---|
| Fault Tolerant Heap (FTH) off | `HKLM\SOFTWARE\Microsoft\FTH\Enabled = 0` + clears tracked apps via `rundll32 fthsvc.dll,FthSysprepSpecialize` | x64 Windows only; needs restart (existing entries clear right away, and Restore doesn't bring them back) |
| Sleep and power diagnostic logs off | Disables `\Microsoft\Windows\Power Efficiency Diagnostics\AnalyzeSystem` and 3 power diagnostic ETW logs | Safe on desktops; on laptops/handhelds better leave it off if you use `powercfg /sleepstudy`. Windows' own Sleep Study recording keeps running |
| MMCSS background CPU reserve (`20% -> 10%`) | `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\SystemResponsiveness = 10` | Documented Microsoft floor; modest effect; needs restart |
| Windows Dynamic Lighting off | `HKCU\Software\Microsoft\Lighting\AmbientLightingEnabled = 0` | Windows 11 23H2+; leave off if you use Windows Dynamic Lighting instead of vendor RGB apps |
| Network adapter (NIC) power-saving off | Sets exposed PCI Ethernet power-saving driver properties (`*EEE`, `EnableGreenEthernet`, `PowerSavingMode`, `GigaLite`, `DMACoalescing`, `SipsEnabled`, on desktops `*SelectiveSuspend`, etc.) to `0` | Needs restart; records every adapter's exact original values for Restore without resetting networking |
| USB power-saving off: Selective Suspend & USB 3 LPM (AC power) | Sets active power plan AC USB Selective Suspend and USB 3 Link Power Management indices to `0` (`powercfg /setacvalueindex`) | AC power only (battery settings untouched; on laptops can slightly raise plugged-in idle/sleep heat); immediate effect; exact original AC values saved for Restore, for every power plan the tweak was applied on |
| PCIe Link State Power Management (ASPM) off (AC power) | Sets active power plan AC PCIe ASPM index to `0` (`powercfg /setacvalueindex`) | AC power only (battery settings untouched; on laptops can slightly raise plugged-in idle/sleep heat); not with an Intel Arc graphics card, which needs it to save power at idle; immediate effect; exact original AC value saved for Restore, for every power plan the tweak was applied on |
| Storage power-saving off: NVMe & SATA/HDD (AC power) | Sets active power plan AC Primary & Secondary NVMe transition latency tolerance to `0 ms`, SATA AHCI LPM (HIPM/DIPM & Adaptive) to `0` (`Active`), and Hard disk turn-off timeout to `0` (`Never`) (`powercfg /setacvalueindex`) | AC power only (battery settings untouched; the NVMe and SATA values are those of Microsoft's High performance plan, while Windows stays on Balanced; High performance turns hard disks off after 20 minutes, this tweak never; NVMe drives may run a little warmer when idle on AC); immediate effect; exact original AC values saved for Restore, for every power plan the tweak was applied on |
| Windows Fast Startup off | `HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\Power\HiberbootEnabled = 0` | Keeps normal Hibernate intact; Shut down performs a clean cold driver boot |
| File Explorer background preloading off | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\ShouldPrelaunchFileExplorer = 0` | Windows 11 only; saves some RAM (about 35 MB in one published test) without locking Folder Options |
| Win32 Long Paths enabled | `HKLM\SYSTEM\CurrentControlSet\Control\FileSystem\LongPathsEnabled = 1` | Removes the 260-character path limit for long-path-aware apps (e.g. heavily modded games); needs restart |
| Taskbar 'End task' button | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\TaskbarDeveloperSettings\TaskbarEndTask = 1` | Windows 11 23H2+; adds *End task* to taskbar right-click menus without enabling Developer Mode |
| Startup app delay off (Explorer Serialize) | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize\StartupDelayInMSec = 0` and `WaitForIdleState = 0` | Best on SSDs; sign-in speed only (no FPS effect); removes Explorer's wait after sign-in (until the CPU and disk are idle); Restore puts your own values back, or removes them where there were none |
| Communications audio ducking off (Do nothing) | `HKCU\Software\Microsoft\Multimedia\Audio\UserDuckingPreference = 3` | Stops Windows lowering game and media volume by 80% when voice communications activity starts (same setting as Control Panel `Sound > Communications > Do nothing`) |
| Keep Windows from emptying the DirectX Shader Cache | `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\VolumeCaches\D3D Shader Cache\Autorun = 0` | Windows' automatic clean-up can empty the cache when Storage Sense is on or the Windows drive is nearly full, and your games then compile their shaders again; this takes it off that clean-up's list. Disk Cleanup and ZeroHook's **Shader Cache** button can still clear it; no restart needed; also a tick box in the **Shader Cache** window; your original value is saved for Restore |
| Mouse acceleration off (Enhance pointer precision) | `HKCU\Control Panel\Mouse`: `MouseSpeed`, `MouseThreshold1` and `MouseThreshold2` = `0` | The pointer always moves the same distance for the same movement of your hand. Most newer first-person games read the mouse directly (raw input) and ignore it; it counts on the desktop, in menus and in many strategy, MOBA, action RPG and older games. No FPS effect; an older laptop touchpad can feel slower; takes effect immediately; your exact original values are saved for Restore |
| Sticky Keys, Toggle Keys and Filter Keys shortcuts off | `HKCU\Control Panel\Accessibility\StickyKeys`, `ToggleKeys` and `Keyboard Response`: only the shortcut's bit (4) of `Flags` is cleared | Pressing Shift five times, holding Num Lock for five seconds or holding the right Shift key for eight seconds no longer interrupts a game. The features stay as they are and can still be turned on in `Settings > Accessibility > Keyboard`. Leave it unticked if you or somebody else on the PC uses the shortcuts. No FPS effect; takes effect immediately; your exact original values are saved for Restore |
| Keyboard layout shortcuts off | `HKCU\Keyboard Layout\Toggle`: `Hotkey`, `Language Hotkey` and `Layout Hotkey` = `3` (none) | With two or more keyboard layouts or languages, Alt+Shift and Ctrl+Shift can switch to another one, and in many games those keys are sprint and walk. Win+Space and the taskbar still switch, and a shortcut you set up for one certain language stays. Can't be ticked with only one keyboard layout. No FPS effect; no restart needed (if the shortcuts still work afterwards, sign out and back in once); your exact original values are saved for Restore |
| Windows Search indexes less | `HKLM\SOFTWARE\Microsoft\Windows Search\ScopeExpansion\Enabled = 0`, and only where a policy has set it, `HKLM\SOFTWARE\Policies\Microsoft\Windows\Windows Search\DisableBackoff = 0` | Windows 11 24H2+ (the policy: any Windows). Since August 2026, Windows adds the folders you use most to its search index by itself (Microsoft brings this to PCs step by step); this turns that off (*Automatically find additional relevant locations* in Windows' search settings). `DisableBackoff` has Windows index at full speed even while you play. Searching keeps working, and folders that are in the index already stay there: **PC Health Check** shows how big yours is. Small effect, and only while Windows indexes; needs restart; your original values are saved for Restore |
| Driver updates through Windows Update off | `HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\ExcludeWUDriversInQualityUpdate = 1` | For those who install their drivers themselves: Windows Update can replace them, sometimes with older ones. Security updates keep coming, but this covers all drivers, also those for devices you plug in and the driver and firmware updates of laptop makers. Windows can still bring a driver with a security or a big yearly update. Settings may say that some update settings are managed by your organization. Microsoft documents it for Pro, Education and Enterprise; no restart needed; your original value is saved for Restore |
| Stay on this Windows release | `HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate`: `TargetReleaseVersion = 1`, `TargetReleaseVersionInfo` = your release (for example `26H2`) and `ProductVersion = Windows 11` | Windows 11 only. Windows Update then no longer brings the next yearly release by itself, so you can wait until its first problems with games and drivers are fixed. Security updates keep coming until Microsoft stops them for your release, about two years after it came out (three on Enterprise and Education): untick it before then, because Windows upgrades by itself only about 60 days later and your PC may get no security updates in between. If you upgrade by hand, untick it too: Windows Update offers no new release as long as it names an older one (ZeroHook shows that in amber, and the tweaks tile says `check`). Settings may say that your organization manages some update settings. Microsoft documents it for Pro, Education and Enterprise, so Home may upgrade anyway. A release that something else has pinned is shown and never changed. **Only by hand:** ZeroHook asks first, and Block Everything, Auto-Run and profiles never switch it on. No FPS effect; no restart needed; Restore takes it out again |
| Early Windows features and optional updates off | `HKLM\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings\IsContinuousInnovationOptedIn = 0` | Only available where somebody turned on *Get the latest updates as soon as they're available* (`Settings > Windows Update`), which can bring new problems along with new features. You get the same features later, with the normal monthly updates; security updates keep coming. No FPS effect; no restart needed; your original value is saved for Restore |
| Boot-time kernel logger off (GlobalLogger) | `HKLM\SYSTEM\CurrentControlSet\Control\WMI\GlobalLogger\Start = 0` | Only available on PCs where the logger is set up (a `Start` value plus kernel flags); needs restart. While it is on, Windows records a kernel trace from every boot until shutdown and keeps the NT Kernel Logger busy. Clean-up only, no FPS gain expected. Leave it unticked if you use boot tracing yourself (`xperf -boottrace`) or if a game's anti-cheat or other software you still use needs it (I haven't tested it with anti-cheat software yet); your original value is saved for Restore |
| Undo leftovers of tweak packs | Only where one is set: `ReservedCpuSets = 0` and `ThreadDpcEnable = 1` under `HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\kernel`, `MouseDataQueueSize = 100` (a bigger one stays) under `HKLM\SYSTEM\CurrentControlSet\Services\mouclass\Parameters` | What Windows uses by itself. Tweak packs change these for more FPS or less delay, and they stay when the pack is gone: programs are kept off some processor threads, drivers can't interrupt each other's longer work (Microsoft says that can hurt sound and video), or a fast mouse can lose movements while the PC is busy. ZeroHook asks first; leave it off if you set one on purpose, for example reserved cores in Process Lasso. Needs a restart; your original values are saved for Restore |
| Windows keeps back less video memory | `HKLM\SYSTEM\CurrentControlSet\Control\GraphicsDrivers\MemoryManager\MaxVideoMemoryFragmentationBuffer = 256` and `MaxProcessBudgetCapBuffer = 128` (MB; Microsoft doesn't document them) | Windows 10 2004+ and a separate graphics card with 4 GB or more; needs a restart (Restart, not Shut down). Windows keeps up to 768 MB of the card's memory back; with this up to 384 MB, so a game may use 256 to 384 MB more (about half of that on a 4 GB card). It adds no memory. It only matters in games that run out of video memory; everywhere else nothing changes. How much it helps there hasn't been measured, so try it: if the game runs worse or no better, untick it and restart. Closing your browser and overlays, or textures one step lower, usually helps more. **Only by hand:** ZeroHook asks before switching it on, and Block Everything, Auto-Run and profiles never do |
| Windows Health and Optimized Experiences service: only when needed | Sets the service `whesvc` to Manual and stops it | Windows 11 24H2+, desktops only. The service looks for slowness on your PC and records what happened. It is small: on my PC it used 0.09% of one CPU core over 44 hours and 26 MB of memory, so don't expect more FPS. Windows can still start it. If you report a slow PC in Feedback Hub, that recording may be missing. Not offered on laptops and handhelds, because the *Adaptive* choice of Windows' Energy Saver needs it. No restart needed; how it started before, delayed start included, is saved for Restore |
| SysMain (SuperFetch) service off | Sets `SysMain` service to Disabled and stops it, and disables `\Microsoft\Windows\Sysmain\ResPriStaticDbSync` and `\Microsoft\Windows\Sysmain\WsSwapAssessmentTask` (never touches `rdyboost` volume filters) | SSDs only (leave off on HDDs); mostly for 8-16 GB RAM PCs with background disk spikes |

</details>

### Never touched

- Windows Game Mode's switch, and your graphics driver's settings and performance features (DLSS, Reflex, G-Sync / FreeSync). The **Game Mode list** window puts a game on Windows' own list of games only when you click the game or one of the **Add** buttons.
- Files: nothing is deleted or edited on its own. DLLs are blocked with a permission, and startup shortcuts are moved to `%ProgramData%\ZeroHook\StartupBackup`. Windows' own files are only replaced by Windows itself, and only when you start **Repair Windows files** on the Windows Errors tab; that can't be undone. ZeroHook edits another program's file only when you click for it, and each of these can be undone: MSI Afterburner's `Profiles\MSIAfterburner.cfg` with **[Disable Power percent]** (back with **[Restore Power percent]** or **Restore Everything**), Discord's `device_prefs.json` with **[Set Clips Off in Discord]** (back with **[Restore Discord Clips]** or **Restore Everything**), and the NVIDIA app's `ApplicationStorage.json` and `fingerprint.db` in the **NVIDIA App DLSS** window (back with its **Restore defaults**).
- Running programs: ZeroHook doesn't close them on its own, apart from the RGB apps that **RGB protector** starts itself and any GPU tuning tool (MSI Afterburner, ASUS GPU Tweak III, EVGA Precision X1 or NV-UV Play) you explicitly opt into under **OC / UV & GPU tools** (closed once during Auto-Run after sign-in, never on manual launches). Blocked services are asked to stop; everything else just doesn't start again.
- MSI OLED Care, Armoury Crate SE on a ROG Ally, ASUS Optimization on laptops and handhelds, and anything on your Exclusions List.
- Windows security: Exploit protection's other settings and CPU security mitigations (Spectre / Meltdown). Control Flow Guard and Core isolation / Memory integrity change only when you turn them off yourself in the **CFG & Core isolation** window, and CFG for single games only when you turn it off on the **Defender Exclusions** tab.


---

## Undo Everything

Every change is reversible, and ZeroHook puts things back the way they were:

1. Open ZeroHook as Administrator.
2. Click **Restore Everything** (in the card at the top of the first tab). Its window says how many items go back. Files on a drive that isn't connected stay blocked, and the window names the drive: connect it first.
3. Everything ZeroHook blocked goes back to how it was before (DLLs, Vulkan layers, Game Bar/DVR, services, startup items, tasks, and Windows and browser settings), the `ZeroHook_AutoBlock` and `ZeroHook_LauncherReapply` tasks are removed, and Windows' Process Creation audit policy is put back the way it was before.

**How ZeroHook knows:** right before it blocks an item for the first time, it notes how the item was: a service's start type and whether it was running, the Game DVR and Game Bar values, a Windows or browser setting's earlier value. Restore puts the item back like that, so a service that was *Manual* goes back to *Manual*, not to *Automatic*. This covers what Block Everything, the options and Auto-Run block, also for apps you install later and for items a newer ZeroHook adds.

**What was already off stays off.** An item that was off before ZeroHook first saw it was never changed by ZeroHook, so Restore Everything leaves it alone. The same goes for a startup app that you switch off in Task Manager later, unless it comes from the Microsoft Store: Windows doesn't say there who switched it off. Tick **Also switch on ...** in the Restore Everything window if you want those switched on as well. Blocked files of the RTX Dynamic Vibrance, AMD overlay, NVIDIA telemetry, Bonjour and Steam Fossilize options are the exception: no app locks everyone out of its own file, so they are always unblocked.

Games you put on Windows' game list in the **Game Mode list** window are taken off it again by **Restore Everything**. Games that Windows listed itself, or that you added with Game Bar, stay.

Control Flow Guard and Core isolation, if you turned them off in the **CFG & Core isolation** window, are turned back on by **Restore Everything**; restart Windows afterwards for this to take effect. CFG for the games you turned it off for on the **Defender Exclusions** tab goes back on too, from each game's next start.

If you chose another plan in the **Power plan** window, **Restore Everything** brings yours back, together with the Windows power mode you had, and deletes the ZeroHook plan. What it needs for that is noted in `HKLM\SOFTWARE\ZeroHook\PowerPlan` when you choose.

**Restore Everything** leaves the Start menu shortcut; untick **Start menu shortcut** under **Settings** to remove it.

Windows Defender exclusions are separate: **Restore Everything** leaves them alone, unless you tick **Also remove what ZeroHook added here** on the **Defender Exclusions** tab. **Remove ZeroHook Exclusions** on that tab removes the ones added through ZeroHook at any time.

### Separate optional tools & Windows Safe Mode recovery
Optional tools outside the main blocker keep their own separate backups and 1-click restores so **Restore Everything** never resets them unexpectedly:

- **Interrupt Affinity (`Interrupt Affinity` tab):** click **Restore All Defaults** (or **Reset** on a single device) and restart. Every edit also saves exact pre-ZeroHook values plus `Restore-Interrupt-Defaults.reg` and `HOW-TO-RESTORE-IN-SAFE-MODE.txt` in your account's folder in `%ProgramData%\ZeroHook\InterruptBackup\`, where only administrators can change them. Restoring is exact: if a driver installed after your change added its own MSI Mode setting to a device that had none before ZeroHook, restoring removes that setting too and the device runs as it did before ZeroHook (reinstall that driver to get it back). **To recover in Windows Safe Mode** (if ever needed):
  1. Hold **Shift** and click **Start → Power → Restart** (or from the sign-in screen, hold **Shift** and click **Power → Restart**).
  2. Choose **Troubleshoot → Advanced options → Startup Settings → Restart**, then press **4** (*Enable Safe Mode*).
  3. Open `%ProgramData%\ZeroHook\InterruptBackup\` and the folder in it (each Windows account that uses ZeroHook has one), double-click `Restore-Interrupt-Defaults.reg`, click **Yes**, and restart normally. (ZeroHook's optional Auto-Run interrupt reapply automatically skips Safe Mode, and importing `Restore-Interrupt-Defaults.reg` disables automatic reapply permanently until you enable it again in ZeroHook.)
  - **If Windows won't start, or your keyboard and mouse stopped working:** Windows Recovery opens by itself after 2–3 failed starts; to open it yourself, hold the power button to turn the PC off as soon as the Windows logo appears, 2–3 times in a row. There, pick **Troubleshoot → Advanced options → Startup Settings → Restart → 4** for Safe Mode (then step 3 above), or **Troubleshoot → Advanced options → System Restore** and the restore point *ZeroHook: before interrupt affinity changes* (this also undoes other system changes made since; with BitLocker, Windows may ask for your recovery key). Don't import the `.reg` from Windows Recovery itself: there it would change Recovery's own registry, not your Windows. If only your keyboard or mouse is dead, try other USB ports first, ideally on another USB controller.
- **NVIDIA App DLSS (on the `Tools` tab):** click **Unlock for driver update** (clears Read-Only before updating drivers) or **Restore defaults** (puts the originals back from `%LOCALAPPDATA%\ZeroHook\NvAppBackup\`; in a file the NVIDIA app or a driver update has written anew since the backup, only the override flags are put back, matched game by game, so an older backup never replaces a newer file and a game added since keeps its own flags).
- **Shader Cache (on the `Tools` tab):** clears only disposable shader caches that Windows and GPU drivers rebuild automatically; never touches game saves or configs. Its tick box **Keep Windows from emptying the DirectX Shader Cache** is one of the **Windows tweaks**: untick it in either window, or use **Restore Everything**, and your original value is back.

To undo just a few blocked items, use **Restore Selected** instead. It marks items that were already off before ZeroHook as **Was off**: the quick selects skip them, and ticking one yourself switches it on. If Auto-Run is on in selected-items-only mode, restored items are automatically removed from Auto-Run's selected list; otherwise add them to the Exclusions List as well, or they'll be blocked again at the next sign-in (the overlays of Steam, Epic, GOG Galaxy, EA app, Ubisoft Connect and Discord already 20 seconds after one of these apps starts). Unticking an option puts back what that option changed.

### Remove ZeroHook

Don't just delete `ZeroHook.exe`: Auto-Run uses its own copy, so it would go on blocking. Do this first, in this order. If other Windows accounts on the PC used ZeroHook, do steps 1 to 4 in each of them before step 5.

1. Connect external drives with games or launchers, then click **Restore Everything**. It puts back what ZeroHook blocked and removes both of its scheduled tasks. If the first tab then says **Restore not complete**, or the activity log has a red `[NOT RESTORED]` line, sort that out first, because the notes on how things were are deleted in step 5. Files on a drive you no longer have don't matter.
2. Put back the optional tools you used. The Restore Everything window names the ones that still have a change in place: **Restore All Defaults** or **Restore original RSS** on the **Interrupt Affinity** tab, and **Restore defaults** in the **NVIDIA App DLSS** window.
3. If you added Windows Defender exclusions, click **Remove ZeroHook Exclusions** on the **Defender Exclusions** tab.
4. Untick **Start menu shortcut** under **Settings** (top right), and unpin ZeroHook from the taskbar if you pinned it.
5. Close ZeroHook, then delete `ZeroHook.exe` and the folders `C:\ProgramData\ZeroHook` and `%LOCALAPPDATA%\ZeroHook` (each account has its own). A few notes can stay in the registry under `HKLM\SOFTWARE\ZeroHook`. They do nothing without ZeroHook, and you can delete that key too.

Going back to an older version of ZeroHook? Click **Restore Everything** in the newer one first: the older one doesn't know everything the newer one can block.

Restart Windows at the end, so that everything that was put back takes effect.

---

## Requirements

- **Windows 10 or 11, 64-bit**
- **Windows PowerShell 5.1** (built into Windows). If you start `ZeroHook.ps1` in PowerShell 7 or in the 32-bit Windows PowerShell (x86), it reopens itself in the normal 64-bit Windows PowerShell 5.1.
- **Administrator rights.** ZeroHook asks for them automatically. They are needed to change file permissions, services, scheduled tasks, registry keys and Windows Defender exclusions.
- **Smart App Control or a company policy that only allows signed programs** stops ZeroHook, because it isn't signed. That goes for `ZeroHook.exe` and for `ZeroHook.ps1`. If the script gets far enough to start, it says so and closes.
- **Your own account doesn't have to be an administrator.** If it isn't, Windows asks for an admin account's password and runs ZeroHook as that admin account. ZeroHook notices and works for your account, the one that is signed in: your own startup apps, Store apps' startup tasks, Game DVR, the settings Windows keeps per account and the overlays in your own user folder (Discord's, for example) are the ones blocked and restored, and Auto-Run starts when you sign in (as a task that runs as SYSTEM, because your account can't own one with admin rights). **RGB protector** starts your RGB apps as your account, so an app whose program needs admin rights, such as MSI Mystic Light, is skipped and its lighting isn't set. Nothing is changed that belongs to the admin account alone, and a notice above the list says so when ZeroHook opens. ZeroHook's options, Exclusions List and logs are kept in the admin account's folder, which your account can't open, so **Share System Scan** and **Save Report** put their files on your Desktop (or ask where to save them). Versions before 1.2.1 changed the admin account's own startup apps and Game DVR instead; to undo that, sign in as that account, open ZeroHook and use Restore.
- **More than one Windows account on the PC is fine.** Services, scheduled tasks, overlays in Program Files and Windows' policies are the same for every account: blocked once, they are blocked for everyone. Startup apps, Game DVR, the settings Windows keeps per account and the overlays in a user folder belong to one account, and ZeroHook blocks them in the account you use it in. **Auto-Run** is per account as well: each account that uses ZeroHook has its own, which starts when that account signs in, and turning it on or off in one account leaves the others' as they are. If another account has Auto-Run on and yours hasn't, a notice above the list says so when ZeroHook opens. When two accounts sign in close together, their Auto-Runs take turns. The launcher relaunch task (`ZeroHook_LauncherReapply`) is one task for the whole PC: when a launcher starts, it works with the options of the account that is signed in at the PC, if that account has Auto-Run on. Each administrator account keeps its own options and Exclusions List; for what every account shares, set them the same way in each account, because a service that one account keeps and another doesn't is set to Manual again when the other account signs in. **Restore Everything** turns Auto-Run off for every account.

---

## Command Line

```powershell
# Open the app
.\ZeroHook.exe

# Re-apply saved blocks without a window (this is what the Auto-Run task runs)
.\ZeroHook.exe -AutoBlock

# Open with debug logging for this session only
.\ZeroHook.exe -DebugLog

# Save a bug report without opening the window
.\ZeroHook.exe -Report
```

The script takes the same switches. Windows doesn't run scripts by default, so start it like this: `powershell -NoProfile -ExecutionPolicy Bypass -File .\ZeroHook.ps1 -Report`

---

## Files & Logs

ZeroHook keeps its files in two folders (plus the optional Start menu shortcut), and a few undo notes in the registry under `HKLM\SOFTWARE\ZeroHook`:
- **`%LOCALAPPDATA%\ZeroHook\`** — your settings, Exclusions List, logs, past FPS & Latency Checks, baselines, and Interrupt Affinity / NVIDIA App backups.
- **`%ProgramData%\ZeroHook\`** — admin-locked copy used by Auto-Run, the undo record, startup-shortcut backup, temporary trace files, and PresentMon (if downloaded).

<details>
<summary><b>Full list of 28 files and folders</b> (click to expand)</summary>

| Path | Contents |
|---|---|
| `%LOCALAPPDATA%\ZeroHook\exclusions.json` | Your Exclusions List. If it gets damaged, ZeroHook takes its copy and keeps the damaged file as `exclusions.json.damaged` |
| `%LOCALAPPDATA%\ZeroHook\settings.json` | Your options and settings, and which Windows Defender exclusions and Game Mode list entries were added through ZeroHook. If a power cut damages it, ZeroHook takes Auto-Run's copy and keeps the damaged file as `settings.json.damaged` |
| `%LOCALAPPDATA%\ZeroHook\health-last.json` | The last PC Health Check (each card's result and the readings behind it, names masked), so a bug report still has it after a restart |
| `%LOCALAPPDATA%\ZeroHook\health-history.json` | What earlier PC Health Checks said (each card's result, the BIOS and graphics driver version; names masked; at most 12 entries for each Windows account, noted by its number, the SID), for **What changed?** |
| `%LOCALAPPDATA%\ZeroHook\store-games.json` | Remembered game library, for a faster launch |
| `%LOCALAPPDATA%\ZeroHook\dpc-baseline.json` | Saved FPS & Latency Check baseline for before/after driver comparisons (only created if you click **Save as baseline**) |
| `%LOCALAPPDATA%\ZeroHook\dpc-game-baseline.json` | Saved in-game baseline of the FPS & Latency Check: your game's FPS, lows and stutters (only created if you click **Save as baseline** after a check with a game open) |
| `%LOCALAPPDATA%\ZeroHook\DpcHistory\` | Your past FPS & Latency Checks, one zip file each with the report, the graph and the game's frame times: the newest 100 (at most 200 MB), plus the ones with a note. **Past checks** deletes them, and unticking **Keep my checks** there stops saving new ones |
| `%LOCALAPPDATA%\ZeroHook\NvAppBackup\` | Original NVIDIA App `ApplicationStorage.json` and `fingerprint.db` backups (only created if you use **NVIDIA App DLSS**) |
| `%LOCALAPPDATA%\ZeroHook\InterruptBackup\` | Original PCI interrupt registry backup (`backup-manifest.json`), verification/reapply state (`interrupt-state.json`) (only created if you apply edits on the **Interrupt Affinity** tab; removed automatically on **Restore All Defaults**), the results of its test in your game (`interrupt-game-test.json`; only if you run one, removed with the layout), and the Network RSS card's original RSS values (`network-rss-backup.json`) and change record (`network-rss-state.json`) (only created if you move RSS on that card; removed after you restore it) |
| `%LOCALAPPDATA%\ZeroHook\Logs\zerohook-current.log` | App log (the last 10,000 lines, 30,000 in Debug Mode): a line for each thing you start and what came of it, the items that aren't as wanted and why, and errors with the place in the script |
| `%LOCALAPPDATA%\ZeroHook\Logs\zerohook-autoblock.log` | Auto-Run log, up to the same length |
| `%LOCALAPPDATA%\ZeroHook\Logs\zerohook-changes.log` | Every change ZeroHook made (items blocked or restored, options, Exclusions List, Defender exclusions, Auto-Run, updates), kept for about 180 days, at most 20,000 lines |
| `%LOCALAPPDATA%\ZeroHook\Logs\zerohook-launcher-error.log` | Native launcher host errors (masked, 256 KB cap; included in Save Report when non-empty) |
| `%LOCALAPPDATA%\ZeroHook\Logs\zerohook-report-*.txt` | Saved bug reports |
| `%LOCALAPPDATA%\ZeroHook\debug.json` | Debug Mode state and when it expires |
| `%ProgramData%\ZeroHook\` | The copy of ZeroHook that Auto-Run starts, with copies of `settings.json` and `exclusions.json` (only admins can change it; if ZeroHook finds a folder with this name that other programs can change, it makes a new one and keeps the old one as `ZeroHook-old-<date>`). The Start menu shortcut (and, when run as a script, a pinned taskbar button with `ZeroHook.ico`) starts it too |
| `%ProgramData%\ZeroHook\Temp\` | Admin-protected scratch folder for elevated temporary files (DPC traces, a game's frame times during a check or a power plan comparison, System Scan staging, staged update downloads and swapped old binaries on the same drive) |
| `%ProgramData%\ZeroHook\Tools\` | Intel's PresentMon, only if you let ZeroHook download it (**Remove PresentMon** deletes it) |
| `%ProgramData%\ZeroHook\Profiles\<SID>\` | Admin-locked mirror of `settings.json` and `exclusions.json` preferred by `SYSTEM` Auto-Run (multi-account Auto-Run runs take turns via an admin-only `Global\ZeroHook_AutoRunLock` mutex) |
| `%ProgramData%\ZeroHook\InterruptAutoReapply.json` | Admin-locked copy of your saved interrupt layout when you opt in to **Reapply after driver updates (via Auto-Run)** (deleted when unchecked, on **Restore All Defaults**, or when Auto-Run stops a reapply or puts devices back after a CPU change) |
| `%ProgramData%\ZeroHook\InterruptPinGuard.json` | Admin-locked list of the devices you pinned on the **Interrupt Affinity** tab, with their original values, so Auto-Run can put a device back when every CPU it was pinned to is gone (SMT turned off or a different CPU); a device leaves the list when it is put back, and the file is removed on **Restore All Defaults** |
| `%ProgramData%\ZeroHook\InterruptBackup\<SID>\` | Safe Mode `Restore-Interrupt-Defaults.reg` and `HOW-TO-RESTORE-IN-SAFE-MODE.txt`, one folder per Windows account; only administrators can change them (only created if you apply edits on the **Interrupt Affinity** tab; removed automatically on **Restore All Defaults**) |
| `%ProgramData%\ZeroHook\undo-record.txt` | The undo record: how each item was right before ZeroHook first blocked it. Restore uses it. Auto-Run tidies it at sign-in once it has grown, and keeps the file from before as `undo-record.txt.bak` |
| `%ProgramData%\ZeroHook\launcher-audit-undo.txt` | Remembers whether Windows' Process Creation auditing was off or already on before ZeroHook enabled it for `ZeroHook_LauncherReapply`, so turning Auto-Run off or Restore Everything puts it back (when that could not be read, auditing is left as it is) |
| `%ProgramData%\ZeroHook\launcher-reapply-fp.txt` | Admin-locked trigger fingerprint for `ZeroHook_LauncherReapply`, so Auto-Run only rewrites the task when installed launchers actually change |
| `%ProgramData%\ZeroHook\autorun-removed.txt` | Only after **Restore Everything** on a PC with several Windows accounts: whose Auto-Run it turned off, so ZeroHook doesn't tell them that an antivirus did |
| `%ProgramData%\ZeroHook\StartupBackup\` | Admin-locked folder for startup shortcuts moved out by ZeroHook |
| `%APPDATA%\Microsoft\Windows\Start Menu\Programs\ZeroHook.lnk` | The Start menu shortcut, if you ticked **Start menu shortcut** |

Two more exist only for a while: `%LOCALAPPDATA%\ZeroHook\Logs\zerohook-session-*.running` while the window is open, and `%ProgramData%\ZeroHook\OpenRGB\` while **RGB protector** runs OpenRGB.

</details>

---

## Reporting a Bug

1. *(Optional)* Open **Help & logs > Debug Mode**, then reproduce the problem.
2. Click **Help & logs > Save Report**. Explorer opens on the report file.
3. Attach the file to a [GitHub issue](../../issues) (a form asks for what I need) or send it on Discord. Everything in a GitHub issue is public.

**ZeroHook doesn't open?** Press `Win+R`, click **Browse**, pick `ZeroHook.exe`, add a space and `-Report` at the end, and press Enter: it writes a report without the window (Live DLL Hooks, Windows Errors and the GameInput version are missing in it). When a start ended before the window was there, the next start also offers to save a report first.

A report begins with the main facts about ZeroHook and your PC and a table of contents, then what is wrong with ZeroHook's own installation (tasks, copies, settings, undo record, update leftovers, drives that are gone), how the last session ended, a timeline of the last 14 days (updates, blocks, Auto-Run, Windows starts, blue screens, graphics driver and Core isolation changes), what you did in ZeroHook in the last three sessions, your newest two FPS & Latency Checks (with the game's name) and the last PC Health Check.

Besides that and the whole log, a report shows your options, your PC's CPU, GPU and driver, RAM, motherboard and antivirus, Windows Defender's status and the exclusions added through ZeroHook, the changes ZeroHook made in the last 30 days, and ZeroHook's errors from recent sessions. It stays below 8 MB. A report saved from the window also has the crashes and errors Windows recorded in the last 3 days (with the names and folders of programs and games) and your last Live DLL Hooks scan since you opened ZeroHook (the game and the DLLs in it). User, display, email, personal Bluetooth device, cloud organization, UNC server, VPN tunnel and computer names, MAC addresses, home network addresses (192.168.x.x, 10.x.x.x and so on), IPv6 addresses and Steam IDs are masked in reports and copied summaries. Please check the file yourself before sharing it publicly.

---

## Important Notes

- **Anti-cheat & multiplayer games:** ZeroHook is generally safe to use in online and multiplayer games. It has no background process or kernel driver, never injects into games, never edits or deletes game or anti-cheat files (the **RTX Dynamic Vibrance** option, off by default, only blocks NVIDIA's `sl.deepdvc.dll` in game folders), and never changes the Windows security features that anti-cheats require (Secure Boot, TPM, VBS / Memory Integrity, Control Flow Guard) unless you turn Control Flow Guard or Memory integrity off yourself in the **CFG & Core isolation** window, or CFG for a game on the **Defender Exclusions** tab (Riot Vanguard won't start with CFG off, error VAN 9002, so that tab keeps it on for Riot games; FACEIT or Riot Vanguard can ask for Memory integrity). It only stops third-party overlays and vendor bloatware from loading. In rare cases, a launcher's integrity check or an anti-cheat can still react to a blocked overlay DLL (or a game may need its launcher's overlay for invites); if a game misbehaves, restore that app's DLLs with **Restore Selected** and add them to the Exclusions List. PC Health Check's **Anti-cheat requirements** card shows which of the Windows security features are on and which games ask for them.
- **Controllers in Steam games:** PlayStation, Switch, Valve Steam Controller and other non-Xbox controllers work in Steam games through Steam Input, which needs the Steam overlay in games that only support Xbox controllers. If your controller stops working in a game, untick **Steam overlay** under **What to block** on the first tab, or click **Controllers** on the **Tools** tab to keep the Steam overlay with one click — or use **Exclusions List** > **Steam overlay**. ZeroHook never touches Windows' controller services (`XboxGipSvc`, `GameInputSvc`) and its activity log points out the Steam overlay tip while a non-Xbox controller is connected. Xbox controllers and games with Steam Input turned off aren't affected.
- **Steam achievements:** achievements still unlock in most games with the Steam overlay blocked: games report them through `steamclient64.dll`, which ZeroHook never blocks, and the overlay only shows the popup. A few games reportedly need the overlay for them; if one doesn't unlock, untick **Steam overlay** on the first tab while you play it.
- **Service side effects:** stopping vendor services can pause RGB sync, fan/pump curves, peripheral macros, headset sound software (such as SteelSeries Sonar) or cloud sync (OneDrive, Dropbox) until they're restored. Use the **RGB & peripherals** or **Controller / gamepad** quick selects in the Exclusions List to keep them running, or try **RGB protector**. For MSI Mystic Light, Block Everything also turns off MSI's `LEDKeeper2_Host`, which sets your saved lighting at sign-in and then keeps running. Turn on **RGB protector** (MSI Mystic Light is ticked by default) to keep your lighting set at sign-in. None of MSI Center's other services or startup entries need to run (or stay on your Exclusions List) for RGB protector to set your lighting; open MSI Center only when you want to change it or use its other features.
- **Antivirus warnings:** some antivirus programs flag new or unsigned tools that change services and file permissions. Download ZeroHook only from this repository's Releases, where the full source is public.
- **Fully auditable & hardened:** all of ZeroHook's logic is in `ZeroHook.ps1`, and `ZeroHook.exe` adds only the small C# launcher (`launcher/ZeroHookLauncher.cs`, locking DLL search paths to `System32` at startup) and pre-compiled Win32 helpers (`launcher/ZeroHookNative.cs`). The release build stops if these helpers differ from the ones in `ZeroHook.ps1`. Elevated DLL blocking, registry writes on user hives, NVIDIA App edits, and auto-updates use handle-based symlink/junction/hardlink (`REG_LINK` / reparse) checks (Shader Cache cleanup checks for symlinks and junctions), admin-locked `%ProgramData%\ZeroHook` state/backups, strict GitHub HTTPS redirect validation, and SHA-256 verification before launching updated binaries. Web pages and Windows' settings open without administrator rights. Read all three files before you run them.

---

## Code Signing Policy

Windows releases (`ZeroHook.exe`) are built from this repository by GitHub Actions ([release workflow](.github/workflows/release.yml)) from the tagged source, so the exe always matches the code you can read here. Each release also attaches `ZeroHook.ps1` and `SHA256SUMS.txt`, and shows the SHA-256 of both files.

Releases are currently **not code-signed**, so Windows SmartScreen and some antivirus programs may warn about `ZeroHook.exe` the first time you run it. To check that your download is genuine, compare its SHA-256 with the one shown on the release page (`Get-FileHash .\ZeroHook.exe` in PowerShell), or run `ZeroHook.ps1` directly so you can read every line yourself. Signing will be added once a certificate is available for the project.

| Role | Who |
|---|---|
| Committers and reviewers | GS ([GS-ZeroHook](https://github.com/GS-ZeroHook)) |
| Approvers | GS ([GS-ZeroHook](https://github.com/GS-ZeroHook)) |

Every release is published by hand after its build has been reviewed.

### Privacy

ZeroHook does not collect or send personal data. When you open it, it asks GitHub (`api.github.com`) whether a newer release of this repository exists; nothing about you or your PC is sent. With **Install updates automatically** ticked, Auto-Run also asks GitHub at sign-in, at most every 12 hours. You can turn this off by unticking **Check for updates on start** (under **Settings**, top right); ZeroHook then contacts GitHub only when you click **Check for updates**, click **Check for newer versions** in **Drivers & Firmware** (it reads one small list of version numbers from this repository), or let it download PresentMon. Updates are downloaded only from this repository's Releases, and only after you agree (or after you tick **Install updates automatically**). The PresentMon download is one file from Intel's own GitHub releases. The **Network Lag Check** is the only part that contacts anyone else: after you click **Start check**, it pings your router, 1.1.1.1 (Cloudflare) and 8.8.8.8 (Google). A ping holds nothing about you. As with every website, GitHub, Cloudflare and Google see your internet address. Windows Errors only reads Windows' own logs and the mod logs in your game folders, on your PC. Bug reports and system scans are saved on your PC and are only shared if you send them yourself.

---

## License

ZeroHook is free software, licensed under the [GNU General Public License v3.0](LICENSE). You can use it, change it and pass it on; anyone who passes on a changed version has to make its source available under the same terms. It comes with no warranty.

`ZeroHook.exe` embeds `ZeroHook.ps1` inside ZeroHook's own small C# launcher ([launcher/ZeroHookLauncher.cs](launcher/ZeroHookLauncher.cs)) alongside pre-compiled Win32 helpers ([launcher/ZeroHookNative.cs](launcher/ZeroHookNative.cs)), built with `Build-ZeroHook.ps1` using Roslyn (the .NET SDK C# compiler, or Windows' built-in `csc.exe` as fallback). All are licensed under the GNU General Public License, version 3.

Copyright (C) 2026 GS-ZeroHook and contributors.

---

## Forks

ZeroHook is free software ([GPL v3.0](#license)), so anyone may fork it. If you publish your fork, please:

- **Pick a different name and icon**, and state clearly that it's an unofficial version built on ZeroHook.
- **Keep the notices.** ZeroHook's copyright and licence notices stay in, and your version is marked as changed. The GPL requires both.
- **Point the update check at your own repository** (`$UpdateRepo` in the script). Left as it is, your fork replaces itself with the official ZeroHook at the next update.
- **Take your own screenshots.** The ones in this README show the official ZeroHook.

The only official builds are the ones on this repository's [Releases](../../releases) page, and what this README says about privacy, updates and Windows Defender exclusions is about them. A fork runs as administrator too and can change any of that. Whoever publishes it answers for what it does and for its bugs; I haven't checked it and can't stand behind it.

Improved something? Send it back as a pull request, or describe it in an [issue](../../issues). Fixes and newly found bloat and hooks that land here reach every ZeroHook user.
