# ZeroHook

[Download the latest release](https://github.com/GS-ZeroHook/ZeroHook/releases/latest) · [Discord](https://discord.gg/ultraplace) · [Documentation](docs/ZeroHook-Documentation.pdf) · [Benchmarks](#benchmarks)

**Stop overlays and background bloat from hooking into your games. No background app, no tray icon, 100% reversible.**

![ZeroHook Main Interface](assets/preview.png)

<table>
  <tr>
    <td width="50%" valign="top">
      <b>FPS &amp; Latency Check — Share report</b><br>
      <img src="assets/preview-check-share-card.png" alt="ZeroHook FPS &amp; Latency Check Share report">
    </td>
    <td width="50%" valign="top">
      <b>Interrupt Affinity &amp; Live Device Map</b><br>
      <img src="assets/preview5.png" alt="ZeroHook Interrupt Affinity">
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <b>Live DLL Hooks (watching a game)</b><br>
      <img src="assets/preview3.png" alt="ZeroHook Live DLL Hooks watching a game">
    </td>
    <td width="50%" valign="top">
      <b>Windows Errors &amp; Mod Crash Logs</b><br>
      <img src="assets/preview11.png" alt="ZeroHook Windows Errors with ReLimiter, UE4SS and ReShade mod logs">
    </td>
  </tr>
</table>

<sub>The pictures are from version 1.4.5. The list of games, the exclusions, the errors and the change history in them are samples. Live DLL Hooks and the FPS &amp; Latency Check are real, with Fatekeeper on my PC. The comparison of two checks comes from the Black Myth: Wukong Benchmark Tool. Click any picture to view full size.</sub>

<details>
<summary><b>Bloat &amp; Overlay Blocker: every option and window</b> (click to show the screenshots)</summary>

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

**Overlay &amp; app FPS cost**

![ZeroHook Overlay &amp; app FPS cost](assets/preview-fps-cost.png)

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

</details>

<details>
<summary><b>PC Diagnostics</b> (click to show the screenshots)</summary>

**PC Health Check**

![ZeroHook PC Diagnostics — PC Health Check](assets/preview7.png)

**MSI Mode &amp; Interrupts**

![ZeroHook PC Diagnostics — MSI Mode &amp; Interrupts](assets/preview10.png)

</details>

<details>
<summary><b>Windows Errors</b> (click to show the screenshot)</summary>

![ZeroHook Windows Errors](assets/preview11.png)

</details>

<details>
<summary><b>Shader Cache, NVIDIA App DLSS, Disk Writes, Change History, Guide</b> (click to show the screenshots)</summary>

**Shader Cache, NVIDIA App DLSS, Disk Writes, Change History**

![ZeroHook Shader Cache, NVIDIA App DLSS, Disk Writes and Change History](assets/preview-tools.png)

**Guide, Patch notes, Diagnostics menu**

![ZeroHook Guide, Patch notes and Diagnostics menu](assets/preview-guide.png)

</details>

---

## Quick Start

Open **PowerShell** and run:

```powershell
$p = "$env:TEMP\ZeroHook.exe"; curl.exe -fsSLo $p "https://github.com/GS-ZeroHook/ZeroHook/releases/latest/download/ZeroHook.exe"; if ($LASTEXITCODE -eq 0) { Start-Process $p }
```

To open it again later, tick **Start menu shortcut** at the bottom of the window (keeps working after the file in Temp is gone, with one UAC prompt — and you can right-click it in Start to pin it to the taskbar), or download **`ZeroHook.exe`** from the [Releases](../../releases) page and place it in a folder you keep.

<details>
<summary>Prefer to run the plain <code>ZeroHook.ps1</code> script directly? $\textcolor{#D97706}{\textsf{(slower than ZeroHook.exe)}}$</summary>

```powershell
$p = "$env:TEMP\ZeroHook.ps1"; curl.exe -fsSLo $p "https://github.com/GS-ZeroHook/ZeroHook/releases/latest/download/ZeroHook.ps1"; if ($LASTEXITCODE -eq 0) { if (([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { powershell -NoProfile -ExecutionPolicy Bypass -File $p } else { Start-Process powershell -Verb RunAs -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$p`"" } }
```

$\textcolor{#D97706}{\textsf{Note:}}$ `ZeroHook.ps1` $\textcolor{#D97706}{\textsf{is noticeably slower}}$ $\textcolor{#D97706}{\textsf{to launch and open}}$ $\textcolor{#D97706}{\textsf{diagnostic tabs than}}$ `ZeroHook.exe` $\textcolor{#D97706}{\textsf{(especially with}}$ $\textcolor{#D97706}{\textsf{third-party real-time antivirus):}}$ $\textcolor{#D97706}{\textsf{there is no instant splash card,}}$ $\textcolor{#D97706}{\textsf{and its Win32 helpers}}$ $\textcolor{#D97706}{\textsf{compile on demand}}$ $\textcolor{#D97706}{\textsf{instead of being pre-compiled}}$ $\textcolor{#D97706}{\textsf{inside the exe.}}$

Running the script also gives ZeroHook its own taskbar button and icon, so you can pin it straight to the taskbar or tick **Start menu shortcut** — both keep working after the file in Temp is gone.

</details>

---

ZeroHook is a free, open-source PowerShell utility for Windows 10 and 11 that finds and blocks third-party overlay DLLs, Vulkan implicit layers, Xbox Game Bar capture, telemetry, and the RGB, motherboard and other vendor software that keeps running in the background while you play (and yes, your RGB lighting still works with the **RGB protector** setting). It also shows you, live, which hook DLLs are actually loaded inside a running game or program, measures DPC/ISR interrupt latency and your game's frame times (**FPS & Latency Check**), checks your gaming PC's setup, MSI Mode and which programs write the most to your drives in read-only **PC Diagnostics**, explains your PC's crashes and driver errors in plain words, and can add your games to Windows Defender's exclusions.

- **Smoother frame pacing and better 1% and 0.1% lows:** no overlay hooks interfering with your game's presentation thread, no RGB or motherboard app polling sensors, and no random background CPU spikes while you play — so frame pacing and lows can still improve even in GPU-bound games, and steadier frame times can also help reduce VRR flicker on OLED and VA monitors. In the [benchmarks](#benchmarks) below, 1% lows went up 4–8%, 0.1% lows 7–16% and average FPS 1–8%, and freeing up to 1.3 GB of VRAM can stop constant stuttering in games hitting a card's VRAM limit.
- **More free RAM:** about 2 to 7 GB more at idle on PCs with 16 to 64 GB of RAM (6.8 GB median / 7.2 GB at 5 minutes on a 64 GB desktop). How much you get depends on what's installed (RGB suites, motherboard software, launchers, Widgets, Copilot); see the [benchmarks](#benchmarks).
- **Less background work for the CPU and GPU:** fewer hidden web apps (Microsoft Edge WebView2) using the GPU next to your game, and far fewer background wake-ups interrupting your CPU. In the 5-minute idle [time-lapse](#benchmarks), Vanilla kept spiking to 11–24% CPU (8% median, 5.37 GHz boost) and 228 processes, while ZeroHook stayed flat at 0% CPU, 101 processes and less than half the threads and handles.
- **Faster startup:** with fewer services, startup apps and tasks starting with Windows, Windows can start noticeably faster, up to twice as fast. How much depends on what's installed.
- **Overlays stay out, even the ones that are "off":** Steam, Discord, NVIDIA and other overlays that load into games while switched off in their own settings are blocked at the file level, and Auto-Run blocks again whatever an update puts back. The NVIDIA telemetry that DLSS brings along can be blocked too.
- **Easy to undo:** no file is deleted or edited, and Restore Everything puts every change back the way it was.

<details>
<summary><b>What ZeroHook's lists name</b>: 65 overlay and capture hooks, the Vulkan layers of 10 overlays, background software from over 40 vendors, 114 settings, 11 game launchers, 19 optional Windows tweaks and more</summary>

- **65 overlay and capture hooks from 12 apps:** Steam, Discord (including Discord Phoenix's `discord_clips.exe`), Epic Games (EOS), EA (Origin), Ubisoft Connect, GOG Galaxy, Overwolf, OBS and Streamlabs, Medal, RivaTuner (RTSS), NVIDIA and AMD, plus an FPS counter and DualSense controller tools.
- **The Vulkan layers of 10 overlays:** Steam, Discord, Epic, OBS, Medal, Overwolf, RTSS, Razer, GOG Galaxy and EVGA Precision X1.
- **Steam Fossilize & Steam web helper:** Steam's shader-recording Vulkan layer and its DLLs, plus Steam's three Chromium web-view hardware-acceleration settings (`GPUAccelWebViewsV3`, `H264HWAccel`, `SmoothScrollWebViews`), both on by default.
- **Xbox Game Bar and Game DVR:** background recording, Game Bar's 'Show tips when I start a game' startup popup, the controller's Xbox button opening Game Bar over your game, and Game Bar (plus Windows 11's Edge Game Assist widget) running in the background if you tick it. Game Bar itself stays installed (`Win+G` still works), AMD's 3D V-Cache / PPM services aren't touched, and dual-CCD Ryzen core parking keeps working. Windows Game Mode is never touched.
- **NVIDIA and AMD extras, if you tick them:** the NVIDIA telemetry library that DLSS loads into games, RTX Dynamic Vibrance's AI colour filter, and AMD Software (Adrenalin) starting with Windows.
- **Background software from over 40 vendors:** RGB, peripheral and motherboard apps (MSI Center, ASUS Armoury Crate, Corsair iCUE, Gigabyte Control Center, ASRock Polychrome, Razer Synapse, Logitech G HUB, SteelSeries GG, Kingston FURY CTRL, HyperX NGENUITY, Turtle Beach Swarm II, OpenRGB, SignalRGB, and NZXT CAM if you tick it), cloud storage (OneDrive, Dropbox, Google Drive), browsers, Office, Microsoft Teams, Microsoft 365 Companions and the Microsoft Start feed starting at sign-in, Samsung Magician, HP's helper apps, Adobe Creative Cloud and BlueStacks, AI apps (Microsoft Copilot, Gemini, Claude, ChatGPT), telemetry from NVIDIA, Intel, Office, Visual Studio, Firefox, Autodesk, HP, AMD and Windows itself, and background updaters (Edge, Chrome, Firefox, Brave, NVIDIA App, AMD, Intel, Office, Zoom and more) when you tick that option.
- **114 Windows, browser and Steam settings:** Windows 11 AI policies (Recall, Click To Do, Settings AI agent, Paint AI, Notepad AI, Windows Copilot 23H2), the Copilot and Microsoft 365 Copilot apps in the background, Widgets and the news feed (including 24H2/25H2 lock-screen, board and background policies), Phone Link and Cross-Device Resume, DiagTrack ETW boot loggers, Windows Search web/cloud results and highlights, Delivery Optimization P2P sharing, speech model updates, Windows/NVIDIA/Office/Visual Studio telemetry and tips/suggestions/nags (File Explorer, Start, Settings, Share, lock screen, toast notifications), apps your motherboard's BIOS installs at every start (WPBT), Edge running in the background, Steam web-view acceleration, diagnostic data/log/dump limits, Start app-launch tracking, cross-device cloud clipboard sync, language-list and linguistic telemetry, Chrome's and Edge's AI model downloads and built-in AI APIs, Edge privacy/shopping/recommendation/default-browser policies, optional Windows tweaks and more.
- **11 game launchers that start with Windows:** Steam, EA app, Epic Games Launcher, GOG Galaxy, Ubisoft Connect, Riot Client, Battle.net, Rockstar Games Launcher, the Xbox app, Playnite and Discord. You choose which ones.
- **19 optional Windows tweaks (all off by default, 100% reversible):** Fault Tolerant Heap (FTH) off (x64), Sleep Study and Power Efficiency Diagnostics off, MMCSS background CPU reserve (`20% -> 10%`), Windows 11 Dynamic Lighting off, PCI network adapter (NIC) power-saving off (with exact per-adapter rollback), USB Selective Suspend and USB 3 Link Power Management off (AC power only), PCIe Link State Power Management (ASPM) off (AC power only; not with an Intel Arc card), Storage power-saving off: NVMe latency tolerance `0 ms`, SATA AHCI LPM `Active` and HDD turn-off `Never` (AC power only), Windows Fast Startup off (keeps Hibernate), File Explorer background preloading off (Windows 11), Win32 Long Paths enabled, Taskbar 'End task' button (Windows 11 23H2+), Startup app delay off (Explorer Serialize; best on SSDs, sign-in speed only), Communications audio ducking off (stop Windows lowering game volume by 80% during voice chat), Keep Windows from emptying the DirectX Shader Cache, Mouse acceleration off (Enhance pointer precision), Windows Search indexes less (Windows 11 24H2+), boot-time kernel logger off (GlobalLogger; only on PCs where other software switched it on), and SysMain (SuperFetch) off (SSDs only; mostly 8-16 GB RAM).

</details>

Every one of them is listed in [What ZeroHook Blocks](#what-zerohook-blocks), with what Block Everything blocks and what each option adds.

**Documentation:** how every block works, every option, tool, file and log, in one PDF: [ZeroHook-Documentation.pdf](docs/ZeroHook-Documentation.pdf).

> [!NOTE]
> **No tray icon, no background service. Everything is reversible with one click.**

---

## First Run

1. Tick every option in the **Block** row under the buttons, then click **Block Everything** *(recommended)*. It blocks overlay hooks, vendor services, startup apps and background tasks in one go, plus everything the options cover. The first time, it asks which overlays and apps you want to keep (the Steam and Discord overlays, the NVIDIA app, RivaTuner (RTSS), RGB software and more; in a group with several apps, just the ones you use) — click **FPS cost** in that window or in **Exclusions List** (or **Overlay & app FPS cost** at the bottom-left of the main window) to see the typical FPS, frame-time and memory cost across **Overlays & hooks** and **Motherboard & background** (sorted with items found **On this PC** first, plus a reminder that turning an overlay off in its own app settings often still leaves its DLL hooking into games). On the very first launch, ZeroHook suggests this in a short welcome window, and after your first Block Everything finishes it offers a polite **Restart later / Restart now** prompt. **NVIDIA telemetry** is fine to tick as long as you don't need to open the NVIDIA app: while it's ticked, the app shows an error instead of opening. Untick it in ZeroHook to open the app again.
2. **Auto-Run** turns on with it, so your blocks are re-applied automatically after every sign-in; when Steam, Epic Games / Epic Online Services, GOG Galaxy, EA app, Ubisoft Connect or Discord is installed, it also registers a single companion task that re-applies their overlay and Vulkan layer blocks 20 seconds after they start. **Block Everything** and **Block Overlay Hooks Only** turn it on, unless you've turned it off yourself with the **Auto-Run** button. It re-applies the one you used last, so after **Block Overlay Hooks Only** it blocks only the overlay hooks again. If you used **Block Selected** instead and then click **Auto-Run: OFF**, ZeroHook asks whether to re-apply only your blocked items (leaving everything else alone) or block everything except your Exclusions List.
3. **Restart Windows** and check that everything still works: RGB lighting, mouse and keyboard software, controllers.
4. Something stopped working? Open **Restore Selected** to bring back just that item, and add it to the **Exclusions List** so it stays unblocked. Or click **Restore Everything** to undo it all. Nothing is deleted, so trying costs you nothing.

Using RGB lighting? Turn on **RGB protector**; the first **Block Everything** offers it once, when it blocks your RGB apps. Your RGB app stays blocked, sets your lighting at sign-in and closes again, so it isn't polling your hardware while you play, which helps 1% lows. And once it's set up, you can close ZeroHook: it doesn't need to run in the background. **Auto-Run** does its work at sign-in, and with **Install updates automatically** ticked it also updates ZeroHook there and applies any new blocks.

Prefer a lighter touch? **Block Overlay Hooks Only** blocks just overlays, Vulkan layers and Game Bar, and leaves services, startup apps and tasks alone, and so does the Auto-Run it turns on. Or open **Block Selected** to pick individual items yourself — turning **Auto-Run** on afterwards lets you choose **Keep only my N blocked items**, and later **Block Selected** / **Restore Selected** updates that list automatically. The options under the buttons (Steam overlay, Steam Fossilize, Steam web helper, AI services, telemetry, Windows extras, WebView2 apps, background updaters, browser AI models, privacy, Game Bar background) are explained in the **Guide** and under [Options](#options) below, and unticking one puts back what it changed. Worth knowing before you tick them all: with **Updaters** ticked, Chrome and Edge no longer update in the background; open their About page to update them.

---

## Benchmarks

Each test was run without ZeroHook and with it: built-in game benchmarks, a CapFrameX capture and Task Manager at idle, from my own PCs and from ZeroHook users. One run each unless noted.

**CPU-bound vs GPU-bound:** ZeroHook removes per-frame overlay hooks, background sensor polling and extra processes — overhead that hits the CPU, presentation thread, frame pacing, RAM and VRAM rather than raw GPU shader speed. When a game is CPU-limited or running at high FPS (1080p/1440p, competitive shooters, busy open worlds), cutting that overhead improves both average FPS and 1% / 0.1% lows (compare Shadow of the Tomb Raider at 1080p vs 4K below). When a game is heavily GPU-limited (like Black Myth: Wukong at 4K Full Ray Tracing), average FPS stays the same — **but** fewer background CPU wake-up stutters and no hooks interfering with the presentation thread can still improve 1% / 0.1% lows and frame pacing, while keeping overlay capture buffers and background GPU/WebView2 apps out of memory frees VRAM (1.3 GB in Wukong), which can stop constant stuttering in games right at a card's VRAM limit. All game tests below were run on high-end PCs; on mid-range, 6-core, 16 GB RAM or 8–12 GB VRAM systems there is less spare headroom, so freeing CPU, RAM and VRAM often matters even more for 1% / 0.1% lows — though it won't make a GPU-limited PC fast.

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
<summary><h3>$\textcolor{#D97706}{\textsf{Click to see my 7 benchmarks: screenshots and full tables}}$</h3></summary>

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
| Assassin's Creed Shadows (1440p, RTX 4080, $\textcolor{#D97706}{\textsf{only a few blocks on}}$) | +0.8% average FPS, +4.1% 1% lows, +7.9% 0.1% lows | bubthebozo |
| Windows at idle (32 GB PC) | 5.2 GB less memory in use (-44.8%) | a ZeroHook user |

<details>
<summary><h3>$\textcolor{#D97706}{\textsf{Click to see the 3 user benchmarks: screenshots and full tables}}$</h3></summary>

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

#### Assassin's Creed Shadows ($\textcolor{#D97706}{\textsf{with only a few of ZeroHook's blocks on}}$) — Ryzen 7 5800X3D + RTX 4080, 1440p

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

ZeroHook blocks those files at the Windows permission level, so they **can't be loaded** at all.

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

ZeroHook sets these services to Manual and stops the apps starting with Windows, so nothing polls in the background unless you open the app yourself. If your lighting resets without them, the **RGB protector** applies it at sign-in and closes the app again.

> Use an on-screen monitor or GPU tuning app like MSI Afterburner, ASUS GPU Tweak III, EVGA Precision X1, NV-UV Play or HWiNFO? Turning off sensors you don't need (especially GPU power and embedded controller sensors) helps in the same way — and **More -> OC / UV & GPU tools** offers a 1-click GPU Power percent polling toggle for MSI Afterburner plus opt-in passive sign-in auto-close for Afterburner, GPU Tweak III, Precision X1 and NV-UV Play so your applied overclock or undervolt stays active with zero background polling.

### Hidden web apps and background suites cost RAM, CPU and GPU time
Windows Widgets, Windows Search, the Microsoft Copilot app and the Xbox app keep Microsoft Edge WebView2 (`msedgewebview2.exe`) running in the background, and Microsoft Edge stays loaded after you close it (startup boost and background mode). Each WebView2 app runs its own set of browser processes, including a GPU process, so web pages you never look at keep holding memory and doing GPU work while you play. Add an RGB suite, motherboard software, a few launchers and Windows AI Components Host, which can keep gigabytes of AI models in memory for Recall and Click to Do, and a good part of your PC is busy before the game even starts.

In the benchmarks above, blocking them left **2.4 to 7.2 GB more RAM free** at idle across 16 to 64 GB PCs (6.8 GB median / 7.2 GB at 5 minutes on a 64 GB desktop), and stopped the random 11–24% background CPU wake-ups seen at idle on Vanilla Windows (8% median CPU and 228 processes down to flat 0% CPU and 101 processes, with under half the threads and handles); how much you get depends on what's installed. It also takes that background work off your CPU and GPU. Edge's startup boost and background mode, Windows AI Components Host and the Copilot app are blocked by default. The **WebView2 apps** option covers Widgets, Search's WebView2 processes and Teams starting with Windows, and the **Game launchers** button the Xbox app and ten more launchers.

### CPU-bound vs GPU-bound games
ZeroHook cuts background CPU work, per-frame overlay hooks, sensor polling and background memory use — not raw GPU shader speed — so what you see depends on where a game is limited:

- **CPU-bound or high-FPS games** (1080p/1440p, competitive shooters, busy open worlds, upscaling without Frame Generation): every overlay hook (`Present()` / Vulkan layer), sensor read and background thread competes directly with the CPU and render thread, so ZeroHook improves **both average FPS and 1% / 0.1% lows**.
- **GPU-bound games** (4K, heavy ray tracing / path tracing): average FPS gains shrink or disappear because the GPU's shaders are already maxed out — **but** cutting background CPU stutters and removing hooks from the presentation (`Present()`) thread still helps **1% / 0.1% lows and frame pacing**, and keeping injected 4K overlay/capture buffers (Steam, Discord, NVIDIA capture) and background WebView2/GPU apps out of memory frees **VRAM** (up to 1.3 GB in the Black Myth: Wukong test). On GPUs near their VRAM ceiling (especially 8–12 GB cards), that headroom can stop VRAM-spillover stuttering completely.

Not sure which one your game is? Run the **FPS & Latency Check** while you play it: it tells you whether the CPU, the graphics card or an FPS cap set the pace.

### Less VRR flicker on OLED and VA monitors
VRR brightness flicker on OLED and VA panels happens when frame times swing sharply — making the display's refresh rate jump up and down (or briefly dip into Low Framerate Compensation) and shifting dark-grey gamma for a flash. Because ZeroHook removes background frame-time spikes from overlay hooks, RGB/motherboard sensor polling, background WebView2 GPU apps and Windows Defender scans (and keeps overlays from causing borderless-windowed VRR handoff hiccups), steadier 1% and 0.1% lows can help reduce background-induced VRR flicker. It won't fix flicker caused by the game engine itself (shader compilation, traversal stutters, loading screens or wide GPU-load swings) — pairing ZeroHook with a steady FPS cap your PC can hold consistently helps most there.

### Set it once, forget it
- **Nothing left running:** ZeroHook doesn't sit in the tray using CPU or RAM while you play.
- **Survives updates:** launcher updates can replace overlay files, and Steam, Epic / EOS, GOG Galaxy, EA app, Ubisoft Connect and Discord (including Discord Phoenix's `phoenix-*` builds) can re-enable their Vulkan layers or drop fresh overlay DLLs when they start or self-update. The **Auto-Run** task (turned on by Block Everything and Block Overlay Hooks Only, or manually via the **Auto-Run** button) re-applies your blocks 60 seconds after each sign-in and skips everything on your Exclusions List (wildcarding versioned folders like `app-*` and `phoenix-*` so exclusions survive updates). It follows your chosen scope: after Block Everything, everything under your ticked options; after Block Overlay Hooks Only, only the overlay hooks; or **selected items only** if you turned Auto-Run on after **Block Selected** and chose to keep only your blocked items (updated automatically by later Block Selected / Restore Selected actions). Clicking **Auto-Run: ON** to turn it off asks to confirm first and lists what stops (the launcher relaunch task, RGB protector, OC / UV sign-in auto-close, or sign-in auto-updates if enabled) while keeping your current blocks and any selected-items list saved. When Steam, Epic Games / Epic Online Services, GOG Galaxy, EA app, Ubisoft Connect or Discord is installed, Auto-Run also registers a single lightweight companion task (`ZeroHook_LauncherReapply`, triggered by Windows' Process Creation event for `steam.exe`, `EpicGamesLauncher.exe`, `EpicGamesLauncherUpdate.exe`, `EpicOnlineServicesHost.exe`, `GalaxyClient.exe`, EA app's `EADesktop.exe`, Ubisoft Connect's `upc.exe` and Discord's `Update.exe`, `Discord.exe` and `updater_bootstrap.exe`) that re-applies their overlay/Fossilize DLLs, Vulkan layers and Ubisoft Connect's background update task (when Updaters is ticked) 20 seconds after they start (respecting your Exclusions List and selected-items scope, and self-syncing its triggers when EA app updates to a new versioned folder), so restarting a launcher mid-session, self-updates, or not starting Steam with Windows no longer leaves their overlays or Vulkan layers on. Turning Auto-Run off or running Restore Everything removes it and puts Windows' Process Creation audit policy back the way it was before. If Auto-Run was on and its scheduled task or `%ProgramData%\ZeroHook` copy later disappears unexpectedly (for example if antivirus quarantined it), ZeroHook alerts you at launch with a read-only **Protection history** link to Windows Security so you can review or restore it yourself (ZeroHook never adds itself to antivirus exclusions automatically). To turn the Vulkan layers off again right away, click **Reapply Vulkan** in the top status strip.

---

## Features

### Bloat & Overlay Blocker
| What | How it's blocked | Restored to |
|---|---|---|
| **Overlay & hook DLLs**: Steam, Discord, Epic (EOS), EA, Ubisoft, GOG, Overwolf, OBS/Streamlabs, Medal, RTSS, NVIDIA and AMD capture, and more | Adds a *Deny Read & Execute* permission. No file is deleted or edited. | Permission removed |
| **Vulkan implicit layers** (machine-wide and per-user) | Layer marked as disabled in the registry | Enabled |
| **Xbox Game Bar / Game DVR** background capture & startup tips | Capture settings and Game Bar's 'Show tips when I start a game' popup turned off, and the controller's Xbox button no longer opens Game Bar over the game. **Windows Game Mode's switch is never touched**, and its list of games changes only when you click **Add** or **Remove** in the **Game Mode list** window. | The values from before |
| **Vendor services**: MSI, ASUS, Corsair, Razer, Logitech, SteelSeries, Gigabyte, SignalRGB, HP, Samsung, OneDrive, Dropbox, Adobe... (NZXT CAM only if you tick it, since it also runs fan and pump curves) | Set to *Manual* and stopped | The start type it had before |
| **Startup entries & shortcuts** (RGB and peripheral apps, Logitech Download Assistant, LG Monitor App Installer, XboxStat from the old Xbox 360 Accessories, Overwolf, Adobe, OneDrive, Google Drive, Edge, Chrome, Opera and Opera GX auto-launch, Send to OneNote, Office Startup Boost...) | Disabled the same way Task Manager does; shortcuts moved to a backup folder | Enabled / moved back |
| **Vendor scheduled tasks** | Disabled | Enabled |
| **Microsoft Edge in the background**: background mode (keeps running after you close it) and startup boost (starts at sign-in) | Turned off with Microsoft's *Recommended* Edge policies, so you can still turn them back on in Edge's settings. Any policy makes Edge count as managed, which would turn off its Secure DNS, so ZeroHook keeps Secure DNS on automatic, Edge's default | Policies removed |

Restore puts each item back the way it was right before ZeroHook first blocked it, and leaves alone what was already off: see [Undo Everything](#undo-everything).

### Options
Each option applies straight away when you tick or untick it, and Block Everything and Auto-Run follow your choices. Unticking puts back only what ZeroHook changed; when an item can't be put back, a red `[NOT RESTORED]` line says how many and how to try again.

| Option | Default | What it does |
|---|---|---|
| **Block Steam overlay** *(PCs with Steam)* | On | Blocks Steam's in-game overlay (Shift+Tab, screenshots, chat, its FPS counter) in the games Steam starts. Untick it to switch the overlay back on at once (its files go on your Exclusions List, so Block Everything and Auto-Run leave them alone) and tick it to block it again; restart Steam and the game afterwards. It uses the same Exclusions List entries as the Steam overlay choice of your first **Block Everything**, the Exclusions List's **Steam overlay** quick select and **Controllers**, so they always agree; a dash means part of it is on (**Controllers** can keep Steam Input's two DLLs alone). Untick it while you play Steam games with a non-Xbox controller (see [Important Notes](#important-notes)). |
| **Block Steam Fossilize** | On | Blocks Steam's shader-recording Vulkan layer. Steam still downloads its shader pre-caches. |
| **Block Steam web helper** *(PCs with Steam)* | On | Turns off Steam's three Chromium web-view acceleration settings (`GPUAccelWebViewsV3`, `H264HWAccel`, `SmoothScrollWebViews` under `HKCU\Software\Valve\Steam`), lowering `steamwebhelper.exe` GPU and memory overhead. Steam's store, library and chat keep working normally. |
| **Block AI services** | On | Sets the Claude and ChatGPT desktop apps' background services and Windows AI Components Host (Recall, Click to Do) to Manual, stops Claude, ChatGPT (Codex), Gemini and the Microsoft Copilot app (when its *Auto start on login* setting is on) starting with Windows, turns off Office Actions Server and Office Startup Maintenance, and sets Windows 11's documented policies to turn off Recall, Click To Do, the Settings AI agent (Copilot+ PCs), Paint AI (Cocreator, Image Creator, Generative Fill), Notepad AI and Windows Copilot (23H2 policy). On Windows 11 it also keeps the Copilot app from running in the background ("Hey Copilot" then only listens while the app is open). Chat and Office keep working. |
| **Block telemetry** | On | Turns off things that only send usage data: Firefox's Default Browser Agent, Chrome's usage metrics helper, Office, Visual Studio (CEIP and surveys, on Visual Studio PCs) and NVIDIA (`\NvTmRep*`, `\NvTmMon*`) telemetry tasks and opt-outs, Intel Computing Improvement Program (Intel SUR / QUEENCREEK, `IntelCollectorService`, `IntelTelemetryAgent`), HP Insights Analytics, Canon's printer Extended Survey Program, Autodesk's crash reporter, Lenovo's Universal Device Client (set to Manual), the AMD User Experience Program, AppsFlyer tracking IDs, and Windows' own feedback, CEIP, FeatureConfig usage telemetry (`UsageDataReporting`, `BootstrapUsageDataReporting`, `GovernedFeatureUsageProcessing`, `UsageDataFlushing`, `UsageDataReceiver`), `SustainabilityTelemetry`, MRT, PerfTrack, Application Impact Telemetry (AIT), AppCompat inventory (never DisableEngine) and tips/promotions tasks. For your account it also stops Windows installing suggested Store apps by itself and turns off File Explorer OneDrive/M365 banners, Start tips and account/OneDrive nags, Settings suggestions and account nags, suggested apps in Windows Share, Windows 'Suggested' promotional toast notifications, lock-screen suggestions, and the *Let's finish setting up your device* and welcome screens after updates. |
| **Block Windows extras** | On | Turns off the Windows telemetry service (DiagTrack) and its DiagTrack ETW boot loggers (`AutoLogger-Diagtrack-Listener`, `Diagtrack-Listener`), the Compatibility Appraiser (including Windows 11 26H2's `MareBackup` task), `StartupAppTask`, `Diagnosis\UnexpectedCodepath` and disk data tasks, Downloaded Maps Manager and Windows Phone IP over USB Transport (`IpOverUsbSvc`) starting by itself (set to Manual), Phone Link and Cross-Device Resume in the background, Power Automate starting with Windows, and Bing web results, cloud search and search highlights in Windows Search. |
| **Block WebView2 apps** | On | Stops the hidden Edge browsers (`msedgewebview2.exe` in Task Manager) that Windows and Microsoft's apps run without you opening anything: Widgets, lock-screen widgets and the news feed (with local Group Policy fallback on newer Windows 11 Pro/Enterprise builds, plus keeping Widgets board and service from running in the background), Windows Search's WebView2 background processes (Windows 11), and Microsoft Teams (unified and personal), Microsoft 365 Copilot (Office Hub), Microsoft 365 Companions (Calendar, Files, People) and the Microsoft Start feed app starting with Windows. On Windows 11 it also keeps Microsoft 365 Copilot from running in the background. WebView2 itself stays installed, so the apps you open, Teams included, work as before. Part of **Windows extras** up to 1.4.3: if you had unticked that, this starts unticked. |
| **Block background updaters** | Off | Turns off Edge, Google, Brave, Opera, Vivaldi, Firefox, Zen Browser, Ubisoft, NVIDIA App, AMD, Intel Driver & Support Assistant, Zoom, Overwolf, Foxit, K-Lite, Ryzen Master, Microsoft Office, OneDrive, Plex, MEGA, Autodesk Access, Java, HidHide, ViGEmBus, Nefarius VirtualPad, FxSound, Gyazo, Cloudflare WARP, Gaijin.Net, EaseUS, ONLYOFFICE, Dell Update, Alienware Command Center, GIGABYTE's OnFly X3D installer and other background updaters. Office still updates from File > Account. Dell Update and SupportAssist need their service: untick this to use them. Also turns off Windows Update Delivery Optimization peer-to-peer sharing (updates still download directly from Microsoft), stops the motherboard's BIOS installing apps at every start (WPBT), such as GIGABYTE Update Service or Armoury Crate, and stops Windows installing companion apps by itself when you plug in a device (such as LG's monitor app with its McAfee ads). Drivers still install. It also stops Windows looking for newer speech models every day (voice typing and speech voices): the ones you have keep working, but untick this before you add a speech language, which may need that download. |
| **Block browser AI models** | Off | Stops Chrome downloading Google's on-device AI model (Gemini Nano, about 4 GB) and Microsoft Edge its own, removes a model already downloaded, and disables both browsers' built-in on-device AI web APIs (`BuiltInAIAPIsEnabled = 0`). Chrome's writing help and on-device scam detection need the model, and both browsers show they are managed by your organization while it's on (ZeroHook keeps their Secure DNS on automatic, the browsers' default). |
| **Privacy** | Off | Turns off data Windows and Microsoft Edge send about you: optional diagnostic data (Windows keeps sending only the required data), inking/typing linguistic telemetry, diagnostic log and crash dump collection sent to Microsoft, the advertising ID, tailored experiences, feedback requests, activity history, Start app-launch tracking, cross-device cloud clipboard sync (keeps local `Win+V` history), websites accessing your Windows language list, Windows Settings online tips/help cards, and Edge's optional diagnostic data, ad personalization, third-party search telemetry, Spotlight and feature recommendations, Shopping assistant, failed-URL web suggestions and prompts to make it your default browser. Set as policies or user preferences, so unticking gives back your own choices. It doesn't make games faster; Windows Settings and Edge show the policy items as managed by your organization, and Windows Insiders should leave it off. |
| **Block Game Bar in the background** | Off | Keeps Xbox Game Bar (and Windows 11's Edge Game Assist in-game WebView2 widget) from running in the background when you're not using it, so it doesn't start on its own and stay in memory. Win+G still opens it; pinned widgets, party chat and Xbox notifications stop while it's closed. Set as a policy, so Windows Settings shows Game Bar's background setting as managed by your organization. Takes effect after you sign out or restart. Game Bar's recording and the controller's Xbox button are already off with Block Everything, so this saves memory, not frames. **Overlay status**, and the activity log when you click the overlay hooks card, show whether it's blocked. |
| **Block NVIDIA telemetry** *(NVIDIA only)* | Off | Blocks NVIDIA's telemetry library (`NvTelemetryAPI64.dll` and its bridge), which DLSS loads into your games, the same way as NVIDIA's capture DLL. DLSS keeps working. Blocked only for programs you start (games); NVIDIA's own services can still load it, because its LocalSystem Container service crashes without it. The NVIDIA app and GeForce Experience need the library and don't open while it's blocked, so ZeroHook asks first when one of them is installed; to use them again, untick it: ZeroHook restarts NVIDIA's background service, so they open right away. |
| **Block RTX Dynamic Vibrance** *(NVIDIA only)* | Off | Blocks NVIDIA's AI colour filter plugin (DeepDVC), which your driver downloads to `ProgramData\NVIDIA\NGX\models\sl_deepdvc_*` and games load together with DLSS (`sl.deepdvc.dll`) even when the effect is off; newly installed game folders are also scanned incrementally on store refresh, Block Everything and Auto-Run. DLSS, Frame Generation and Reflex keep working; RTX Dynamic Vibrance stops working in games. It also helps when Windows Errors shows games crashing in the plugin: a broken NVIDIA update of it can crash games that never use the effect. |
| **Block AMD overlay** *(AMD graphics only, not tested yet)* | Off (on for some PCs, see the next column) | Blocks AMD's overlay hook (`amdihk64.dll` / `amdihk32.dll`) the same way as NVIDIA's capture DLL, so it can't load into your games. AMD Software keeps running; its in-game overlay, metrics overlay and recording stop working. Shown when ZeroHook finds AMD Software or the hook itself, which AMD's display driver also keeps in its own folder: games can load it from there too. While it's off, Live DLL Hooks shows a loaded AMD hook as `KEPT`, with **[Turn on]** to turn this on from there. On by default on a PC whose only AMD graphics is the one built into the CPU, next to an NVIDIA or Intel card, also without AMD Software, after an update too unless you ticked or unticked it yourself or unticked AMD Software. |
| **Block AMD Software** *(AMD Software only, not tested yet)* | Off (on for some PCs, see the next column) | Stops AMD Software (Adrenalin) starting with Windows, so its background programs (RadeonSoftware, AMDRSServ, AMDRSSrcExt, amdow) don't run. The graphics driver keeps working; open AMD Software yourself for its metrics, recording or per-game controls. Leave it off if you undervolt or overclock your graphics card in AMD Software. On by default on a PC whose only AMD graphics is the one built into the CPU, next to an NVIDIA or Intel card, after an update too unless you ticked or unticked it yourself: your games run on that card, so AMD Software would only put its overlay hook into them. AMD overlay is ticked with it. |
| **Block AMD External Events** *(desktops with built-in AMD graphics)* | Off (on where it's shown, see the next column) | Sets AMD External Events Utility, a service of AMD's display driver, to Manual and stops it, with the client it starts in your account (`atieclxx.exe`), which reads your mouse input in the background. Shown only on a desktop whose only AMD graphics is the one built into the CPU, next to an NVIDIA or Intel card, while no screen is connected to the AMD graphics: your screens' FreeSync or G-SYNC is then run by that card. ZeroHook looks at your screens at every launch and sign-in, and sets the service back to Automatic as soon as one is connected to the AMD graphics, where FreeSync in borderless windowed games needs it. A screen on the motherboard that's switched off or unplugged when ZeroHook looks is only seen at the next launch or sign-in. Never on laptops, handhelds or all-in-ones, whose own screen can be switched between the two graphics while they run. Restart Windows afterwards. On by default where it's shown, after an update too unless you ticked or unticked it yourself. |
| **Block Bonjour** *(PCs with Apple's Bonjour)* | Off | Blocks Bonjour's network name lookup add-on (`mdnsNSP.dll`). Bonjour, which iTunes, iCloud, some Adobe apps and printer software install, has Windows load it into every program that looks up a network name, your games included. It only answers names that end in `.local`, so it costs games nothing: tick this if you want it out of them anyway. iTunes, iCloud and Bonjour printing keep working, because they talk to the Bonjour service directly, and other programs look up `.local` names with Windows' own resolver. Restart your games afterwards. |
| **Block Office push** *(PCs with Microsoft Office)* | Off | Turns off Microsoft Office's `Office Background Push Maintenance` scheduled task (`opushutil.exe`, Daily + Logon). Word, Excel and PowerPoint keep working; Office and Outlook desktop push notifications (such as live document comments or alerts) may stop until you untick this. |
| **RGB protector** *(button)* | Off | Your RGB apps stay blocked, but Auto-Run starts the ones you choose at sign-in, lets them set your lighting, then closes them again (including orphaned ASUS Aura HAL helpers such as `Aac3572MbHal_x86` / `extensionCardHal_x86` spawned by `LightingService` after it stops, without touching fan/AIO/ROG Ally/GPU tools). A blocked service, scheduled task or startup entry that an app switches back on or starts meanwhile (ASUS Armoury Crate and GIGABYTE Control Center do) is blocked again once the apps are closed. Works with MSI Mystic Light, SignalRGB, ASUS Armoury Crate / Aura and OpenRGB (all four marked `TESTED`), plus Gigabyte RGB Fusion / Control Center (`SHOULD WORK`), with a **Test now** button. An RGB app that is on your Exclusions List shows **[Move to RGB protector]** next to it to take it off the list, block it and tick it there in one step. The intro box collapses automatically once RGB protector is turned on, and RGB apps not found on your PC sit neatly behind a collapsible row. The window also explains why other RGB apps aren't started: ASRock Polychrome Sync, Logitech G HUB (use On-Board Memory Mode / Onboard Memory Manager with Windows Dynamic Lighting off, or Exclusions List for headsets / non-onboard gear), Corsair iCUE (save lighting in Device Memory Mode in iCUE 5 / Hardware Lighting in iCUE 4 so devices keep it natively with iCUE closed, since Corsair firmware reverts to onboard memory 1–2 minutes after iCUE closes; use Exclusions List for software-only effects, Murals, LCDs or active fan/pump curves), Kingston FURY CTRL and G.SKILL Trident Z Lighting Control don't need it, Razer Synapse and SteelSeries GG devices only show custom lighting while their app runs, and Lian Li L-Connect 3 and NZXT CAM also control fans (ZeroHook leaves both running; tick **Block NZXT CAM** in the RGB protector window if you only use CAM for lighting). The apps start without admin rights, as they would at a normal sign-in; only a program installed in Program Files (such as OpenRGB, which needs it for RAM and motherboard lighting) starts as admin. MSI's LEDKeeper2 is handled the same way: Block Everything turns off its sign-in task, and RGB protector starts and closes it. None of MSI Center's other services or startup entries need to run (or stay on your Exclusions List) for RGB protector to set your Mystic Light lighting. |
| **Windows tweaks** *(button)* | None | Nineteen optional, 100% reversible Windows tweaks with plain-English explanations — organized into **Latency & Power** and **Windows & Quality of Life** with live search (`Ctrl+F`), quick filter chips (`All`, `Applied`, `Latency & Power`, `Windows & QoL`), compact 1-line summaries with collapsible **Details** per tweak (live status stays visible) and **Show all details / Hide details**: **Fault Tolerant Heap (FTH) off** (x64; clears existing FTH entries and prevents new ones after restart), **Sleep Study & Power Efficiency Diagnostics off** (best for desktops; leave off on laptops/handhelds if you use `powercfg /sleepstudy`), **MMCSS background CPU reserve (`20% -> 10%`)** (Microsoft's documented floor; needs restart), **Windows Dynamic Lighting off** (Windows 11 23H2+; leave off if you use Windows Dynamic Lighting instead of vendor RGB apps), **Network adapter (NIC) power-saving off** (turns off driver-exposed Ethernet power-saving such as EEE, Green Ethernet, DMA Coalescing and SIPS; records exact original values per adapter for Restore without resetting networking), **USB power-saving off: Selective Suspend & USB 3 LPM (AC power)** (AC power only — battery settings untouched; stops Windows putting USB mice, keyboards, headsets, DACs and USB 3 links to sleep between inputs; on laptops can slightly raise plugged-in idle/sleep heat; exact original AC values saved for Restore), **PCIe Link State Power Management (ASPM) off (AC power)** (AC power only — battery settings untouched; turns off PCIe link sleep on AC power; on some PCs, a link that has to wake up adds a small delay or causes PCIe errors, but on my PC it made no difference for the graphics card; don't tick it with an Intel Arc graphics card, which can't save power at idle without it; on laptops can slightly raise plugged-in idle/sleep heat; exact original AC value saved for Restore), **Storage power-saving off: NVMe & SATA/HDD (AC power)** (AC power only — battery settings untouched; matches Microsoft's High performance AC storage defaults while keeping Windows Balanced: sets Primary & Secondary NVMe transition latency tolerance to `0 ms`, SATA AHCI LPM to `Active` with Adaptive off, and Hard disk turn-off timeout to `Never`; NVMe drives may idle ~3–6 °C warmer on AC; exact original AC values saved for Restore), **Windows Fast Startup off** (keeps normal Hibernate while making Shut down do a clean cold driver boot), **File Explorer background preloading off** (Windows 11; saves ~35-70 MB RAM without locking Folder Options), **Win32 Long Paths enabled** (removes the 260-character path limit for long-path-aware apps like modded games; needs restart), **Taskbar 'End task' button** (Windows 11 23H2+; adds *End task* to taskbar right-click menus without enabling Developer Mode), **Startup app delay off (Explorer Serialize)** (best on SSDs; sign-in speed only, no FPS effect; removes Explorer's post-sign-in idle wait and 10 s startup throttle; takes effect after sign-out or restart), **Communications audio ducking off** (sets Windows' Sound > Communications to *Do nothing* so voice chat doesn't drop game volume by 80%), **Keep Windows from emptying the DirectX Shader Cache** (Windows' automatic clean-up can empty it when Storage Sense is on or the Windows drive is nearly full, and your games then compile their shaders again; this takes it off that clean-up's list, while Disk Cleanup and ZeroHook's **Shader Cache** button can still clear it; also a tick box in the **Shader Cache** window), **Mouse acceleration off (Enhance pointer precision)** (the pointer then always moves the same distance for the same movement of your hand, however fast it is; most newer first-person games ignore this Windows setting, but it counts on the desktop, in menus and in many strategy, MOBA, action RPG and older games; no FPS effect; takes effect immediately, and your exact original values are saved for Restore), **Windows Search indexes less** (Windows 11 24H2+; since August 2026, Windows adds the folders you use most to its search index by itself, which Microsoft brings to PCs step by step, and this turns that off; it also takes back a policy that has Windows index at full speed even while you play; searching keeps working, and folders that are in the index already stay there; small effect: on my PC, a game that the CPU held back had about 1% less FPS and 3% lower 1% lows, but only while Windows was indexing; needs restart), **Boot-time kernel logger off (GlobalLogger)** (only available on PCs where other software has switched Windows' boot-time kernel logger on, where it records a kernel trace from every boot and keeps the NT Kernel Logger busy; clean-up only, no FPS gain expected; needs restart; leave it unticked if you use boot tracing yourself or if a game's anti-cheat or other software you still use needs it, as I haven't tested it with anti-cheat software yet), and **SysMain (SuperFetch) service off** (SSDs only; leave off on HDDs; mostly for 8-16 GB RAM PCs with background disk spikes). After **Save**, ZeroHook asks for a restart only when a tweak that needs one really changed something, and the Activity Log names the tweaks that take effect after you sign out instead. |
| **CFG & Core isolation** *(button)* | Off | Turns off, only when you tick it, Control Flow Guard (CFG) for the whole system and Core isolation: Memory integrity (HVCI), and VBS too when its own switch turned it on and Credential Guard doesn't use it. Each has its own tick box, a warning first and a restart afterwards (Restart, not Shut down with Fast Startup on). **What you gain:** Memory integrity off gives about 2–5% more FPS and better 1% lows in CPU-bound games on recent CPUs, up to about 10% on older ones, and little to no difference when the GPU is the limit; CFG off makes about 0% difference to average FPS, sometimes slightly smoother 1% lows in stutter-prone DX12 games. To try CFG off on one game only, which is safer, use **CFG off per game** on the **Defender Exclusions** tab. **What you give up:** Windows is less protected (CFG stops exploits from hijacking programs, and Memory integrity blocks malicious or vulnerable kernel drivers); Riot Vanguard (VALORANT, League of Legends) won't start with CFG off (error VAN 9002) and can ask for Memory integrity, and FACEIT may require VBS and Memory integrity for some players. Block Everything, Block Selected and Auto-Run never change these. Unticking, or **Restore Everything**, puts back exactly what ZeroHook changed (noted in `HKLM\SOFTWARE\ZeroHook\SecurityFeatures`, so a System Restore rolls it back too). ZeroHook leaves them alone when a policy (Group Policy or device management) sets them, when Core isolation is locked in the firmware (UEFI lock) or when VBS is Mandatory. When one is already off and ZeroHook didn't turn it off, its box is greyed and the card says how to turn it on in Windows Security, with a link straight to that page (Exploit protection for CFG; Core isolation for Memory integrity, which checks your drivers before turning it on). PC Health Check's CFG and Core isolation cards, Save Report and Change History show what ZeroHook turned off. When VBS keeps running for another Windows feature (Credential Guard, Windows Hello Enhanced Sign-in Security, Firmware protection or Kernel-mode Hardware-enforced Stack Protection), the window names it and says how to turn it off, and it shows when Hyper-V, WSL 2, Windows Sandbox or another Windows feature keeps Windows' hypervisor running, with a link to **Windows Features**. |
| **Power plan** *(button)* | Nothing changed | Shows what your power plan's settings mean for games, in plain words and beside the numbers Windows and your CPU's maker have for your CPU. Then you keep your plan or choose one of two others. **ZeroHook plan:** a copy of Windows' Balanced with your CPU maker's own High performance numbers for your CPU, and USB, PCIe and disk power saving off (with an Intel Arc graphics card, PCIe's stays as in your plan, because the card needs it); the CPU still sleeps when it has nothing to do. It is for desktop Ryzens with one chiplet. I haven't tried it on Intel and other desktop CPUs yet, so there you compare it in your game first. CPUs with two chiplets don't get it, because AMD asks for Windows' own Balanced there. **Balanced + Best performance:** Windows' own plan with its power mode *Best performance*. **What to expect:** next to nothing. In one of three games on my PC, both were 0.2 to 0.3% faster than Balanced and used 1 W more, and in the other two there was no difference, not even where the CPU was the limit; with a test program that loads the CPU like a game, the 1% low was 5 to 6% higher. The window helps most when it finds something in your plan that slows games down, such as a capped clock. It also tells you when your plan lets short tasks start on any CPU instead of the fastest ones first, as some plans from the internet do: on my PC, an older game ran 5% faster with that, and a newer one had 10% lower 1% lows. So the ZeroHook plan comes without it, and when your game was faster with it in a comparison, a tick box on the plan's card switches it on (for every game). Which CPU handles the graphics card's interrupts isn't part of the ZeroHook plan: the **Interrupt Affinity** tab sets that. **Compare in my game** switches between the plans, the ZeroHook plan also with short tasks on any CPU, while you stand still in your game (6 to 14 minutes) and says which differences are real and which ones chance alone can explain; **Copy result** puts the figures and your PC's main parts on the clipboard, so you can share them. **Undo:** **Go back to my plan**, or **Restore Everything**. Laptops and handhelds are left alone, and so is a plan that a policy sets. |
| **Game Mode list** *(button)* | Nothing added | Windows turns Game Mode on only for the games on its own list, so a game it doesn't recognise never gets it. The window opens straight into your detected games list (with the background note folded behind **How Game Mode list works**, plus live search with `Ctrl+F` and `Esc` clear), and **Add** puts one on it the same way as *Remember this is a game* in Game Bar: it takes the game's program that is running, otherwise its most likely .exe (a launcher only when the game's folder has nothing else), and shows it before anything is added. A game with only its launcher on Windows' list, such as an Unreal Engine game's starter, shows NOT ON THE LIST and LAUNCHER LISTED: Windows turns Game Mode on per program, so **Add** puts the game's own program on it. **Add all** does the same for every game that isn't listed, and shows all the programs first. **Add a program (.exe)** is for any other game, **Remove** takes a game off again, **Remove all added** every game ZeroHook added, and **Remove not installed** every program marked NOT INSTALLED: still on Windows' list but no longer on your PC, because Windows keeps a game on its list after it is uninstalled. A game Windows knows gets on the list by itself the first time you play it, so adding matters for the games it doesn't recognise; adding the others too gives them Game Mode the same way. **When it helps:** worth it most on a Ryzen 9 with two CCDs (7900X3D, 7950X3D, 9900X, 9950X, 9900X3D, 9950X3D, 9950X3D2, 7945HX3D): AMD's driver keeps a game on one CCD only while Game Mode is on for it, so add all your games. On other CPUs the gain is small: steadier 1% lows when Discord or a browser runs beside the game, and no driver installs or restart prompts mid-game. A few CPU-heavy games lose a little with it, so remove one that feels slower. Add games only, not tools or launchers: Game Mode follows the window in front. Windows keeps this list per account, and ZeroHook changes the one of the account that is signed in. Game Mode's own switch in Windows Settings isn't changed. |
| **Game launchers** *(button)* | None | Choose which launchers may not start with Windows in a resizable, scrollable list: Steam, EA app, Epic Games Launcher, GOG Galaxy, Ubisoft Connect, Riot Client, Battle.net, Rockstar Games Launcher, Xbox app, Playnite, Discord. Each shows whether it starts with Windows now, and if it doesn't, whether it has no startup entry or one that is switched off. **Save** also switches off a ticked launcher that started with Windows again. Games still open their launcher when needed, and with Auto-Run on, Steam, Epic, GOG Galaxy, EA app, Ubisoft Connect and Discord (including Discord Phoenix) overlay and Vulkan layer blocks are still re-applied 20 seconds after they start. |
| **Controllers** *(button)* | Helper | Shows connected game controllers right now (Xbox / XInput, PlayStation, Nintendo Switch, Valve Steam Controller and other wired or Bluetooth / 2.4 GHz HID gamepads), confirms that Windows' controller services (`XboxGipSvc` and `GameInputSvc`) are healthy and never modified by ZeroHook (warning if another tool disabled one or if Microsoft GameInput is installed twice), toggles Steam Input support with one click (defaults to keeping only Steam's 2 `GameOverlayRenderer` DLLs so Vulkan games keep `SteamOverlayVulkanLayer` blocked, with an opt-in checkbox to also keep the 4 Steam Vulkan overlay hooks for in-game `Shift+Tab` / Steam Input menus in Vulkan games while keeping Steam Fossilize separate), toggles the controller's Xbox button opening Game Bar independently from Game DVR recording (`UseNexusForGameBarEnabled`), detects installed controller companion apps and virtual gamepad drivers (PlayStation Accessories, Xbox Accessories, DualSenseX, DS4Windows, Flydigi Space Station, GameSir Connect, 8BitDo Ultimate Software, reWASD, ViGEmBus, HidHide — confirming when ZeroHook leaves them untouched, with a 1-click toggle if blockable DualSense hooks/services are present), and checks live AC USB power-saving status for USB dock or 2.4 GHz dongle troubleshooting. |
| **OC / UV & GPU tools** *(button)* | Off | Dedicated window for GPU/CPU overclocking, undervolting and monitoring tools (same layout as **RGB protector**, with the intro box auto-collapsed when on and tools not found on your PC tucked behind a collapsible row). Offers opt-in passive sign-in auto-close during Auto-Run (~60 s after sign-in, configurable min wait, default 15 s) for **MSI Afterburner** (with live `Power %` status, a 1-click **Disable / Restore GPU Power percent polling** button, and a warning when `SwAutoFanControl=1` software fan curve is on), **ASUS GPU Tweak III** (closes `GPU Tweak III.exe` and its helpers in `GPUTweakIII` — with an explicit Power Detector+ per-pin alert & custom fan curve warning for supported ASUS GPUs; if kept open for pin safety, turn OSD off inside GPU Tweak III so `GTIII-OSD64.dll` stays out of games), **EVGA Precision X1** (`PrecisionX_x64.exe`; its overlay hook is already blocked separately), and **NV-UV Play** (`NV-UV-Play.exe`; for static undervolt curves — warns that closing disables UV Pilot per-game switching, DCC, Stabilizer, custom fan curves and overlay). Never touches their Windows startup entries and never closes manual launches or during Block Everything. Also lists live status and guidance for **mVolt+** (built-in *Apply startup profile, then exit*, switching `Fan Curve Editor > Controller` from `mVolt` to `GPU` for custom fan curves), **Silicon Tuner** (`SiliconTuner.exe` / `SiliconTunerHelper.exe`, close after applying or exporting curve to Afterburner), **AMD Ryzen Master** (doesn't start with Windows), **Intel XTU** (`XTU3SERVICE` kept), **FanControl / Argus Monitor**, **ThrottleStop** and **HYDRA** (kept running), and **HWiNFO / HWMonitor / GPU-Z / AIDA64**, and warns when 2+ GPU/hardware monitors are running together. |

- **Exclusions List:** items you tick are never blocked. What you already excluded is listed at the top, under **ALREADY EXCLUDED**. The first **Block Everything** on a PC asks which overlays and apps to keep and puts them here; this window (along with **Block Selected**, **Restore Selected** and **Overlay & app FPS cost** at the bottom-left of the main window) includes an **FPS cost** button showing ballpark FPS, frame-time and memory cost across **Overlays & hooks** and **Motherboard & background** — sorting apps found on your PC first under **On this PC** (with `(N on this PC)` tab counts) and reminding you that switching an overlay off inside its own app often still leaves its DLL hooking into games. Once you have compared two checks of the same game, its first card shows the difference you measured yourself (see **FPS & Latency Check** below). Keeping an app's startup entry also keeps that app's services, so it doesn't ask for admin permission at every start, and keeping RivaTuner's (RTSS) hook DLLs keeps its start with Windows. Includes inline state filter chips (`All`, `Already excluded`, `Changed`, `Active`, `Blocked`), live **FILTER TYPE** chips (`All types`, `DLL`, `Vulkan`, `Service`, `Startup`, `Task`, `Setting`), toggleable Quick Selects (RGB & peripherals, controllers, Steam and Discord overlays, recording & streaming, FPS counters, cloud storage, AI assistants and background updaters — hiding 0-hit groups on your PC), collapsible app groups (`Collapse groups` / `Expand groups`), live `+N added / -M removed` change tracking with **Reset**, and `Esc` to clear active search or filters before closing.
- **Block Selected:** block only the items you tick, out of the ones that are still active, with the same state/type filter chips, toggleable Quick Selects, collapsible app groups and **FPS cost** button. Items on your Exclusions List and the items of options you haven't ticked aren't listed. It doesn't turn Auto-Run on by itself; if you click **Auto-Run: OFF** afterwards, ZeroHook lets you choose **Keep only my N blocked items** (and later Block Selected / Restore Selected actions update that list automatically).
- **Restore Selected / Restore Everything:** put single items or everything ZeroHook blocked back the way it was before, with the same state/type filter chips (including a **Was off** filter chip and `kept` search keyword for items already off before ZeroHook), toggleable Quick Selects, collapsible app groups and **FPS cost** button. What was already off before ZeroHook is left alone unless you tick it yourself.
- **Unified status strip:** combines the **TOTAL** counter (for example **125 / 125 BLOCKED**) with a proportional progress bar underneath (green when all blocked, amber when partial, red at 0%), kept-exclusions count and **Reapply Vulkan** button above one compact row of 6 clickable category tiles (**Auto-Run**, **Overlay Hooks**, **Vulkan Layers**, **Services**, **Startup**, **Settings**). Hover any tile for its full description and click it to filter (the active tile shows a sky-blue bottom accent bar; click again to clear). Items on your Exclusions List and unticked options aren't counted.
- **Overview & Activity log:** opens in a calm 2-column visual **Overview** with hairline-divided app rows — apps with active unblocked items auto-expand at the top, clean blocked apps show green text while flat exceptions (`1 kept`, `Starts w/ Win`) show in warm amber text, clicking any app row expands its items and inline tip action buttons, and clicking the **Auto-Run** tile shows a mirror-symmetric 2-card task summary (with **Show technical details** collapsed by default) — with a 1-click **Activity log** toggle for the classic monospace log (Block/Restore runs stay on Overview and show a completion banner with a 1-click **View log** button, while still recording every line in Activity log). Pick an app in **App filter**, or press `Ctrl+F` / type in **Search items...** (with an inline `×` clear button) to filter across all items. **Reset View** clears the search box and sets category and app filters back to All. **Full Rescan** scans everything again, your game libraries and the programs running now included.
- **Overlay status:** shows, per app, which overlay DLLs were found and whether each is blocked, excluded or optional (AMD's overlay hook and Steam's Fossilize layers are left alone, and counted apart, until you tick their option), and an Xbox Game Bar card: whether its recording is off, whether it may run in the background, and whether it's running now.
- **Running apps:** button next to **Overlay status** above the activity log (calm neutral by default; amber only when an active warning needs attention, such as Afterburner GPU Power percent polling, two hardware monitors running together, RTSS running while its hooks are blocked, or `discord_clips.exe` capturing in the background). Lists overlay, RGB, cloud and monitoring programs that are running right now as full-width cards in Overview with warnings sorted first (Steam, Discord — including live Phoenix Clips / Game Overlay checks with a 1-click **[Set Clips Off in Discord]** / **[Restore Discord Clips]** fallback link, a note that Discord Phoenix raises its own GPU priority to Realtime while you screen share (Go Live), which can cost some FPS in GPU-bound games and has no Discord setting, and legacy Electron Hardware Acceleration checks — NVIDIA Overlay, NZXT CAM, SteelSeries GG, AMD Ryzen Master, MSI Afterburner, `mVolt+`, ASUS GPU Tweak III, EVGA Precision X1, NV-UV Play, Silicon Tuner, FanControl, Argus Monitor, hardware monitors such as HWiNFO/HWMonitor/GPU-Z/AIDA64, the Xbox app, HP's ad notifications ...), with a tip on how to stop or tune each one. For **MSI Afterburner**, ZeroHook reads `Profiles\MSIAfterburner.cfg` and offers a one-click **[Disable Power percent]** / **[Restore Power percent]** link if GPU Power percent polling is active, plus an inline **[Auto-close at sign-in]** toggle. **ASUS GPU Tweak III**, **EVGA Precision X1** and **NV-UV Play** also show inline **[Auto-close at sign-in]** toggles (with Power Detector+ / OSD warnings for GPU Tweak III and UV Pilot / DCC / Stabilizer notes for NV-UV Play). For **mVolt+**, ZeroHook never kills it and instead points to mVolt+'s built-in *Apply startup profile, then exit* setting (noting that custom fan curves need `Fan Curve Editor > Controller` set to `GPU` instead of `mVolt`). ZeroHook doesn't close open programs here on its own.
- **Game library detection:** finds Steam libraries on any drive, plus Epic, GOG, EA, Ubisoft, Battle.net, Rockstar and Xbox games. Steam tools that aren't games, such as 3DMark, Borderless Gaming, Lossless Scaling, Wallpaper Engine, SteamVR, VR utility overlays (OVR Advanced Settings, XSOverlay, OyasumiVR, VRCFaceTracking) and Game Compressor, are left out. The list is remembered between launches, so ZeroHook opens about twice as fast.

### Live DLL Hooks
Reads the actual list of DLLs loaded inside a running game or program, so you can confirm a block really worked.

- **Visual Overview + Log view toggle:** results open in a compact 2-column visual **Overview** below a 1x4 summary strip (Verdict card with **Block all**, grouped **Overlays / Mods / Game Components** cards, **Game Health & Graphics** card, and **While Watching** timeline), keeping the last scan visible under a `Target exited` notice if a watched game closes, with a 1-click **Log view** toggle for the classic monospace log. **Copy summary** copies a clean masked summary.
- **Choose a process, use *Pick game window (3s)*, or tick *Auto-attach to games*** to start watching automatically when a game opens. **32-bit and 64-bit** are both supported. In the list of programs, a detected game shows its name from your game library, not its window's title, which many games show in the language they run in.
- **Disk state for every hook:** `NOT BLOCKED` (with **Block** and **Exclude** actions), `BLOCKED ON DISK` (loaded before the block, so restart the game), `EXCLUDED`, or `KEPT` when the option that blocks it (**Steam Fossilize**, **AMD overlay** or **Bonjour**) is off. AMD's and Bonjour's have **Turn on**, which turns that option on after asking.
- **Colour-coded groups:** red for overlays and capture, yellow for mods and third-party DLLs, grey for the game's own components (DLSS, FSR, XeSS / XeLL, DirectX 12 runtime, including the copies that come with your graphics driver) and NVIDIA's DLSS updates from your driver, which start collapsed.
- **Start watching** catches hooks that load mid-game, even ones that load and unload quickly, and keeps a timestamped **While Watching** timeline. While an FPS & Latency Check counts down and measures, the watch and **Auto-attach to games** wait, and a DLL that loads meanwhile is listed when the watch looks again. **Clear** resets the view and log.
- **Game Mode:** a card and a `[GAME MODE]` line say whether the program is on Windows' game list, with **[Add]** if it isn't. While **Start watching** runs and you are in the game, they also say whether Windows really turned Game Mode on: `ON` with the time it was last seen, or `NOT ON` after the game was in front for 10 seconds without it. Windows turns Game Mode on only while the game is the window in front, so **Scan once** can't see that part. It also works for games whose DLL list anti-cheat hides.
- **Fault Tolerant Heap (FTH) & Process runtime checks:** if Windows has Fault Tolerant Heap active on the scanned game after past crashes, Live DLL Hooks shows an `[FTH ACTIVE]` warning with a one-click **[Clear FTH]** link right under `[GAME MODE]`. It also runs read-only runtime health checks that work even on anti-cheat protected games: flags Windows Efficiency Mode (`EcoQoS`) or low process priority (`[PROCESS THROTTLED]`), shows live system timer resolution and priority (`[PROCESS]`), and flags stale `AppCompatFlags\Layers` compatibility overrides on the `.exe` (`[COMPAT FLAGS]`, such as disabled Fullscreen Optimizations or old Windows compatibility shims).
- **Mods recognised:** ReShade, ReLimiter, OptiScaler, DXVK, ASI Loader (with its plugin count), Luma and more. These are shown for information only and never blocked.
- **Other Third-Party DLLs:** flags DLLs from outside the program's own folder and Windows that aren't signed by Microsoft or the program's publisher, such as antivirus or recording tools.
- **Network add-ons:** Bonjour's name lookup add-on, and other programs' network add-ons (Winsock providers), which Windows loads into every program that uses the network, get groups of their own that say what they are. **Block Bonjour** can keep Bonjour's out; ZeroHook never blocks the others, because a program can lose its network when one can't load.
- **Anti-cheat aware:** games protected by Easy Anti-Cheat, BattlEye, Vanguard and similar usually hide their DLL list. ZeroHook detects this and tells you, instead of showing an error.
- **Defender Exclude** adds the selected game's folder or executable to Windows Defender's exclusions (see below). For a program that isn't one of your detected games it shows a warning and starts with nothing ticked.

### FPS & Latency Check
Read-only: ZeroHook only measures here and changes no settings. Up to version 1.4.3 it was called DPC & Latency Check.

- **The check:** runs a 15, 30, 60 (default) or 120 second idle check (after a 3-second hands-off countdown) using Windows' built-in kernel tracer (`wpr` / `logman`, no third-party driver) to measure active Windows system timer resolution, timer wake-up jitter (`1.25 ms` high-resolution probe, immune to `0.500 ms` custom timer resolution aliasing, opting its probe thread out of Windows 11 background Power Throttling / `EcoQoS` with a brief warm-up so in-game checks stay accurate on hybrid CPUs, and recording timestamps for the worst `> 500 us` wake-up stalls), per-CPU interrupt and DPC balance (with the CPUs your devices are pinned to and those that do your wired network adapter's receive work, RSS; when one CPU does most of the work, a note says whether it was for the graphics card and points to **Interrupt Affinity**), and per-driver DPC/ISR execution times against Microsoft's guidelines (`100 us` DPC, `25 us` ISR, with `>250us` and `>500us` spike counts, preserving lower-ranked drivers spiking `>= 250 us` beyond the top 10, and flagging nested hardware ISR preemption on long DPC spikes so inclusive vs exclusive DPC time is clear), recording your CPU, motherboard/BIOS (with its date), RAM, the network adapter you're online with (Wi-Fi or Ethernet, with its driver's version and date), Windows build, active power plan (with Windows' Power mode on Balanced, plus battery status when unplugged and active VBS / Memory integrity (HVCI) state when on) and GPU driver version in the report header (no serials or PC/user names) and appending a built-in offline **Plain-English Summary** naming any drivers spiking `>= 250 us` (matching the top summary cards), read-only notes for laptop battery power (**On battery**), timer stalls that coincided with a driver spike (**Timer match**), dropped ETW events/buffers (**Trace drops**), extreme `> 1.0 s` freezes (**Long freeze**), majority ISR-preempted DPC spikes (**Nested ISR**), lost saved interrupt pins (**Saved pin**, when a driver update resets a kept Interrupt Affinity layout), forced sub-1 ms idle timer resolution (naming the programs that hold it from Windows' own energy report, `powercfg /energy`, which then runs for 5 seconds after the measurement; otherwise running tools such as ISLC / SetTimerResolution / TimerTool), `GlobalTimerResolutionRequests = 1` and forced HPET clocks, a **Hidden cause** note when repeated timer stalls are longer than any single driver spike in the trace (confirming non-correlation with top driver spikes and tailoring advice to whether VBS / Memory integrity is active on your PC, pointing at BIOS / firmware interrupts, a hypervisor, or hardware-monitor and RGB apps polling the motherboard, instead of blaming a driver), and actionable fixes/tweaks. If a game is open when the check starts or ends (from your detected store libraries, Windows' Game Mode list, or whichever game window is in front when you press the hotkey), the status line says so while the check runs, the report names the game instead of calling the run idle, and the baseline comparison notes when only one of the two runs had a game open (Interrupt Affinity's **Verify Now** then doesn't judge the two runs against each other). If the kernel trace can't start, the report says that the per-driver tables are missing and to close other tracing or profiling tools or restart Windows before running the check again. When Windows' boot-time kernel logger (GlobalLogger) is switched on and keeps the NT Kernel Logger busy, so the check has to trace through `wpr`, the summary says so and names the Windows tweak that switches it off. When a device on the motherboard or its cards has no working driver, or an AMD PC lacks AMD Chipset Software and the drivers it brings, the summary ends with a note pointing to PC Health Check's **Device drivers** card. Click **Save as baseline** before a GPU driver update or interrupt change (saved to `dpc-baseline.json`) so later runs automatically append a **Comparison vs Saved Baseline** table showing timer jitter, GPU (`nvlddmkm.sys` / `amdkmdag.sys` / `atikmdag.sys` / `igdkmd*.sys`), `dxgkrnl.sys` and USB controller (`usbxhci.sys` & legacy vendor USB 3.0) deltas (note: an idle check compares kernel driver latency, not in-game FPS; for those, run the check with the game open, see the next point). Set **Runs** to 3 or 5 to run the check that many times in a row, each with its own trace and countdown: the report then starts with a table of every run (timer 99% / 99.9% / worst, delays over `500 us`, the longest driver spike and its driver, the busiest CPU by DPC and interrupt time) with their **Average** and **Range** (lowest to highest), marks a run as *unusual* when its worst timer delay or longest driver spike is more than double the other runs' and marks a run that had a game open, builds the usual sections from all runs, and judges the summary on the averages while still naming any run that crossed a red line on its own. Saving such a check as your baseline keeps all its runs: when both checks have several runs, the comparison calls the timer's and the drivers' figures better or worse only when the new average falls outside the baseline's range (for a game's FPS, lows and stutters see *Real or chance* below), and it notes when the two checks ran a different number of times. The screen stays on and the PC awake while any check runs, and during a check you started **Start check** turns into **Stop** (cleanly cancelling the kernel trace and temp files; stopping several runs keeps the ones that have finished). A falling beep tells you when it has ended. **Auto-Optimize (Guided)** and Interrupt Affinity's **Verify Now** always run the check once. The ready screen also shows a latency color key (with **Live Interrupts & DPCs** in the top toolbar), and results open in a visual **Overview** (**Plain-English Summary** right at the top, baseline comparison table with a GPU driver change badge when versions differ, color-coded driver DPC/ISR latency bars with plain-English fix tips and each driver's load in % of one CPU in hover tooltips (a driver ZeroHook has no words for is named in the words of its own file), timer and spikes cards, and collapsible per-CPU load with a 1-click **Open Interrupt Affinity** shortcut on interrupt imbalance warnings), with a 1-click **Full text report** toggle showing the exact plain-text report. Includes **Share** (the whole check on one picture), **Copy report** (ready to paste into any AI for a deeper breakdown), **Save report (.txt)**, **Clear**, and **Clear baseline** buttons. **Past checks** keeps the checks you finish, on your PC only (the newest 100, plus every one you gave a note), with live search (`Ctrl+F`) by game, date or note: open one to see its whole report again next to your baseline, make it your baseline, or click **Compare** on two of them.
- **Compare two checks:** click **Compare** on two of your **Past checks**. The tab then shows the later one against the earlier one, with the comparison at the top and the earlier frame times as a grey line in the graph. **End comparison** goes back to your baseline.
- **Share:** puts the whole check on one picture (2560x1440) and copies it, so you can paste it into Discord right away; you can also save it as a PNG. It names the game, the drivers and, if you want, your PC's parts (a power plan that isn't Windows' or ZeroHook's only shows as custom). With two past checks side by side, your notes on them are on it too. It never names your Windows account, your PC or other programs.
- **Frame times in your game:** open a game (from your store libraries or Windows' Game Mode list under **More > Game Mode list**), click **Start check**, switch back to the game (you get 10 seconds) and play — or press **Ctrl+Shift+F10** inside any game (including standalone or custom games not on any list; the hotkey detects whichever game window is in front while skipping browsers, launchers and system tools): a rising beep tells you when it starts to record, and a falling one when it has ended. Next to the driver results, the report then shows the game's average FPS, 1% and 0.1% lows and stutters, worked out the same way as in CapFrameX, so you can compare the numbers with a CapFrameX capture, and the row of cards at the top gets a fourth one with the average FPS and stutters. It also shows:
  - **What was behind each stutter:** the check also records which programs ran, what was read from the disks and, in DirectX 12 games, which shaders were compiled. Every stutter then gets the cause that fits best: shaders being compiled, the game loading from the disk, another program (by name), a driver (such as *2.10 ms ACPI.sys DPC on CPU 0*), the graphics card or the game itself, or *Unknown* when nothing fits. That is what fits, not proof, so run the check a second time before you blame a driver or a program. Windows doesn't report the shaders of DirectX 11 and Vulkan games, and the report says so.
  - **Graphics driver spikes:** your graphics driver works longer while it draws a game. If no frame stuttered, its spikes under `2 ms` are blue instead of amber and need no fix. If there were stutters, it stays on the list.
  - **What set the pace:** the CPU, the graphics card, an FPS cap or VSync, and what helps in that case.
  - **How Windows showed the frames:** the present mode (such as *Hardware: Independent Flip*, or *Composed: Flip*, which adds latency), VSync and whether tearing is allowed.
  - **Frame-time graph:** frame times, the CPU's and the graphics card's time, PC latency, compiled shaders and driver spikes on one time axis. The 12 longest stutters have a number, and the list under the graph says how long each one took and what was behind it. **Open large** shows it in a window of its own: turn the mouse wheel to zoom, down to a bar for every frame, drag to move, and use Page Up and Page Down to go from stutter to stutter. **Save as picture** saves what you see, and **Export for CapFrameX** saves the frame times as a CSV file that CapFrameX opens.
  - **Charts:** a horizontal **FPS breakdown** bar chart (`P95`, `Average`, `P1`, `1% low`, `P0.1`, `0.1% low`, plus `Rendered` with Frame Generation) with an **FPS / ms** toggle right on the card (also included in **Share**), the time lost by cause, your last checks of the same game (click a point to open that check), the time spent at each frame rate, where the PC latency went and, with a baseline, this check next to it.
  - **PC latency:** roughly the time from your click reaching the PC to the frame going to the screen, averaged over the check, and how much of it went to the game, the graphics card and the way to the screen. The game has to report it, so you only see it in games with NVIDIA Reflex. It is measured with NVIDIA's test clicks, which land at random moments within a frame, and the graph leaves out the ups and downs that only come from that. Reading it doesn't cost FPS you would notice: 0.1% in a CPU-limited test on my PC.
  - **Hotkey:** **Ctrl+Shift+F10** starts a check without leaving the game, as long as ZeroHook is open (minimized is fine), and also detects standalone or custom games in front even if they aren't in a store library or on Windows' Game Mode list. Press it again to end the check early: after 10 seconds you still get its report. While a part of Interrupt Affinity's test in your game waits for you, the keys start that part instead (for up to an hour). A low beep means that nothing was measured, or that a check can't start right now. **Hotkey** next to **Start check** changes the keys, switches between **Instant** (default) and a **3-second** start delay (plays a short confirm tick right away so you can put your hands back on your mouse and keyboard, then plays the rising beep when recording begins), or switches the hotkey off. A few games keep every key to themselves; use **Start check** there.
  - **How it works:** next to **Hotkey**, opens a read-only plain-English and technical breakdown of how the check captures frame times, kernel traces, stutter causes and comparisons.
  - **Before and after:** **Save as baseline** keeps an in-game baseline of its own. Change one thing, check again in the same scene, and the report compares FPS, lows, stutters and PC latency. The **FPS cost** window then shows the difference you measured yourself above its typical figures.
  - **Real or chance:** with at least two runs on each side (set **Runs** to 3 or 5), the comparison also says which differences are real and which ones chance alone can explain. A real one also has to be larger than what restarting a game changes by itself: 2% of the average FPS, 5% of the 1% low and of PC latency, 10% of the 0.1% low and of the stutters. In **Past checks**, **Several on each side** puts more than one check of a game on the **Before** and the **After** side.
  - **What it costs:** with a test program that keeps every core of my CPU busy, a check cost 1% of the FPS at most. The 1% and 0.1% lows showed no difference that chance can't explain. Every report has a line with the CPU time the check used and the data it wrote (into a temporary file, 2 GB at most, which is deleted afterwards).

  The frame times come from Intel's free [PresentMon](https://github.com/GameTechDev/PresentMon), which reads them from Windows' own events; nothing is loaded into the game. ZeroHook doesn't include PresentMon: it uses the copy that came with Intel's PresentMon or CapFrameX, if it's version 2.4.1 or newer. Older ones can get the times on the screen wrong with frame generation on RTX 50 cards. If you have no such copy, your first check with a game open asks whether ZeroHook should download one from Intel's GitHub page (about 1 MB); **Get PresentMon** on the check's **Overview** does it at any time. ZeroHook checks its SHA-256 and Intel's signature before using it. Nothing gets installed: no service and no driver. It runs only during a check or a power plan comparison. While a check records, ZeroHook reads no sensors (temperatures, clocks, fan speeds) and asks PresentMon for none — keeping it lighter than CapFrameX's default setup.

  <details>
  <summary>Under the hood: how FPS &amp; Latency Check works (Present vs. Display, Flip Metering, overhead &amp; math)</summary>

  - **Present vs. Display timing:** PresentMon records both present time (`MsBetweenPresents`) and display time (`MsBetweenDisplayChange` / `MsUntilDisplayed`). With Frame Generation **off**, FPS, lows, percentiles and the graph use present times (`MsBetweenPresents`), matching CapFrameX's default. With Frame Generation **on**, ZeroHook detects it automatically from alternating sub-2 ms present gaps and switches to display times (`MsBetweenDisplayChange`) so generated frames count with their true on-screen pacing (and shows **Rendered** FPS alongside).
  - **NVIDIA Hardware Flip Metering:** PresentMon `>= 2.4.1` reads NVIDIA driver flip-metering data and adds it to each frame's display time — the same mechanism used by CapFrameX and NVIDIA FrameView (which is why ZeroHook requires 2.4.1+ for accurate RTX 50 / DLSS MFG pacing).
  - **Lightweight by default:** ZeroHook polls zero hardware sensors (temps, clocks, power, fans) during capture, injects zero DLLs into games and installs zero kernel drivers (`<= 1%` measured FPS cost in a full-core CPU-bound test on my PC).
  - **Percentiles, lows & stutters:** `1% low` and `0.1% low` are the averages of the slowest 1% / 0.1% of frames (`1000 / mean(slowest frames)` using MathNet R-8 cutoffs, matching CapFrameX's `1% / 0.1% Low Average`). `P95`, `P1` and `P0.1` in the FPS breakdown chart are single-frame percentiles (`1000 / Quantile(frameMs, 0.05 / 0.99 / 0.999)`). Stutters are rendered frames exceeding `2.5x` the moving average (window `round(sqrt(meanFrameMs) * 10)` frames).
  - **Kernel trace & stutter causes:** Uses Windows' built-in `logman` (`wpr` fallback) recording `dpc,isr,img` idle, plus `process,thread,cswitch,hf,disk` and a D3D12 shader-compile ETW trace (`ZhShaderTrace`) in-game, aligned on QPC (`Stopwatch.Frequency`), with nested-ISR subtraction on long DPC spikes. A stutter cause counts when it explains `>= 30%` of the frame's extra time and `>= 2x` its usual share outside stutters.
  - **Real or chance:** Two-sided Welch's t-test at 95% confidence (`>= 2` runs per side) plus minimum game-restart variance floors (`2%` average FPS, `5%` 1% low / PC latency, `10%` 0.1% low / stutters).

  </details>

### Defender Exclusions
Adds your games to Windows Defender's exclusions, so Defender doesn't scan game files and shader caches while you play, which can cause stutter.

- **Detected games and libraries:** your game libraries and installed games load automatically the first time you open the tab, with live search boxes (`Ctrl+F` focuses the active pane's search box or toggles between detected games and active exclusions, with inline `×` clear) and store/exclusion filters. Exclude a whole game library (a Steam library's `steamapps\common`, for example), a single game's folder, or a game's executables, picked from a list of the `.exe` files in its folder (non-game helper EXEs such as crash reporters, uninstallers, updaters and redistributables are skipped automatically). **Exclude Game Executables** lists every game with its most likely `.exe` (a launcher only when the game's folder has nothing else), with live search (`Ctrl+F` and `Esc` clear), for you to tick the ones to exclude.
- **Folder and executables at once:** **Also exclude the .exe file itself** (on by default) also adds a file exclusion for an excluded process `.exe` whenever its folder isn't excluded, and **Excluding a folder also excludes its game executables** is on by default, so **+ Exclude Folder** on a library, **Exclude All Libraries** and **+ Folder** on a game also exclude every `.exe` of each detected game in that folder, the files the game's **Executables** window lists. While it is ticked, removing a folder's exclusion also removes the `.exe` exclusions ZeroHook added for the games in that folder. Untick it to exclude only folders; **+ Add Folder** always adds only the folder.
- **Control Flow Guard (CFG) per game:** **CFG off per game** in the INSTALLED GAMES heading lists your games with their `.exe` and whether CFG is on for it, and turns CFG off for the games you tick, from each game's next start (no restart needed); unticking a game turns it back on. It writes the same exact-file entry as Windows Security > App & browser control > Exploit protection > Program settings, so the game shows up there too, and it leaves a program alone when something else has put its own Image File Execution Options settings on it. **Excluding a game executable also turns Control Flow Guard (CFG) off for it** (off by default) does it for every game `.exe` you exclude on the tab, and removing that exclusion turns CFG back on. Riot Vanguard games keep CFG on (they won't start without it, error VAN 9002), launchers and anti-cheat programs are skipped, and other anti-cheats might not like it either: if a game misbehaves, turn CFG back on for it. What ZeroHook changed is noted in `HKLM\SOFTWARE\ZeroHook\CfgPrograms`, **Restore Everything** turns it all back on, and PC Health Check's CFG card, the **CFG & Core isolation** window and Save Report count the games.
- **Running games:** **+ Pick Running Game** lists the detected games that are running now, under their names in your game library.
- **Anything else:** **+ Add Folder** and **+ Add Executable (.exe)** cover games ZeroHook didn't detect.
- **Folder or executable:** a folder exclusion skips every file in that folder. An executable (process) exclusion skips the files that game opens while it runs, wherever they are. Excluding both covers the most, and the tab says so at the top: with the folder excluded, the executable adds what the game opens outside it, such as shader caches and DLSS files the NVIDIA driver keeps elsewhere. The Executables window says so too when a game's folder is already excluded.
- **Every exclusion Windows Defender has** is listed, with a **Remove** button, and **Remove Selected** (searchable with `Ctrl+F`, just like **CFG off per game**) removes the ones you tick. The ones added through ZeroHook get a **ZeroHook** badge, **Clean up uninstalled** removes ZeroHook exclusions whose folders or `.exe` files no longer exist on disk, and **Remove ZeroHook Exclusions** removes all ZeroHook-added ones. A bar in the tab's message bar shows how far it has got when many exclusions are added or removed at once. Tick **Restore Everything also removes the exclusions ZeroHook added** if Restore Everything should remove them too.
- **Nothing is excluded by itself:** every exclusion needs your click. Whole drives, Windows folders and broad folders such as Program Files, Downloads or your user folder can't be excluded.
- **Know the cost:** Defender doesn't check files in an excluded folder, so a virus there isn't caught. That includes mods and anything else you download into it. For security, only exclude games you trust and play now, and remove a game's exclusion when you stop playing it. The tab says so at the top.

### Interrupt Affinity
An optional, beginner-friendly, 100%-reversible tab for moving your GPU and mouse/controller USB interrupts off Windows' busy Core 0 onto your quietest Performance cores (strictly GPU, USB host controllers, Network and Audio only — NVMe/Storage and PCIe/system bridges stay locked out). It helps most in [CPU-bound games](#cpu-bound-vs-gpu-bound-games), where the CPU sets your FPS: there an interrupt that holds up a game thread costs frame time, and moving it to a quiet core shows in your 1% and 0.1% lows, most of all with 2,000–8,000 Hz mice. When the graphics card is the limit, expect little or no difference.

- **Recommended layout + live Core Ranking Chart:** shows your **Recommended** targets (GPU + dedicated mouse/controller USB) on the left (with other USB hubs, Network and Audio behind a Show/Hide button, auto-expanded whenever anything in it is backed up, pinned or edited) alongside a live **CPU Core Scheduler Ranking** bar chart panel right beside them (with 1-click Hide/Show and matching Amber / Blue / Green core colors). USB controller cards also show an info-only **CPU-direct** or **Chipset** pill (read from the motherboard's PCIe tree; hidden when unknown, never warns on normal Intel/AMD chipset ports).
- **How it works & Core Chart:** full supported hardware breakdown (NVIDIA, AMD & Intel GPUs, wired/2.4 GHz mice & controllers, CPUs and older motherboards), safety lockouts, Safe Mode recovery and beginner FAQ.
- **Which CPU does which device's work:** a read-only picture in the right column beneath the Core Ranking chart (or under the device cards when the chart is hidden), with your pinned devices, your network adapter's receive work and everything else on the left, your CPU's cores on the right, and lines that show where each one's interrupts go. The fuller a CPU's bar, the more of its time drivers took, updated every 2 seconds while ZeroHook is in front.
- **Live Interrupts:** a read-only window (opened from the **Live Interrupts & DPCs** card under the Core Ranking chart, from the toolbar when the chart is hidden, or from the **Live Interrupts & DPCs** button on the **FPS & Latency Check** tab) that shows how many interrupts and DPCs each CPU handles, updated every second, with the CPUs your devices are pinned to in green (an Apply takes effect after a restart), CPU 0 in amber, and the other CPUs where Windows does your wired network adapter's receive work (RSS) in violet. Switch **Bars** between **Interrupts/s** and **DPCs/s** (**DPCs/s** filters out cross-core wake-up noise from high-Hz mice so pinned USB, GPU and Network RSS cores stand out more clearly). Move your mouse in circles and the CPU that handles its USB controller rises (a 1000 Hz mouse adds up to about 1,000 a second); start a game and the graphics card's CPU rises. Windows counts interrupts per CPU, not per device, so other devices and timers add to every bar. **Pause** freezes the bars.
- **Network RSS card (optional):** below the GPU and mouse/controller USB cards, it shows which CPUs Windows uses for your wired network adapter's receive work (RSS — its `ndis.sys` / `tcpip.sys` DPCs, which start at CPU 0 by default), with its receive queues, link speed and RSS profile, and warns when they include CPU 0, one of Windows' preferred cores or a pinned device's core. Only then does it offer **Move**: on standard links (`< 5 Gbps`), two quiet neighbouring cores with 2 receive queues (or the nearest the driver allows); on `>= 5 Gbps` links, four quiet neighbouring cores with 4 receive queues when your CPU has 4 free contiguous P-cores (preserving multi-stream headroom), falling back to 2 cores with a clear heads-up note on 5 Gbps links and refusing a 4-to-2 queue drop on `>= 10 Gbps` links (physical cores only; never CPU 0, a preferred core, a pinned device's core or the Safe Layout's picks; P-cores only on hybrid CPUs, and the V-Cache CCD only on CPUs with one). Before the first change ZeroHook saves the adapter's RSS values once (`network-rss-backup.json`), and the change takes effect after a restart. **Restart adapter now** applies it at once but drops the connection for a few seconds, so don't click it during a match, call or stream. After a restart the card checks that the driver took the change, and at each launch that a driver update, a network reset or a CPU change hasn't undone it: it tells you and offers **Restore original RSS**, and never writes the values again by itself. **Restore original RSS** (or **Restore All Defaults**) writes the saved values back and deletes the ones the change added. One wired PCIe Ethernet adapter only: Wi-Fi, USB adapters, Hyper-V virtual switches and teams, RSS turned off or on one queue, the Balanced RSS profile, a network adapter pinned on this tab, CPUs with fewer than 8 cores or more than 64 threads, and CPUs with two CCDs of the same size are left as they are. Auto-Run, Block, Safe Layout and Auto-Optimize never change it. With a VPN, the VPN's own work isn't moved.
- **Auto-Optimize (Guided):** skips virtual machines, warns on active AC Core Parking or laptops, asks whether you want to test the new layout in your game (recommended) or on the desktop, measures first, applies a topology- and Windows scheduler-aware Safe Layout picking the lowest-contention physical P-cores off Core 0 — capped at **max 2 already-MSI-enabled devices** (1 GPU, the discrete one when there is one, + 1 top dedicated mouse USB controller, or dedicated game controller USB fallback; the registry flag and the hardware's own report must both say MSI, and it never auto-flips legacy Line IRQ to MSI) — then detects your restart and measures again, with a Before vs After verdict and 1-click **Keep** or **Revert to Original Defaults**. A mouse or game controller on a USB controller shared with audio, a camera or a drive is left on OS Default, since pinning that controller, to one core or several, can cause stutter or dropouts there (Auto-Optimize still isolates your GPU). Where its card would be, the tab names the exact sharing device(s) with a **Show controller** button: on 1-controller boards it reassures you that keeping it on OS Default is normal, and on multi-controller boards it points to an unused or keyboard-only USB controller (noting **CPU-direct** ports) with a live **Find a clean port** helper that watches for 60 seconds as you try another port and refreshes automatically once it lands on a dedicated controller.
- **Test in your game:** you stand still at one spot in your game for about 3 minutes while ZeroHook records 4 runs of 30 seconds, save the new layout, restart your PC, and do the same again at the same spot. Then you see for the average FPS, the 1% and 0.1% lows, the stutters and PC latency which differences are real, and which ones chance or the restart itself can explain, with every run as a dot, and you keep the layout or revert it. If your graphics card had clearly more or less to do for each frame in part 2, the two parts didn't show the same scene or settings: then ZeroHook says so instead of judging the layout. ZeroHook remembers where you are across the restart, reminds you when you open it again, and shows the next step at the top of the tab. Many PCs show no difference, and that's a result too. The test on the desktop (**Verify Now (60s)** after the restart) is quicker: it shows whether the new layout makes your drivers slower, but not whether a game gains anything.
- **Preview, guardrails & safe restore:** toggleable **Preview Safe Layout** / **Clear Preview**, live topology/SMT/E-core/CCD1/preferred-core/shared-USB/RSS/Core Parking safety guardrails, opt-in **Reapply after driver updates (via Auto-Run)** (off by default, stored in admin-locked `%ProgramData%\ZeroHook\InterruptAutoReapply.json`; it reapplies only a layout you clicked **Keep** on after a restart, and only on a device that got a different driver since (a new version or a reinstall) — if a device differs without a driver update, runs an older driver, or Windows was rolled back with System Restore, Auto-Run writes nothing, turns the option off and says why in the tab; skipped in Safe Mode or if your CPU changes (the tab then says so), and permanently disabled if you import `Restore-Interrupt-Defaults.reg` in Safe Mode or click **Restore All Defaults**), and if a kept layout's pin or MSI setting is no longer in place on a present device (for example after a GPU driver update), both the Interrupt Affinity tab banner and the FPS & Latency Check report warn you so you can re-apply it or turn automatic reapply on; atomic apply + exact pre-ZeroHook backup (`backup-manifest.json`, `interrupt-state.json`, Safe Mode `Restore-Interrupt-Defaults.reg`), per-device **Undo** / **Reset** and 1-click **Restore All Defaults** (it also puts back the Network RSS card's change; kept separate from main **Restore Everything**; reboot-only apply, never hot-restarts GPU or mouse live).
- **Safety nets:** before your first Apply, ZeroHook makes a System Restore point (usually 10–30 seconds) when System Protection is already on — it never turns System Protection on, and Windows makes at most one such point a day, so an earlier one from the same day is kept instead; if Windows can't make it or hasn't finished it after 3 minutes, ZeroHook asks before saving without it, and when System Protection is off the Apply dialog says so. MSI Mode can't be switched on for a USB controller with a keyboard or a drive connected (a mouse's keyboard interface counts, and so do USB DVD and floppy drives), because if that controller stopped working with MSI, they would stop too; ZeroHook also won't do it when it can't read what's connected. It only sees what's connected right now, so connect everything you use first (a KVM switch set to this PC, a Bluetooth keyboard turned on). MSI Mode can't be switched off on MSI/MSI-X-only hardware or on a device whose interrupt types Windows doesn't report, since a device that needs MSI stops working without it. **Turning SMT off or changing your CPU? Click Restore All Defaults first.** If you forget, ZeroHook puts back every device whose pinned CPUs are all gone, at your next sign-in (Auto-Run) or when you open ZeroHook, and tells you. Devices that already had an interrupt pin before ZeroHook (set by another tweaking tool) show a **Pinned outside ZeroHook** badge; when you click **Reset**, **Revert**, or **Restore All Defaults** on them, ZeroHook warns that your pre-ZeroHook backup holds that pin and gives you a checkbox to reset them to Windows OS Default instead (clearing the old pin and backup). On a PC with more than 64 threads, the tab says it only covers Windows processor group 0.

### PC Diagnostics
Strictly read-only hardware and Windows checks in one tab — ZeroHook changes nothing here.

- **PC Health Check:** checks 20 common gaming PC misconfigurations at a glance (plus automatic cards on dual-CCD Ryzen 9 X3D CPUs and on desktop PCs that use a graphics card and the CPU's built-in graphics at once) — RAM speed (XMP/EXPO) and channel layout, each monitor's current refresh rate against its maximum and EDID preferred Hz, Resizable BAR (ReBAR / SAM; a graphics card that can't use it, older than NVIDIA RTX 30 or AMD RX 5000, gets a plain note instead of a warning), Hardware Accelerated GPU Scheduling (HAGS), **GPU PCIe link width & generation** (warns if running below full hardware lane width, e.g. `x8` / `x4`, while noting idle speed downclocking is normal), **NVMe PCIe link width & generation** (resolves each NVMe SSD model and flags `x2`/`x1` lane drops or slower M.2 slots), **monitor connection** (on those desktop PCs: whether each monitor is plugged into the graphics card or into the motherboard, where every frame from the graphics card has to be copied over first, which costs FPS and adds delay), Windowed games optimizations plus live NVIDIA G-SYNC / G-SYNC Compatible (`nvapi64.dll`), AMD FreeSync (`amdadlx64.dll`) and Windows VRR status, Windows Game Mode, **Dual-CCD Ryzen X3D core parking** (on 7900X3D/7950X3D/9900X3D/9950X3D/7945HX3D: verifies `amd3dvcacheSvc`, AMD PPM driver, Balanced power plan, AC core parking policy `CPMINCORES1`, Game Mode, and Xbox Game Bar with its list of games: AMD's driver learns from them that a game runs), **your power plan's settings that count for games** (a capped clock, boost off, a slow clock check, core parking, a CPU that may not sleep, Windows' power mode and energy saver), desktop AC USB Selective Suspend, USB 3 Link Power Management, PCIe ASPM (not with an Intel Arc card, which needs it) and Windows Fast Startup, Wi-Fi power saving while plugged in (shown only while Wi-Fi is connected), **mouse & controller USB** (how each mouse and game controller is plugged in: straight in, through a USB hub, on a USB controller shared with a webcam, capture card, drive or audio device, on an older USB 1.1/2.0 controller, or over Bluetooth; only Bluetooth is flagged, as the slowest link, when it's the only way a mouse or controller is connected) and whether Windows' mouse acceleration is on, **audio output** (the default playback device: how it's connected, its format, and whether the sound effects that came with its driver are on; Bluetooth is flagged because it usually plays 0.1 to 0.3 seconds behind the game, and a virtual audio device from a mixer, equalizer or streaming app gets a blue note), Core isolation (VBS / Memory integrity), **Control Flow Guard (CFG)** (on for the whole system is a blue note like Core isolation; green when kept on globally with specific programs off, counting them; off for the whole system outside ZeroHook is flagged because Riot Vanguard won't start then, error VAN 9002), Fault Tolerant Heap (FTH), Windows Error Reporting (WerSvc), Windows page file size/peak usage, Drive health (SMART) via native Windows Storage WMI, with a note when one of the graphics driver bugs shows that write many gigabytes a day for nothing, **shader cache** (NVIDIA's or AMD's own one turned off or nearly full, how big they and Windows' DirectX Shader Cache are, and too little room on the Windows drive), **Windows Search** (how big its index is, which folder fills it and how to take that one out, and whether a policy has it index at full speed while you play; the folder's name shows only in the window), and **device drivers** (devices on the motherboard and its cards with no driver or a failing one, the yellow marks in Device Manager, with where their drivers come from; on AMD PCs also whether AMD Chipset Software or the drivers it brings are installed) — with clickable status filter chips (`All`, `Worth checking`, `Info`, `Good`) and a **Copy summary** button.
- **MSI Mode & Interrupts:** read-only overview displaying your live **CPU topology** (physical cores, SMT siblings, Intel P/E cores, AMD CCD L3 cache groups), PCI GPU, USB host, network, audio and storage controllers with **MSI vs MSI-X vector counts** vs legacy shared line IRQs and CPU interrupt affinity, active plugged-in **mice, keyboards, USB/2.4 GHz game controllers, USB audio, cameras, capture devices, USB network adapters and USB drives** traced up to their exact PCI USB controller (with info-only **CPU-direct** / **Chipset** path pills when detected, and flagging when a mouse shares a controller with high-bandwidth hardware so you can move it to a dedicated port even without registry edits), plain-English **How serious is this?** and **How to fix:** explanations inside the yellow `WORTH CHECKING` banner, a **Copy summary** button, and a 1-click **Open Interrupt Affinity ->** shortcut.
- **Disk Writes** (button at the top of the tab)**:** shows which programs write the most to your drives, since they started and in the last minute, and what that makes in an hour and a day. Every drive has a card: how much of its rated life is left, how much was written to it in its life and since Windows started, and its temperature (NVMe drives tell all of this; most SATA and USB drives don't say how worn they are). The figures come from the counters Windows keeps for every program and are what really reached the drives, not what a program wrote to files in memory. It warns you about programs that write far more than they should: the bugs of autumn 2026 in NVIDIA's drivers 621.14 and 621.24, AMD's 26.10.1 and 26.10.2 and the NVIDIA App 11.0.9, which write many gigabytes a day for nothing, and any other program that keeps writing at a rate of 20 GB a day or more. PC Health Check's **Drive health** card tells you too when one of those drivers writes far too much. For scale: an SSD with 1 TB is usually rated for 200 to 600 TB of writes, so 30 GB a day is nothing to worry about. **Copy** copies it all as text, and nothing is measured while the window is closed.

### Windows Errors
A dedicated tab (loaded on first click) showing crashes, freezes, graphics driver resets, blue screens, bad shutdowns, hardware errors (also the ones the hardware corrected by itself), low memory, drive errors (bad blocks, retried reads, file system damage), CPU slowdowns from power or heat limits, and Windows services that crashed or stopped with an error, recorded by Windows and explained in plain words.

- Repeats of the same problem are grouped with a compact `Nx` count pill, color-coded by role (crimson for crashes, blue screens, disk and hardware errors; sky blue for GPU resets/errors; amber for freezes, low memory and CPU throttling; neutral for service errors), with **Show more** pagination when more than 30 groups match.
- Each crash shows how long the program had been running, so a crash at launch is easy to tell apart from one after hours of play.
- **Blue screens** name their stop code and show what Windows' crash file says: the program Windows was working for and the drivers in the crash, each driver from another company with its maker, since one of them is often the cause. ZeroHook reads only those names, codes and times from the file. **Copy crash file to Desktop** puts the file on your Desktop for whoever is helping you, as Windows keeps crash files in a folder only admins can open; a crash file holds part of what was in memory, so only send it to someone you trust. Without a crash file, the card says why when a setting is behind it (crash files turned off, no page file, or only the one big `MEMORY.DMP`) and how to get one next time. A note shows when Intel XTU, ThrottleStop or HYDRA runs on the PC: an unstable undervolt or overclock is a common cause.
- **Corrected hardware errors (HW CORRECTED):** the hardware errors Windows logs as warnings because the hardware found and fixed them by itself (WHEA-Logger): a PCIe link that had to send data again, a CPU core's cache, memory ECC. Nothing was lost, but regular ones mean a part isn't fully stable, and a steady stream can cause small stutters. Each card names the part from the event's own fields (the graphics card, NVMe SSD, network card or other device on that PCIe link, found from its bus location; the CPU core by its APIC ID, with a count per core; the memory module) and says what usually causes it there: a riser cable, a card that isn't fully seated or a PCIe generation the link can't hold, a Curve Optimizer value or FCLK on Ryzen, an overclock, undervolt or XMP/EXPO profile, and the BIOS update for 13th and 14th gen Core desktop CPUs. Repeats are grouped per part, and when Windows logged more than the newest 300 that ZeroHook reads, the card says the real count is higher.
- Click a type (crashes, freezes ...) to show only that type, or use the search box (`Ctrl+F` with inline `×` clear) to filter by app, game, DLL or error code.
- **Hide this app** for programs you don't care about; **NEW** marks problems since you last looked. **Show details** opens raw technical fields in a recessed code well, **Copy** confirms with `Copied!`, and **Open Event Viewer** opens Windows Event Viewer directly.
- **Mod logs:** when a modded game crashes or freezes, ZeroHook reads the **ReLimiter**, **UE4SS** and **ReShade** logs in the game's folder (Xbox app / Game Pass games included) and shows the warnings and errors from the session that crashed, the mods and add-ons that were loaded, and the crash dump UE4SS saved, if any, separated cleanly inside the card.
- **Snipping Tool:** its crashes and freezes are explained.
- **Explorer crashes in the taskbar:** when Explorer crashes in a Windows file that draws the taskbar (such as `Windows.UI.Xaml.dll`), the card names the program that changes the taskbar from inside Explorer, if there is one (TranslucentTB, Windhawk, ExplorerPatcher, StartAllBack, StartIsBack, Start11, Start10 or Open-Shell), and says what to try. ZeroHook looks at what Explorer has loaded now, not at the time of the crash, so a program you removed since then isn't named.
- **Steam's crash reporter:** Steam loads `crashhandler64.dll` into its games to write crashes down, so Windows often names it as the crashed file. The card says so, and that the cause is usually the game itself or something loaded into it.
- **NVIDIA's RTX Dynamic Vibrance plugin:** a crash in it, in the copy NVIDIA's driver downloads or in a game's own `sl.deepdvc.dll`, is named and points to the **Block: RTX Dynamic Vibrance** option.
- **The NVIDIA driver's own DLSS:** a crash in `160_E658700.bin`, the copy of DLSS the NVIDIA driver downloads to `ProgramData\NVIDIA\NGX\models`, is named. Games run it in place of their own DLSS, mostly when the NVIDIA app's DLSS override is on for them; turning the override off for that game, or a driver update, is what helps.
- **Microsoft GameInput and Xbox Service:** their crashes and service errors get a note saying what they are, which versions are installed, and what helps (a newer version, not uninstalling). Crashes of **XBoxStat.exe**, old Xbox 360 controller software, are explained too.
- **Fault Tolerant Heap (FTH) diagnostic:** whenever Windows has put programs on its Fault Tolerant Heap list after repeated crashes, Windows Errors shows an amber card at the top listing the affected programs with a one-click **Clear FTH list** button (and notes FTH on matching crash cards). When FTH itself is switched off, the card says that the programs are left on the list from before.
- Read-only for event logs: ZeroHook never clears or changes Windows' event logs or the games' logs.

### Help, updates & troubleshooting
- **Guide:** a modeless accordion window (you can keep it open beside ZeroHook while toggling options) explaining every option, tool and everything ZeroHook can block — with collapsible cards and **Expand all / Collapse all**, **Options** filters (`All options`, `On this PC`, `ON`, `OFF`), a **Tabs & tools** quick-jump bar, collapsible long reference lists, live search (`Ctrl+F`, first `Esc` clears) showing `(N)` match badges on every tab, clickable cross-tab jump pills and sky-blue keyword highlights inside matching items — plus common questions and tips, such as which Steam settings to turn off and why to unplug controllers you don't use when you play with mouse and keyboard.
- **Keyboard shortcuts:** `Ctrl+F` focuses the search box on the active tab (Bloat & Overlay Blocker, Defender Exclusions — smartly focusing whichever pane is active or toggling between both — and Windows Errors) or in Guide, Windows tweaks, Exclusions List, Block/Restore Selected, Game Mode list, Past checks, Defender pickers (**Exclude Game Executables**, **CFG off per game**, **Remove Selected**) and Change History; `F5` refreshes the active tab; `Esc` clears active search/filters first, then closes dialogs; `Ctrl+Shift+F10` starts and ends an FPS & Latency Check, also from inside a game (you can change these keys).
- **Technical documentation:** how every block works, every option, tool, file and log, and the full block list, in one PDF: [ZeroHook-Documentation.pdf](docs/ZeroHook-Documentation.pdf).
- **Updates:** checks this repository's Releases in the background when it opens using lightweight `ETag` (`304 Not Modified`) checks (can be turned off), verifies every download against GitHub's digest / `SHA256SUMS.txt` (a release without a checksum is refused) and version checks off the UI thread with automatic retry, and installs after you agree or automatically if you tick **Install updates automatically**. With that ticked, Auto-Run also keeps its own copy up to date at sign-in (checked at most every 12 hours, and not again for 2 hours after a check that couldn't reach GitHub) and applies the new version's blocks straight away, so new blocks reach PCs where ZeroHook is rarely opened. **Patch notes** show what changed, newest version first: each change is a card with its title and a short preview (**Show more** opens the rest), and earlier versions are folded into one row each.
- **Start menu shortcut & taskbar:** ticking **Start menu shortcut** (bottom of the window) works in both `ZeroHook.exe` and `ZeroHook.ps1` and adds ZeroHook to your Start menu (right-click it in Start to pin it to Start or the taskbar). Run as `ZeroHook.ps1`, ZeroHook also has its own taskbar button and icon instead of Windows PowerShell's, so you can pin it straight to the taskbar. Both start ZeroHook's protected copy in `C:\ProgramData\ZeroHook` (the one Auto-Run uses, which only admins can change and which ZeroHook brings up to date whenever you run a newer version; an older version never replaces a newer copy), ask for administrator rights straight away with one UAC prompt, and keep working after the file in Temp is deleted. In script mode the PowerShell console stays hidden and the taskbar button's right-click menu has no PowerShell entries.
- **Share System Scan** (**Diagnostics ▾ → SYSTEM SCAN**): saves an anonymized zip with your services, running third-party programs (including non-Microsoft vendor helpers in `C:\Windows`) and their CPU use, scheduled tasks (including Windows' telemetry/diagnostic task subfolders), startup entries (with Enabled/Disabled state), Store apps' startup tasks, Vulkan layers (noting Always vs Env-gated activation), non-Microsoft Winsock, `AppInit_DLLs` and OpenXR implicit layers (`injectors.csv`), installed apps, drivers that didn't come with Windows, the problems Windows recorded in the last 30 days (`.NET` errors keep only the exception type or hex code, no file paths or messages; noting when Windows Error Reporting is disabled) and what blue screens' crash files say about them (names and codes only; the files themselves stay on your PC), your PC's main parts (including active displays with GPU and Hz, page file size, active power plan with Fast Startup and AC core parking, any non-default timer tweaks, device driver health, privacy-safe audio output type/format/APO vendors with no personal Bluetooth device names, and Game Mode counts), read-only Virtualization-Based Security (VBS) / Core isolation (Memory integrity), Control Flow Guard (CFG) and FTH status, whether Windows' boot-time kernel logger (`GlobalLogger`) is switched on, whether Windows Defender is on and how many exclusions it has (numbers only, no folder names) and your ZeroHook options, so you can send it to me and help add new bloat and hooks. Your user, display name, email, cloud organization (`%ORG%`), UNC server (`%SERVER%`) and PC name are masked in every file, also inside error texts that come from other programs. A bar shows the progress, and a random PC ID tells me which scans came from the same PC.
- **Top-right tools & Diagnostics menu:** **Shader Cache** (top-right button for safe, on-demand clearing of DirectX, NVIDIA, AMD and Intel game shader caches, plus optional unticked NVIDIA Compute & OptiX and Steam caches — skipping locked files and reparse points, never touching game saves/configs; to keep the shaders of the games you play, untick **DirectX Shader Cache** and clear only the caches of programs that are gone; the window also shows NVIDIA's size limit and AMD's setting, and its tick box at the bottom keeps Windows from emptying the DirectX Shader Cache by itself), **NVIDIA App DLSS** (top-right button shown only when NVIDIA App is installed — stops the NVIDIA App resetting DLSS presets/versions on non-whitelisted games by clearing `Disable_*_Override` flags in `ApplicationStorage.json` and `fingerprint.db` with automatic backup, `fingerprint.db` Read-Only protection, 1-click **Unlock for driver update**, and **Restore defaults**; a file it doesn't recognize is left alone), and **Diagnostics ▾** containing **Share System Scan** (under **SYSTEM SCAN** — help add new bloat & hooks), **Save Report** (user, display name, email, cloud org, UNC server and computer names masked; includes Startup/Settings counts, `ProgramData` Auto-Run exe/script versions, persisted Interrupt Affinity, Network RSS, DPC baseline, NVIDIA App DLSS backup and per-game CFG state, read-only VBS / Core isolation and FTH status, last Auto-Run, Launcher Reapply and launcher host error logs, last-run PC Health Check / DPC / MSI Mode summaries from the session, and notes when Windows Error Reporting is disabled), **Open Logs**, **Change History** (browse and filter `zerohook-changes.log` in-app grouped by date; **Open raw log** selects it in File Explorer), **Debug Mode** (detailed logging for 24 hours, including the next Auto-Run), and **Profile Backup** (**Export Profile** / **Import Profile** to save or restore your ZeroHook options, Windows tweaks, Game launchers, RGB protector and OC / UV & GPU tools auto-close choices, Defender Exclusions checkbox preferences, and Exclusions List as a portable JSON file with `%USERPROFILE%` normalized; importing confirms first and loads your choices without running Block Everything until you click it).
- **Your user name:** on screen, ZeroHook shows `%USERNAME%` in place of your Windows user name, so a screenshot doesn't give it away. Click `%USERNAME%` in the activity log, the Live DLL Hooks log or a list on the Defender Exclusions tab to see the real name and paths (the computer name stays `%COMPUTERNAME%`), and click again to hide them. It is hidden again every time ZeroHook starts, and the log file, reports and scans always hide it (including your Windows / Microsoft Account display name, first and last name, email as `%USEREMAIL%`, cloud organizations as `%ORG%`, UNC server names as `%SERVER%`, and secondary user folders as `%OTHERUSER%`). If ZeroHook runs as an admin account whose password you typed (see [Requirements](#requirements)), your own account's name and Microsoft Account details are hidden too, as `%SIGNEDINUSER%`.

---

## What ZeroHook Blocks

Everything below comes straight from the lists in `ZeroHook.ps1`. **Block Everything** blocks the first group. The options under the buttons add the rest, only while they're ticked, and unticking one puts back what it changed. Items on your Exclusions List are always left alone. Click a heading to open it.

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
<summary><b>Vulkan implicit layers</b>: the overlay layers of Steam, Discord, Epic, OBS, Medal, Overwolf, RTSS, Razer, GOG Galaxy and EVGA Precision X1</summary>

Layers whose manifest file name contains `steam`, `discord`, `epic`, `eos`, `obs`, `medal`, `rtss`, `rivatuner`, `razer` or `galaxy_overlay`, and Overwolf's and EVGA Precision X1's layers, found by their folder (`overwolf`, `precision x1`). A layer that is only kept in such a folder, such as a game's own layer in a Steam library, is left alone. Registered for the whole PC or for your account:

- `HKLM:\SOFTWARE\Khronos\Vulkan\ImplicitLayers`
- `HKLM:\SOFTWARE\WOW6432Node\Khronos\Vulkan\ImplicitLayers`
- `HKCU:\SOFTWARE\Khronos\Vulkan\ImplicitLayers`
- `HKCU:\SOFTWARE\WOW6432Node\Khronos\Vulkan\ImplicitLayers`

Each layer is marked as disabled in its registry entry; the manifest file stays where it is. Steam, Epic and GOG Galaxy can turn their layers back on when they start, so with Auto-Run on ZeroHook turns them off again after every sign-in and 20 seconds after those launchers start, and **Reapply Vulkan** in the top status strip does it right away.

</details>

<details>
<summary><b>Xbox Game Bar and Game DVR</b>: background capture, startup tips and the Xbox button</summary>

- Background recording (`AppCaptureEnabled`, `GameDVR_Enabled`), so Windows doesn't record your gameplay in the background.
- Startup tips (`ShowStartupPanel`), turning off Game Bar's 'Show tips when I start a game' popup banner (independently excludable via Exclusions List).
- The controller's Xbox button opening Game Bar over your game (`UseNexusForGameBarEnabled`, separate setting from Game DVR so it can be allowed independently in **More: Controllers** or **Exclusions List**). Steam can use the button instead.
- Game Bar itself stays installed and updated (`Win+G` still opens it, it just doesn't record while the block is on). The **Game Bar background** option (off by default) only keeps Game Bar (and Windows 11's Edge Game Assist widget) from starting on their own in the background.
- **Windows Game Mode's switch and AMD's 3D V-Cache / PPM services are never touched**, so dual-CCD Ryzen core parking keeps working (verified via Windows' Effective Power Mode API, even with **Game Bar background** ticked). Windows' list of games changes only when you click **Add** or **Remove** in the **Game Mode list** window, and the **Live DLL Hooks** tab can verify live that Game Mode turns on while you play.

</details>

<details>
<summary><b>Vendor background services</b>: 55 names and patterns from 16 vendors, set to Manual</summary>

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

Set to *Manual* and stopped, so they no longer start with Windows; the app can still start them when you open it. NZXT CAM's services (`NZXT*`, `CAMHelper*`, `CAMService`) are only blocked with **Block NZXT CAM**, because CAM also runs fan and pump curves. MSI OLED Care (burn-in protection for OLED screens) is never blocked. On a ROG Ally (where Armoury Crate SE is installed, which ASUS supports only on the ROG Ally series), Armoury Crate SE's service (`ArmouryCrateSEService`), `ArmouryCrateControlInterface`, ROG Live Service and its Aura lighting service (`LightingService`) are kept, and ROG Screen Manager keeps starting with Windows: the Command Center and Armoury Crate buttons, Desktop Mode and the joystick lights need them.

</details>

<details>
<summary><b>Startup apps, startup shortcuts and vendor scheduled tasks</b>: 86 names from 27 vendors and apps</summary>

Startup entries, Startup-folder shortcuts and non-Microsoft scheduled tasks whose name or program contains one of these words:

| Vendor or app | Words |
|---|---|
| MSI | `msi center`, `msicenter`, `msi companion`, `msi_tracefps`, `msi_gamebar`, `mystic light`, `mysticlight`, `mystic_light`, `dragon center`, `lightkeeper`, `ledkeeper2` |
| ASUS | `armoury crate`, `armourycrate`, `aura`, `asus`, `rog live` |
| Corsair | `corsair`, `icue`, `cuepkg` |
| Gigabyte | `gigabyte`, `gcc`, `rgb fusion`, `rgbfusion`, `easytune` |
| ASRock | `asrock`, `polychrome` |
| Kingston | `kingston`, `fury ctrl`, `furyctrl`, `furycontroller` |
| G.SKILL (Trident Z Lighting Control) | `trident z lighting` |
| Samsung | `samsung magician`, `samsungmagician` |
| Logitech (G HUB, Logitech Download Assistant) | `lghub`, `logitech g hub`, `logitech download assistant`, `logi download assistant`, `logilda`, `logi_download_assistant`, `logidownloadassistant` |
| Razer | `razer`, `synapse`, `cortex` |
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

Short words (`cam`, `gcc`, `aura`, `rtss`) only match as whole words, so *cam* doesn't catch *Camera*, and `asus` only at the start of a word (*AsusUpdateCheck*, not *AtlasUserUpgrade*). Startup entries are switched off the way Task Manager does it, shortcuts are moved to a backup folder, and tasks are disabled. NZXT CAM's entries (`nzxt`, `cam`) follow **Block NZXT CAM**. A OneDrive or Dropbox folder in a program's path doesn't count, so a program kept in your OneDrive Documents isn't taken for OneDrive. The Microsoft Store version of MSI Center is stopped from starting with Windows too (its Store startup task, matched by its name).

</details>

<details>
<summary><b>Microsoft Edge in the background</b>: 2 settings</summary>

- Microsoft Edge running after you close it
- Microsoft Edge startup boost (starts Edge at sign-in)

Set as Microsoft's *Recommended* Edge policies, so you can still turn them back on in Edge's settings. Any policy makes Edge count as managed, which would turn off its Secure DNS, so ZeroHook keeps Secure DNS on automatic, Edge's default.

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

- **Steam settings (`HKCU\Software\Valve\Steam`):** GPU accelerated rendering (`GPUAccelWebViewsV3 = 0`), hardware video decoding (`H264HWAccel = 0`), smooth scrolling (`SmoothScrollWebViews = 0`)

Lowers `steamwebhelper.exe` GPU and memory overhead during games. Restart Steam afterwards; store, library and chat keep working normally.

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
<summary><b>Telemetry</b> (on): things that only send usage data</summary>

- **Services:** `HpTouchpointAnalyticsService`, `Autodesk CER Service`, `AUEPLauncher`, `UDCService` (Lenovo's Universal Device Client, set to Manual), `IJPLMSVC` (Canon's printer Extended Survey Program), `ESRV_SVC_*`, `USER_ESRV_SVC_*`, `SystemUsageReportSvc_*`, `Intel(R) SUR QC SAM`, `IntelCollectorService`, `IntelTelemetryAgent` (Intel Computing Improvement Program)
- **Startup:** `AF_counter_*`, `AF_uuid_*` (AppsFlyer tracking IDs), `StartAUEP` (AMD User Experience Program)
- **Scheduled tasks:** `\Mozilla\*Default Browser Agent*`, `\GoogleUserPEH\*`, `\Microsoft\Office\OfficeTelemetryAgent*`, `\Microsoft\Office\Office Performance Monitor`, `\NvTmRep*`, `\NvTmMon*`, `\HP\Consent Manager Launcher*`, `\Microsoft\Office\Office ClickToRun Service Monitor`, `\StartAUEP`, `\AMDInstallUEP`, `\Microsoft\Windows\Customer Experience Improvement Program\*`, `\Microsoft\Windows\Feedback\Siuf\*`, `\Microsoft\Windows\Flighting\FeatureConfig\UsageDataReporting`, `\Microsoft\Windows\Flighting\FeatureConfig\BootstrapUsageDataReporting`, `\Microsoft\Windows\Flighting\FeatureConfig\GovernedFeatureUsageProcessing`, `\Microsoft\Windows\Flighting\FeatureConfig\UsageDataFlushing`, `\Microsoft\Windows\Flighting\FeatureConfig\UsageDataReceiver`, `\Microsoft\Windows\Sustainability\SustainabilityTelemetry`, `\SoftLanding\*`, `\Lenovo\UDC\*`, `\Intel\Intel Telemetry*`, `\IntelSURQC-Upgrade-*`, `\USER_ESRV_SVC_*`
- **Windows settings:** Windows tips and suggestions (SoftLanding); Windows tips for your account (SoftLanding); Get tips and suggestions when using Windows; Suggested apps Windows installs by itself; 'Finish setting up your device' screen after updates; Windows welcome screen after updates; App suggestions in Start; Suggested content in Settings (recommendations, tips, offers); Fun facts, tips and promotional overlays on the lock screen; OneDrive and Microsoft 365 banners in File Explorer; Tips, shortcuts, app recommendations and account/OneDrive nags in Start (Windows 11); Account-related notifications in Windows Settings; Suggested apps in Windows Share dialog (Windows 11); Windows 'Suggested' promotional toast notifications; Windows CEIP policy; Malicious Software Removal Tool telemetry reporting; Windows responsiveness telemetry (PerfTrack); Application Impact Telemetry (AIT); Windows Application Compatibility inventory collector (never `DisableEngine`); NVIDIA Control Panel telemetry opt-out (on NVIDIA PCs); Microsoft Office telemetry policies (when Office is installed); Visual Studio CEIP and survey prompts opt-out (on Visual Studio PCs)

</details>

<details>
<summary><b>Windows extras</b> (on): Windows telemetry, Phone Link, Cross-Device Resume, Power Automate at startup, Windows Search web/cloud/highlights</summary>

- **Services:** `DiagTrack`, `MapsBroker`, `IpOverUsbSvc` (DiagTrack is set to Disabled; Downloaded Maps Manager and Windows Phone IP over USB Transport to Manual)
- **Startup:** `Microsoft.PowerAutomateDesktop_*`, `Microsoft.YourPhone_*`, `MicrosoftWindows.CrossDevice_*` (Power Automate's, Phone Link's and Cross Device Experience's startup tasks)
- **Scheduled tasks:** `\Microsoft\Windows\Application Experience\MareBackup`, `\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser*`, `\Microsoft\Windows\Application Experience\ProgramDataUpdater`, `\Microsoft\Windows\Application Experience\StartupAppTask`, `\Microsoft\Windows\Diagnosis\UnexpectedCodepath`, `\Microsoft\Windows\Autochk\Proxy`, `\Microsoft\Windows\DiskDiagnostic\Microsoft-Windows-DiskDiagnosticDataCollector`
- **Windows settings:** Phone Link (phone-PC linking); Phone Link and Cross Device running in the background; Cross-Device Resume and OneDrive Resume (Windows 11); Windows DiagTrack ETW boot loggers (`AutoLogger-Diagtrack-Listener`, `Diagtrack-Listener`); Bing web results, cloud content search and search highlights in Windows Search

</details>

<details>
<summary><b>WebView2 apps</b> (on): Widgets and the news feed, Windows Search's WebView2 processes, Teams, Microsoft 365 Copilot and the Microsoft Start feed at startup</summary>

- **Startup:** `MSTeams_*`, `MicrosoftTeams_*`, `*\WindowsApps\MSTeams_*\ms-teams.exe*`, `Microsoft.StartExperiencesApp_*`, `Microsoft.M365Companions_*`, `Microsoft.MicrosoftOfficeHub_*` (Microsoft Teams' unified and personal startup tasks and Run entry, the Microsoft Start feed app's startup task, Microsoft 365 Companions' Calendar/Files/People startup tasks, and Microsoft 365 Copilot / Office Hub's `WebViewHostStartupId` startup task)
- **Windows settings:** Widgets board and news feed (Windows 11, with local Group Policy fallback on Pro/Enterprise); Widgets on the lock screen and Widgets board (Windows 11 24H2+); Widgets board and Widgets service running in the background (Windows 11); News and interests on the taskbar (Windows 10); Windows Search's WebView2 background processes (Windows 11); Microsoft 365 Copilot app running in the background (Windows 11)

</details>

### Options that are off by default

<details>
<summary><b>Background updaters</b> (off): browser, driver and app updaters</summary>

- **Services:** `edgeupdate`, `edgeupdatem`, `GoogleUpdaterService*`, `GoogleUpdaterInternalService*`, `gupdate`, `gupdatem`, `MozillaMaintenance`, `brave`, `bravem`, `NordUpdaterService`, `OverwolfUpdater`, `FoxitReaderUpdateService*`, `FoxitPDFReaderUpdateService*`, `PlexUpdateService`, `OneDrive Updater Service`, `IntuitUpdateService*`, `CloudflareWARPUpdater`, `DellClientManagementService`, `EaseUS UPDATE SERVICE`, `DSAService`, `DSAUpdateService`, `ONLYOFFICE Update Service`
- **Startup:** `GoogleUpdaterTaskUser*`, `*\GoogleUpdater\*\updater.exe*`, `BrotherSoftwareUpdateNotification`, `*\Brother\SoftwareUpdateNotification\*`, `CometUpdaterTaskUser*`, `BraveSoftware Update`, `*\BraveSoftware\Update\*\BraveUpdateCore.exe*`, `Autodesk Access`, `*\AdODIS\V1\Access\AdskAccessCore.exe*`, `SunJavaUpdateSched`, `*\Java\Java Update\jusched.exe*`, `nefarius_*_Updater`, `*\Nefarius Software Solutions\*_Updater.exe*`, `Gaijin.Net Updater`, `*\Gaijin\*\gjagent.exe*`
- **Scheduled tasks:** `\MicrosoftEdgeUpdate*`, `\GoogleSystem\GoogleUpdater\*`, `\GoogleUser\GoogleUpdater\*`, `\GoogleUpdateTask*`, `\Mozilla\Firefox Background Update*`, `\Opera GX scheduled*`, `\Opera scheduled*`, `\BraveSoftwareUpdateTask*`, `\AMD Install Manager*`, `\Ubisoft\Ubisoft Connect Background Update*`, `\AMDInstallLauncher`, `\AMDLinkUpdate`, `\ModifyLinkUpdate`, `\AMDScoSupportTypeUpdate`, `\NvDriverUpdateCheckDaily*`, `\NVIDIA App SelfUpdate*`, `\PerplexityUser\CometUpdater\*`, `\ZoomUpdateTaskUser*`, `\Microsoft\VisualStudio\Updates\BackgroundDownload`, `\Microsoft\VisualStudio\VSIX Auto Update`, `\Overwolf Updater Task*`, `\klcp_update*`, `\AMDAutoUpdate`, `\MEGA\MEGAsync Update Task*`, `\EqualizerAPOUpdateChecker`, `\AmdX3DInstaller`, `\Microsoft\Office\Office Feature Updates*`, `\Microsoft\Office\Office Automatic Updates*`, `\Microsoft\Office\Office Serviceability Manager`, `\Microsoft\VisualStudio\Updates\*`, `\nefarius_*_Updater*`, `\HidHide_Updater*`, `\ViGEmBus_Updater*`, `\Mozilla\Zen Background Update*`, `\VivaldiUpdateCheck-*`, `\FxSound\Update`, `\GyazoUpdateTask*`, `\AWCC\Update`, `\NefariusVirtualPadDriverServiceUpdater*`, `\CorelUpdateHelperTask*`, `\Microsoft\Windows\Speech\SpeechModelDownloadTask`
- **Windows settings:** Windows Update peer-to-peer sharing (Delivery Optimization, `DODownloadMode = 0`); Apps installed by the motherboard's BIOS at every start (WPBT); Apps Windows installs by itself when you plug in a device (monitors, mice ...); Windows speech model updates (voice typing and speech voices, `AllowSpeechModelUpdate = 0`)

Firefox and Opera still update when opened. Chrome and Edge stop checking in the background: open their About page to update. Office updates from File > Account > Update Options. Windows and Store updates still download directly from Microsoft. The speech models you have keep working; untick this before you add a speech language, which may need that download.

</details>

<details>
<summary><b>Browser AI models</b> (off): the AI models Chrome and Edge download by themselves</summary>

- **Browser settings:** Chrome downloading its on-device AI model (Gemini Nano, about 4 GB); Chrome built-in on-device AI APIs for websites (`BuiltInAIAPIsEnabled = 0`); Microsoft Edge downloading its on-device AI model; Microsoft Edge built-in on-device AI APIs for websites (`BuiltInAIAPIsEnabled = 0`)

A model that was already downloaded is removed by the browser.

</details>

<details>
<summary><b>Privacy</b> (off): data Windows and Edge send about you</summary>

- **Settings:** Optional diagnostic data (Windows sends only the required data); Limit diagnostic log collection sent to Microsoft; Limit crash dump collection sent to Microsoft; Advertising ID for personalized ads in apps; Tailored experiences (tips, ads and offers based on your diagnostic data); Windows asking for your feedback; Activity history; Windows tracking app launches to improve Start and search results; Cross-device cloud clipboard sync (keeps local `Win+V` history); Websites accessing your Windows language list; Inking, typing and dictionary linguistic telemetry; Online tips and help cards fetched by Windows Settings; Microsoft Edge optional diagnostic data (sites you visit, how you use it); Microsoft Edge sending your browsing data to personalize ads and Microsoft services; Microsoft Edge third-party search engine telemetry; Microsoft Edge promotional tips, Spotlight and feature recommendations; Microsoft Edge Shopping assistant (coupons and price tracking); Microsoft Edge web service for mistyped or failed URLs; Microsoft Edge prompts to make it your default browser

About data sharing, not speed. Set as policies, so unticking gives back your own choices.

</details>

<details>
<summary><b>Game Bar background</b> (off): Xbox Game Bar running in the background</summary>

- **Windows settings:** Game Bar running in the background (`Microsoft.XboxGamingOverlay_8wekyb3d8bbwe`) and Windows 11's Edge Game Assist in-game widget (`Microsoft.Edge.GameAssist_8wekyb3d8bbwe`), added to the `LetAppsRunInBackground_ForceDenyTheseApps` policy list (the same list ZeroHook uses for Phone Link)

Win+G still opens Game Bar; pinned widgets, party chat and Xbox notifications stop while it's closed. Takes effect after you sign out or restart. About memory, not frames: Game Bar's recording and the Xbox button are already off with Block Everything. **Overlay status**, and the activity log when you click the overlay hooks card on the Blocker tab (under XBOX, next to Game DVR), show whether it's blocked.

</details>

<details>
<summary><b>NVIDIA telemetry</b> (off, NVIDIA only): the telemetry library DLSS loads into games</summary>

- **Files:** `NvTelemetryAPI64.dll`, `NvTelemetryAPI32.dll`, `NvTelemetryBridge64.dll`, `NvTelemetryBridge32.dll` in `Program Files\NVIDIA Corporation\NvTelemetry`

Blocked only for programs you start, such as games and launchers: NVIDIA's own LocalSystem Container service crashes without it. The NVIDIA app and GeForce Experience need the library too: while it's blocked, the NVIDIA app shows "There was a problem with NVIDIA App" and won't open until you untick the option. Ticking or unticking it restarts NVIDIA's LocalSystem Container (`NvContainerLocalSystem`), so the change applies right away instead of at the next sign-in.

</details>

<details>
<summary><b>RTX Dynamic Vibrance</b> (off, NVIDIA only): NVIDIA's AI colour filter plugin</summary>

- **Files:** `sl.deepdvc.dll` in game folders, and the copy your driver downloads to `ProgramData\NVIDIA\NGX\models\sl_deepdvc_*`

Games load it together with DLSS even when the effect is off. DLSS, Frame Generation and Reflex keep working. A broken NVIDIA update of the plugin can crash games that never use the effect; Windows Errors names the plugin when that happens.

</details>

<details>
<summary><b>AMD overlay</b> (off, AMD only; on where the only AMD graphics is built into the CPU): AMD's overlay hook</summary>

- **Files:** `amdihk64.dll`, `amdihk32.dll` (System32, SysWOW64 and the driver folder)

AMD Software keeps running; its in-game overlay, metrics overlay and recording stop working. On by default on a PC whose only AMD graphics is the one built into the CPU, next to an NVIDIA or Intel card, also without AMD Software, after an update too unless you ticked or unticked it yourself or unticked AMD Software; the activity log says so when it happens.

</details>

<details>
<summary><b>AMD Software</b> (off, AMD only; on where the only AMD graphics is built into the CPU): AMD Software (Adrenalin) starting with Windows</summary>

- **Startup:** `*AMDRadeonSoftware*`, `AMDNoiseSuppression`, `*\AMD\ANR\AMDNoiseSuppression.exe*`
- **Scheduled tasks:** `\StartCN`, `\StartCNBM`, `\AMDRyzenMasterSDKTask`

Your graphics driver keeps working. Leave it off if you tune your graphics card in AMD Software. On by default on a PC whose only AMD graphics is the one built into the CPU, next to an NVIDIA or Intel card, where your games run on that card, after an update too unless you ticked or unticked it yourself, and AMD overlay with it; the activity log says so when it happens.

</details>

<details>
<summary><b>AMD External Events</b> (off; on for desktops whose only AMD graphics is built into the CPU and has no screen on it): AMD's External Events Utility</summary>

- **Service:** `AMD External Events Utility` (set to Manual)

Shown only on a desktop whose only AMD graphics is the one built into the CPU, next to an NVIDIA or Intel card, while no screen is connected to the AMD graphics; never on laptops, handhelds or all-in-ones. ZeroHook looks at your screens at every launch, sign-in and Block Everything, and sets the service back to Automatic and starts it as soon as a screen is connected to the AMD graphics; with no screen found, nothing changes. On by default where it's shown, after an update too unless you ticked or unticked it yourself; the activity log says so when it happens.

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
- **Startup:** `NZXT.CAM`, `*\NZXT CAM\*`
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
<summary><b>Windows tweaks</b> (none by default, <b>Windows tweaks</b> button): 19 optional, reversible Windows settings</summary>

| Tweak | What it changes | Good to know |
|---|---|---|
| Fault Tolerant Heap (FTH) off | `HKLM\SOFTWARE\Microsoft\FTH\Enabled = 0` + clears tracked apps via `rundll32 fthsvc.dll,FthSysprepSpecialize` | x64 Windows only; needs restart (existing entries clear right away) |
| Sleep Study & Power Efficiency Diagnostics off | Disables `\Microsoft\Windows\Power Efficiency Diagnostics\AnalyzeSystem` and 3 power diagnostic ETW logs | Safe on desktops; leave off on laptops/handhelds if you use `powercfg /sleepstudy` |
| MMCSS background CPU reserve (`20% -> 10%`) | `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\SystemResponsiveness = 10` | Documented Microsoft floor; modest effect; needs restart |
| Windows Dynamic Lighting off | `HKCU\Software\Microsoft\Lighting\AmbientLightingEnabled = 0` | Windows 11 23H2+; leave off if you use Windows Dynamic Lighting instead of vendor RGB apps |
| Network adapter (NIC) power-saving off | Sets exposed PCI Ethernet power-saving driver properties (`*EEE`, `EnableGreenEthernet`, `PowerSavingMode`, `GigaLite`, `DMACoalescing`, `SipsEnabled`, etc.) to `0` | Needs restart; records every adapter's exact original values for Restore without resetting networking |
| USB power-saving off: Selective Suspend & USB 3 LPM (AC power) | Sets active power plan AC USB Selective Suspend and USB 3 Link Power Management indices to `0` (`powercfg /setacvalueindex`) | AC power only (battery settings untouched; on laptops can slightly raise plugged-in idle/sleep heat); immediate effect; exact original AC values saved for Restore, for every power plan the tweak was applied on |
| PCIe Link State Power Management (ASPM) off (AC power) | Sets active power plan AC PCIe ASPM index to `0` (`powercfg /setacvalueindex`) | AC power only (battery settings untouched; on laptops can slightly raise plugged-in idle/sleep heat); not with an Intel Arc graphics card, which needs it to save power at idle; immediate effect; exact original AC value saved for Restore, for every power plan the tweak was applied on |
| Storage power-saving off: NVMe & SATA/HDD (AC power) | Sets active power plan AC Primary & Secondary NVMe transition latency tolerance to `0 ms`, SATA AHCI LPM (HIPM/DIPM & Adaptive) to `0` (`Active`), and Hard disk turn-off timeout to `0` (`Never`) (`powercfg /setacvalueindex`) | AC power only (battery settings untouched; matches Microsoft's High performance AC storage defaults while keeping Windows Balanced; NVMe drives may idle ~3–6 °C warmer on AC); immediate effect; exact original AC values saved for Restore, for every power plan the tweak was applied on |
| Windows Fast Startup off | `HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\Power\HiberbootEnabled = 0` | Keeps normal Hibernate intact; Shut down performs a clean cold driver boot |
| File Explorer background preloading off | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\ShouldPrelaunchFileExplorer = 0` | Windows 11 only; saves ~35-70 MB RAM without locking Folder Options |
| Win32 Long Paths enabled | `HKLM\SYSTEM\CurrentControlSet\Control\FileSystem\LongPathsEnabled = 1` | Removes the 260-character path limit for long-path-aware apps (e.g. heavily modded games); needs restart |
| Taskbar 'End task' button | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\TaskbarDeveloperSettings\TaskbarEndTask = 1` | Windows 11 23H2+; adds *End task* to taskbar right-click menus without enabling Developer Mode |
| Startup app delay off (Explorer Serialize) | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize\StartupDelayInMSec = 0` and `WaitForIdleState = 0` | Best on SSDs; sign-in speed only (no FPS effect); removes Explorer's post-sign-in idle wait and 10 s startup throttle; Restore deletes both values |
| Communications audio ducking off (Do nothing) | `HKCU\Software\Microsoft\Multimedia\Audio\UserDuckingPreference = 3` | Stops Windows lowering game and media volume by 80% when voice communications activity starts (same setting as Control Panel `Sound > Communications > Do nothing`) |
| Keep Windows from emptying the DirectX Shader Cache | `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\VolumeCaches\D3D Shader Cache\Autorun = 0` | Windows' automatic clean-up can empty the cache when Storage Sense is on or the Windows drive is nearly full, and your games then compile their shaders again; this takes it off that clean-up's list. Disk Cleanup and ZeroHook's **Shader Cache** button can still clear it; no restart needed; also a tick box in the **Shader Cache** window; your original value is saved for Restore |
| Mouse acceleration off (Enhance pointer precision) | `HKCU\Control Panel\Mouse`: `MouseSpeed`, `MouseThreshold1` and `MouseThreshold2` = `0` | The pointer always moves the same distance for the same movement of your hand. Most newer first-person games read the mouse directly (raw input) and ignore it; it counts on the desktop, in menus and in many strategy, MOBA, action RPG and older games. No FPS effect; an older laptop touchpad can feel slower; takes effect immediately; your exact original values are saved for Restore |
| Windows Search indexes less | `HKLM\SOFTWARE\Microsoft\Windows Search\ScopeExpansion\Enabled = 0`, and only where a policy has set it, `HKLM\SOFTWARE\Policies\Microsoft\Windows\Windows Search\DisableBackoff = 0` | Windows 11 24H2+ (the policy: any Windows). Since August 2026, Windows adds the folders you use most to its search index by itself (Microsoft brings this to PCs step by step); this turns that off (*Automatically find additional relevant locations* in Windows' search settings). `DisableBackoff` has Windows index at full speed even while you play. Searching keeps working, and folders that are in the index already stay there: **PC Health Check** shows how big yours is. Small effect, and only while Windows indexes; needs restart; your original values are saved for Restore |
| Boot-time kernel logger off (GlobalLogger) | `HKLM\SYSTEM\CurrentControlSet\Control\WMI\GlobalLogger\Start = 0` | Only available on PCs where the logger is set up (a `Start` value plus kernel flags); needs restart. While it is on, Windows records a kernel trace from every boot until shutdown and keeps the NT Kernel Logger busy. Clean-up only, no FPS gain expected. Leave it unticked if you use boot tracing yourself (`xperf -boottrace`) or if a game's anti-cheat or other software you still use needs it (I haven't tested it with anti-cheat software yet); your original value is saved for Restore |
| SysMain (SuperFetch) service off | Sets `SysMain` service to Disabled and stops it, and disables `\Microsoft\Windows\Sysmain\ResPriStaticDbSync` and `\Microsoft\Windows\Sysmain\WsSwapAssessmentTask` (never touches `rdyboost` volume filters) | SSDs only (leave off on HDDs); mostly for 8-16 GB RAM PCs with background disk spikes |

