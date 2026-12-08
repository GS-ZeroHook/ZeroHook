# ZeroHook Benchmarks

[← Back to README](README.md) · [Download the latest release](https://github.com/GS-ZeroHook/ZeroHook/releases/latest) · [Discord](https://discord.gg/ultraplace) · [Documentation](docs/ZeroHook-Documentation.pdf)

Each test was run without ZeroHook (Vanilla, left) and with ZeroHook (right): built-in game benchmarks, a CapFrameX capture and Task Manager at idle, from my own PCs and from ZeroHook users. One run each unless noted.

**Jump to a benchmark:**
- **My benchmarks:** [Windows at idle (9800X3D, 64 GB)](#windows-at-idle-ryzen-7-9800x3d-64-gb) · [Assassin's Creed Valhalla (4K)](#assassins-creed-valhalla-4k-rtx-5080) · [Shadow of the Tomb Raider (1080p)](#shadow-of-the-tomb-raider-1080p-rtx-5080) · [Shadow of the Tomb Raider (4K)](#shadow-of-the-tomb-raider-4k-rtx-5080) · [Avowed (4K, CapFrameX)](#avowed-4k-rtx-5080-capframex-capture) · [Black Myth: Wukong (4K Full RT)](#black-myth-wukong-4k-full-rt-rtx-5080) · [Windows at idle (16 GB laptop)](#windows-at-idle-16-gb-laptop)
- **User benchmarks:** [Assassin's Creed Shadows (4K, RTX 4090)](#assassins-creed-shadows-4k-rtx-4090) · [Assassin's Creed Shadows (1440p, RTX 4080)](#assassins-creed-shadows-1440p-rtx-4080) · [Windows at idle (32 GB PC)](#windows-at-idle-32-gb-pc)

---

## My benchmarks

### Windows at idle (Ryzen 7 9800X3D, 64 GB)

![Windows at idle over time chart: Vanilla vs ZeroHook across 16 snapshots](assets/benchmarks/windows-idle-9800x3d-64gb-timeline.png)

*Windows at idle over time across 16 unmodified Task Manager snapshots per run (`0:01:29`–`0:04:56` uptime, Ryzen 7 9800X3D + NVIDIA GeForce RTX, 64 GB of RAM).*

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

[↑ Top](#zerohook-benchmarks) · [← Back to README](README.md#benchmarks)

---

### Assassin's Creed Valhalla (4K, RTX 5080)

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

[↑ Top](#zerohook-benchmarks) · [← Back to README](README.md#benchmarks)

---

### Shadow of the Tomb Raider (1080p, RTX 5080)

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

[↑ Top](#zerohook-benchmarks) · [← Back to README](README.md#benchmarks)

---

### Shadow of the Tomb Raider (4K, RTX 5080)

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

[↑ Top](#zerohook-benchmarks) · [← Back to README](README.md#benchmarks)

---

### Avowed (4K, RTX 5080, CapFrameX capture)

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

[↑ Top](#zerohook-benchmarks) · [← Back to README](README.md#benchmarks)

---

### Black Myth: Wukong (4K Full RT, RTX 5080)

![Vanilla vs ZeroHook: Black Myth: Wukong, Ryzen 7 9800X3D + RTX 5080, 4K](assets/benchmarks/black-myth-wukong-9800x3d-rtx5080-2160p.jpg)

3840x2160, Cinematic preset, Full Ray Tracing High, DLSS 50, frame generation off, DirectX 12, borderless, using the [Ultra+ mod](https://theultraplace.com/). Ryzen 7 9800X3D, RTX 5080 (driver 621.35), Windows 11. Apps in the background: Steam, NVIDIA App, Discord. Heavily GPU-limited at 4K Full Ray Tracing, so FPS stays the same while blocking overlays and background GPU apps frees 1.3 GB of VRAM.

|                 | Vanilla | ZeroHook |        Difference |
|:----------------|--------:|---------:|------------------:|
| Average FPS     |      70 |       70 |              same |
| Low 5th FPS     |      58 |       58 |              same |
| Minimum FPS     |      54 |       55 |        +1 (+1.9%) |
| Maximum FPS     |      82 |       83 |        +1 (+1.2%) |
| Total VRAM used | 11.2 GB |   9.9 GB | -1.3 GB (-11.6%)  |

[↑ Top](#zerohook-benchmarks) · [← Back to README](README.md#benchmarks)

---

### Windows at idle (16 GB laptop)

![Vanilla vs ZeroHook: Windows at idle (Task Manager), Laptop, 16 GB DDR4-3200, AMD Radeon graphics](assets/benchmarks/windows-idle-laptop-16gb.jpg)

Task Manager's Memory page (16 GB DDR4-3200, AMD Radeon graphics). Cached memory fills up the longer Windows runs, so it depends on when each screenshot was taken.

|                                           | Vanilla | ZeroHook |        Difference |
|:------------------------------------------|--------:|---------:|------------------:|
| Memory in use (of 15.3 GB)                | 10.1 GB |   7.7 GB |  -2.4 GB (-23.8%) |
| Available                                 |  5.3 GB |   7.7 GB |  +2.4 GB (+45.3%) |
| Committed                                 | 12.0 GB |   8.7 GB |  -3.3 GB (-27.5%) |
| Paged pool                                |  453 MB |   364 MB |   -89 MB (-19.6%) |
| Non-paged pool                            |  437 MB |   401 MB |    -36 MB (-8.2%) |
| Cached                                    |  2.1 GB |   332 MB | depends on uptime |
| CPU use (at the moment of the screenshot) |     10% |       3% |         -7 points |

[↑ Top](#zerohook-benchmarks) · [← Back to README](README.md#benchmarks)

---

## User benchmarks

### Assassin's Creed Shadows (4K, RTX 4090)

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

[↑ Top](#zerohook-benchmarks) · [← Back to README](README.md#benchmarks)

---

### Assassin's Creed Shadows (1440p, RTX 4080)

*Note: $\textcolor{#D97706}{\textsf{with only a few of ZeroHook's blocks on}}$.*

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

[↑ Top](#zerohook-benchmarks) · [← Back to README](README.md#benchmarks)

---

### Windows at idle (32 GB PC)

![Vanilla vs ZeroHook: Windows at idle (Task Manager), PC with 32 GB of RAM](assets/benchmarks/windows-idle-32gb.jpg)

Benchmark by a ZeroHook user. Task Manager's CPU and Memory readings.

|                                           | Vanilla | ZeroHook |       Difference |
|:------------------------------------------|--------:|---------:|-----------------:|
| Memory in use (of 31.6 GB)                | 11.6 GB |   6.4 GB | -5.2 GB (-44.8%) |
| CPU use (at the moment of the screenshot) |      7% |       1% |        -6 points |

[↑ Top](#zerohook-benchmarks) · [← Back to README](README.md#benchmarks)