</details>

### Never touched

- Windows Game Mode's switch, and your graphics driver's settings and performance features (DLSS, Reflex, G-Sync / FreeSync). The **Game Mode list** window puts a game on Windows' own list of games only when you click **Add**.
- Files: nothing is deleted or edited on its own. DLLs are blocked with a permission, and startup shortcuts are moved to `%ProgramData%\ZeroHook\StartupBackup`. The only file ZeroHook ever edits is MSI Afterburner's `Profiles\MSIAfterburner.cfg`, and only if you click **[Disable Power percent]** (and confirm) to turn off GPU Power percent polling — reversible with **[Restore Power percent]** or **Restore Everything**.
- Running programs: ZeroHook doesn't close them on its own, apart from the RGB apps that **RGB protector** starts itself and any GPU tuning tool (MSI Afterburner, ASUS GPU Tweak III, EVGA Precision X1 or NV-UV Play) you explicitly opt into under **OC / UV & GPU tools** (closed once during Auto-Run after sign-in, never on manual launches). Blocked services are asked to stop; everything else just doesn't start again.
- MSI OLED Care, Armoury Crate SE on a ROG Ally, and anything on your Exclusions List.
- Windows security: Exploit protection's other settings and CPU security mitigations (Spectre / Meltdown). Control Flow Guard and Core isolation / Memory integrity change only when you turn them off yourself in the **CFG & Core isolation** window, and CFG for single games only when you turn it off on the **Defender Exclusions** tab.


---

## Undo Everything

Every change is reversible, and ZeroHook puts things back the way they were:

1. Open ZeroHook as Administrator.
2. Click **Restore Everything** (red button, right side). Its window says how many items go back.
3. Everything ZeroHook blocked goes back to how it was before (DLLs, Vulkan layers, Game Bar/DVR, services, startup items, tasks, and Windows and browser settings), the `ZeroHook_AutoBlock` and `ZeroHook_LauncherReapply` tasks are removed, and Windows' Process Creation audit policy is put back the way it was before.

**How ZeroHook knows:** right before it blocks an item for the first time, it notes how the item was: a service's start type and whether it was running, the Game DVR and Game Bar values, a Windows or browser setting's earlier value. Restore puts the item back like that, so a service that was *Manual* goes back to *Manual*, not to *Automatic*. This covers what Block Everything, the options and Auto-Run block, also for apps you install later and for items a newer ZeroHook adds.

**What was already off stays off.** An item that was off before ZeroHook first saw it was never changed by ZeroHook, so Restore Everything leaves it alone. Tick **Also switch on ... items that were already off before ZeroHook** in the Restore Everything window if you want those switched on as well.

Games you put on Windows' game list in the **Game Mode list** window are taken off it again by **Restore Everything**. Games that Windows listed itself, or that you added with Game Bar, stay.

Control Flow Guard and Core isolation, if you turned them off in the **CFG & Core isolation** window, are turned back on by **Restore Everything**; restart Windows afterwards for this to take effect. CFG for the games you turned it off for on the **Defender Exclusions** tab goes back on too, from each game's next start.

If you chose another plan in the **Power plan** window, **Restore Everything** brings yours back, together with the Windows power mode you had, and deletes the ZeroHook plan. What it needs for that is noted in `HKLM\SOFTWARE\ZeroHook\PowerPlan` when you choose.

**Restore Everything** leaves the Start menu shortcut; untick **Start menu shortcut** to remove it.

Windows Defender exclusions are separate: **Restore Everything** leaves them alone, unless you tick **Restore Everything also removes the exclusions ZeroHook added** on the **Defender Exclusions** tab. **Remove ZeroHook Exclusions** on that tab removes the ones added through ZeroHook at any time.

### Separate optional tools & Windows Safe Mode recovery
Optional tools outside the main blocker keep their own separate backups and 1-click restores so **Restore Everything** never resets them unexpectedly:

- **Interrupt Affinity (`Interrupt Affinity` tab):** click **Restore All Defaults** (or **Reset** on a single device) and restart. Every edit also saves exact pre-ZeroHook values plus `Restore-Interrupt-Defaults.reg` and `HOW-TO-RESTORE-IN-SAFE-MODE.txt` in `%LOCALAPPDATA%\ZeroHook\InterruptBackup\`. Restoring is exact: if a driver installed after your change added its own MSI Mode setting to a device that had none before ZeroHook, restoring removes that setting too and the device runs as it did before ZeroHook (reinstall that driver to get it back). **To recover in Windows Safe Mode** (if ever needed):
  1. Hold **Shift** and click **Start → Power → Restart** (or from the sign-in screen, hold **Shift** and click **Power → Restart**).
  2. Choose **Troubleshoot → Advanced options → Startup Settings → Restart**, then press **4** (*Enable Safe Mode*).
  3. Open `%LOCALAPPDATA%\ZeroHook\InterruptBackup\`, double-click `Restore-Interrupt-Defaults.reg`, click **Yes**, and restart normally. (ZeroHook's optional Auto-Run interrupt reapply automatically skips Safe Mode, and importing `Restore-Interrupt-Defaults.reg` disables automatic reapply permanently until you enable it again in ZeroHook.)
  - **If Windows won't start, or your keyboard and mouse stopped working:** Windows Recovery opens by itself after 2–3 failed starts; to open it yourself, hold the power button to turn the PC off as soon as the Windows logo appears, 2–3 times in a row. There, pick **Troubleshoot → Advanced options → Startup Settings → Restart → 4** for Safe Mode (then step 3 above), or **Troubleshoot → Advanced options → System Restore** and the restore point *ZeroHook: before interrupt affinity changes* (this also undoes other system changes made since; with BitLocker, Windows may ask for your recovery key). Don't import the `.reg` from Windows Recovery itself: there it would change Recovery's own registry, not your Windows. If only your keyboard or mouse is dead, try other USB ports first, ideally on another USB controller.
- **NVIDIA App DLSS (`NVIDIA App DLSS` header button):** click **Unlock for driver update** (clears Read-Only before updating drivers) or **Restore defaults** (puts the originals back from `%LOCALAPPDATA%\ZeroHook\NvAppBackup\`; in a file the NVIDIA app or a driver update has written anew since the backup, only the override flags are put back, matched game by game, so an older backup never replaces a newer file and a game added since keeps its own flags).
- **Shader Cache (`Shader Cache` header button):** clears only disposable shader caches that Windows and GPU drivers rebuild automatically; never touches game saves or configs. Its tick box **Keep Windows from emptying the DirectX Shader Cache** is one of the **Windows tweaks**: untick it in either window, or use **Restore Everything**, and your original value is back.

To undo just a few blocked items, use **Restore Selected** instead. It marks items that were already off before ZeroHook as **Was off**: the quick selects skip them, and ticking one yourself switches it on. If Auto-Run is on in selected-items-only mode, restored items are automatically removed from Auto-Run's selected list; otherwise add them to the Exclusions List as well, or they'll be blocked again at the next sign-in. Unticking an option puts back what that option changed.

---

## Requirements

- **Windows 10 or 11**
- **Windows PowerShell 5.1** (built into Windows). If you start `ZeroHook.ps1` in PowerShell 7, it reopens itself in Windows PowerShell 5.1.
- **Administrator rights.** ZeroHook asks for them automatically. They are needed to change file permissions, services, scheduled tasks, registry keys and Windows Defender exclusions.
- **Your own account doesn't have to be an administrator.** If it isn't, Windows asks for an admin account's password and runs ZeroHook as that admin account. ZeroHook notices and works for your account, the one that is signed in: your own startup apps, Store apps' startup tasks, Game DVR, the settings Windows keeps per account and the overlays in your own user folder (Discord's, for example) are the ones blocked and restored, and Auto-Run starts when you sign in (as a task that runs as SYSTEM, because your account can't own one with admin rights). **RGB protector** starts your RGB apps as your account, so an app whose program needs admin rights, such as MSI Mystic Light, is skipped and its lighting isn't set. Nothing is changed that belongs to the admin account alone, and the activity log says so when ZeroHook opens. ZeroHook's options, Exclusions List and logs are kept in the admin account's folder, which your account can't open, so **Share System Scan** and **Save Report** put their files on your Desktop (or ask where to save them). Versions before 1.2.1 changed the admin account's own startup apps and Game DVR instead; to undo that, sign in as that account, open ZeroHook and use Restore.
- **More than one Windows account on the PC is fine.** Services, scheduled tasks, overlays in Program Files and Windows' policies are the same for every account: blocked once, they are blocked for everyone. Startup apps, Game DVR, the settings Windows keeps per account and the overlays in a user folder belong to one account, and ZeroHook blocks them in the account you use it in. **Auto-Run** is per account as well: each account that uses ZeroHook has its own, which starts when that account signs in, and turning it on or off in one account leaves the others' as they are. If another account has Auto-Run on and yours hasn't, the activity log says so when ZeroHook opens. When two accounts sign in close together, their Auto-Runs take turns. The launcher relaunch task (`ZeroHook_LauncherReapply`) is one task for the whole PC: when a launcher starts, it works with the options of the account that is signed in at the PC, if that account has Auto-Run on. Each administrator account keeps its own options and Exclusions List; for what every account shares, set them the same way in each account, because a service that one account keeps and another doesn't is set to Manual again when the other account signs in. **Restore Everything** turns Auto-Run off for every account.

---

## Command Line

```powershell
# Open the app (PowerShell as Administrator)
.\ZeroHook.ps1

# Re-apply saved blocks without a window (this is what the Auto-Run task runs)
.\ZeroHook.ps1 -AutoBlock

# Open with debug logging for this session only
.\ZeroHook.ps1 -DebugLog
```

---

## Files & Logs

| Path | Contents |
|---|---|
| `%LOCALAPPDATA%\ZeroHook\exclusions.json` | Your Exclusions List |
| `%LOCALAPPDATA%\ZeroHook\settings.json` | Your options and settings, and which Windows Defender exclusions and Game Mode list entries were added through ZeroHook |
| `%LOCALAPPDATA%\ZeroHook\store-games.json` | Remembered game library, for a faster launch |
| `%LOCALAPPDATA%\ZeroHook\dpc-baseline.json` | Saved FPS & Latency Check baseline for before/after driver comparisons (only created if you click **Save as baseline**) |
| `%LOCALAPPDATA%\ZeroHook\dpc-game-baseline.json` | Saved in-game baseline of the FPS & Latency Check: your game's FPS, lows and stutters (only created if you click **Save as baseline** after a check with a game open) |
| `%LOCALAPPDATA%\ZeroHook\DpcHistory\` | Your past FPS & Latency Checks, one zip file each with the report, the graph and the game's frame times: the newest 100 (at most 200 MB), plus the ones with a note. **Past checks** deletes them, and unticking **Keep my checks** there stops saving new ones |
| `%LOCALAPPDATA%\ZeroHook\NvAppBackup\` | Original NVIDIA App `ApplicationStorage.json` and `fingerprint.db` backups (only created if you use **NVIDIA App DLSS**) |
| `%LOCALAPPDATA%\ZeroHook\InterruptBackup\` | Original PCI interrupt registry backup (`backup-manifest.json`), verification/reapply state (`interrupt-state.json`), Safe Mode `Restore-Interrupt-Defaults.reg` and `HOW-TO-RESTORE-IN-SAFE-MODE.txt` (only created if you apply edits on the **Interrupt Affinity** tab; removed automatically on **Restore All Defaults**), the results of its test in your game (`interrupt-game-test.json`; only if you run one, removed with the layout), and the Network RSS card's original RSS values (`network-rss-backup.json`) and change record (`network-rss-state.json`) (only created if you move RSS on that card; removed after you restore it) |
| `%LOCALAPPDATA%\ZeroHook\Logs\zerohook-current.log` | App log |
| `%LOCALAPPDATA%\ZeroHook\Logs\zerohook-autoblock.log` | Auto-Run log |
| `%LOCALAPPDATA%\ZeroHook\Logs\zerohook-changes.log` | Every change ZeroHook made (items blocked or restored, options, Exclusions List, Defender exclusions, Auto-Run, updates), kept for 90 days |
| `%LOCALAPPDATA%\ZeroHook\Logs\zerohook-launcher-error.log` | Native launcher host errors (masked, 256 KB cap; included in Save Report when non-empty) |
| `%LOCALAPPDATA%\ZeroHook\Logs\zerohook-report-*.txt` | Saved bug reports |
| `%LOCALAPPDATA%\ZeroHook\debug.json` | Debug Mode state and when it expires |
| `%ProgramData%\ZeroHook\` | The copy of ZeroHook that Auto-Run starts (only admins can change it). The Start menu shortcut (and, when run as a script, a pinned taskbar button with `ZeroHook.ico`) starts it too |
| `%ProgramData%\ZeroHook\Temp\` | Admin-protected scratch folder for elevated temporary files (DPC traces, a game's frame times during a check or a power plan comparison, System Scan staging, staged update downloads and swapped old binaries on the same drive) |
| `%ProgramData%\ZeroHook\Tools\` | Intel's PresentMon, only if you let ZeroHook download it (**Remove PresentMon** deletes it) |
| `%ProgramData%\ZeroHook\Profiles\<SID>\` | Admin-locked mirror of `settings.json` and `exclusions.json` preferred by `SYSTEM` Auto-Run (multi-account Auto-Run runs take turns via an admin-only `Global\ZeroHook_AutoRunLock` mutex) |
| `%ProgramData%\ZeroHook\InterruptAutoReapply.json` | Admin-locked copy of your saved interrupt layout when you opt in to **Reapply after driver updates (via Auto-Run)** (deleted when unchecked, on **Restore All Defaults**, or when Auto-Run stops a reapply or puts devices back after a CPU change) |
| `%ProgramData%\ZeroHook\InterruptPinGuard.json` | Admin-locked list of the devices you pinned on the **Interrupt Affinity** tab, with their original values, so Auto-Run can put a device back when every CPU it was pinned to is gone (SMT turned off or a different CPU); a device leaves the list when it is put back, and the file is removed on **Restore All Defaults** |
| `%ProgramData%\ZeroHook\undo-record.txt` | The undo record: how each item was right before ZeroHook first blocked it. Restore uses it. Auto-Run tidies it at sign-in once it has grown, and keeps the file from before as `undo-record.txt.bak` |
| `%ProgramData%\ZeroHook\launcher-audit-undo.txt` | Remembers whether Windows' Process Creation auditing was off or already on before ZeroHook enabled it for `ZeroHook_LauncherReapply`, so turning Auto-Run off or Restore Everything puts it back (when that could not be read, auditing is left as it is) |
| `%ProgramData%\ZeroHook\launcher-reapply-fp.txt` | Admin-locked trigger fingerprint for `ZeroHook_LauncherReapply`, so Auto-Run only rewrites the task when installed launchers actually change |
| `%ProgramData%\ZeroHook\StartupBackup\` | Admin-locked folder for startup shortcuts moved out by ZeroHook |
| `%APPDATA%\Microsoft\Windows\Start Menu\Programs\ZeroHook.lnk` | The Start menu shortcut, if you ticked **Start menu shortcut** |

---

## Reporting a Bug

1. *(Optional)* Open **Diagnostics > Debug Mode**, then reproduce the problem.
2. Click **Diagnostics > Save Report**. Explorer opens on the report file.
3. Attach the file to a [GitHub issue](../../issues) or send it on Discord.

Besides the log, a report shows your options, your PC's CPU, GPU and driver, RAM, motherboard and antivirus, Windows Defender's status and the exclusions added through ZeroHook, the changes ZeroHook made, and the errors from recent sessions. User, display, email, personal Bluetooth device, cloud organization, UNC server and computer names are masked in reports and copied summaries. Please check the file yourself before sharing it publicly.

---

## Important Notes

- **Anti-cheat & multiplayer games:** ZeroHook is generally safe to use in online and multiplayer games. It has no background process or kernel driver, never injects into games, never edits or deletes game or anti-cheat files, and never changes the Windows security features that anti-cheats require (Secure Boot, TPM, VBS / Memory Integrity, Control Flow Guard) unless you turn Control Flow Guard or Memory integrity off yourself in the **CFG & Core isolation** window, or CFG for a game on the **Defender Exclusions** tab (Riot Vanguard won't start with CFG off, error VAN 9002, so that tab keeps it on for Riot games; FACEIT or Riot Vanguard can ask for Memory integrity). It only stops third-party overlays and vendor bloatware from loading. In rare cases, a launcher's integrity check or an anti-cheat can still react to a blocked overlay DLL (or a game may need its launcher's overlay for invites); if a game misbehaves, restore that app's DLLs with **Restore Selected** and add them to the Exclusions List.
- **Controllers in Steam games:** PlayStation, Switch, Valve Steam Controller and other non-Xbox controllers work in Steam games through Steam Input, which needs the Steam overlay in games that only support Xbox controllers. If your controller stops working in a game, untick **Steam overlay** in the **Block** row, or click **Controllers** (in the **More** row below the options) to keep the Steam overlay with one click — or use **Exclusions List** > **Steam overlay**. ZeroHook never touches Windows' controller services (`XboxGipSvc`, `GameInputSvc`) and its activity log points out the Steam overlay tip while a non-Xbox controller is connected. Xbox controllers and games with Steam Input turned off aren't affected.
- **Steam achievements:** achievements still unlock in most games with the Steam overlay blocked: games report them through `steamclient64.dll`, which ZeroHook never blocks, and the overlay only shows the popup. A few games reportedly need the overlay for them; if one doesn't unlock, untick **Steam overlay** in the **Block** row while you play it.
- **Service side effects:** stopping vendor services can pause RGB sync, fan/pump curves, peripheral macros or cloud sync (OneDrive, Dropbox) until they're restored. Use the **RGB & peripherals** or **Controller / gamepad** quick selects in the Exclusions List to keep them running, or try **RGB protector**. For MSI Mystic Light, Block Everything also turns off MSI's `LEDKeeper2_Host`, which sets your saved lighting at sign-in and then keeps running. Turn on **RGB protector** (MSI Mystic Light is ticked by default) to keep your lighting set at sign-in. None of MSI Center's other services or startup entries need to run (or stay on your Exclusions List) for RGB protector to set your lighting; open MSI Center only when you want to change it or use its other features.
- **Antivirus warnings:** some antivirus programs flag new or unsigned tools that change services and file permissions. Download ZeroHook only from this repository's Releases, where the full source is public.
- **Fully auditable & hardened:** all of ZeroHook's logic is in `ZeroHook.ps1`, and `ZeroHook.exe` adds only the small C# launcher (`launcher/ZeroHookLauncher.cs`, locking DLL search paths to `System32` at startup) and pre-compiled Win32 helpers (`launcher/ZeroHookNative.cs`). Elevated DLL blocking, registry writes on user hives, Shader Cache cleanup, NVIDIA App edits, and auto-updates use handle-based symlink/junction/hardlink (`REG_LINK` / reparse) checks, admin-locked `%ProgramData%\ZeroHook` state/backups, strict GitHub HTTPS redirect validation, and SHA-256 verification before launching updated binaries. Read all three files before you run them.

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

ZeroHook does not collect or send personal data. When you open it, it asks GitHub (`api.github.com`) whether a newer release of this repository exists; nothing about you or your PC is sent. With **Install updates automatically** ticked, Auto-Run also asks GitHub at sign-in, at most every 12 hours. You can turn this off by unticking **Check for updates on start** (bottom right); ZeroHook then contacts GitHub only when you click **Check for updates** or let it download PresentMon. Updates are downloaded only from this repository's Releases, and only after you agree (or after you tick **Install updates automatically**). The PresentMon download is one file from Intel's own GitHub releases. Windows Errors only reads Windows' own logs and the mod logs in your game folders, on your PC. Bug reports and system scans are saved on your PC and are only shared if you send them yourself.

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
