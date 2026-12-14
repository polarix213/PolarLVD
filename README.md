# PolarLVD

**PolarLVD** combines three projects: **L**arp ([LarpCity](https://github.com/larpcity/larp)), **V**Ictory and **D**arner. It's our own tuned build. It runs an Xbox Series title natively on Windows, using game files you supply yourself.

It's built on LarpCity `main` (11994ed), which itself comes from VIctory. On top of that, it adds the performance and stability work we did on our VIctory and Darner builds. All the credit for the base engine goes to the LarpCity and VIctory contributors. See [docs/LARPCITY-README.md](docs/LARPCITY-README.md) for the original README, documentation and credits.

**This repository contains no game files, code or assets.** You need your own copy of the game. It isn't affiliated with or endorsed by the game's developer or publisher.

## How to launch (plug and play)

1. Download **`PolarLVD-op10-FULL-win64.zip`** from [Releases](https://github.com/polarix213/PolarLVD/releases/latest) (not "Source code").
2. Unzip the `PolarLVD` folder anywhere outside Program Files.
3. Double-click **`PolarLVD Launcher.exe`**. It finds your unpacked game folder by itself (or **Browse** to the folder with `game_scarlett_master.exe`), shows your game version, and offers a **GTA VI - PolarLVD** icon on your desktop that starts the game directly.
4. Pick a mode (**Standard**, or **60 FPS** with DLSS frame generation on RTX 40/50) and press **PLAY**. On NVIDIA cards the first PLAY asks once for admin rights to raise the NVIDIA shader heap (prevents the `0x887A0005` crash after loading).

Saves, settings, shader cache, logs and save backups all stay inside the `PolarLVD` folder. In game: F10 settings, F9 fps panel, Alt+Enter fullscreen. You need your own copy of the game; none is included. The launcher isn't code-signed: if SmartScreen warns, click "More info" then "Run anyway" (source: `package/launcher/Launcher.cs`).

## Current release: op10

op10 = op9 + three shadow fixes from LarpCity `main` (below). The frame rates below were measured on op9; op10 changes only shadow shaders, so they should be about the same, but op10 hasn't been measured yet.

| PC | RTX 5060 8 GB, i7-14700F, 32 GB RAM, NVIDIA 621.40 |
|---|---|
| Game frame rate | **~30 fps** locked (median 30.0, mean 29.4–30.0) |
| Displayed | **~60 fps** with DLSS frame generation 2x |
| Dips | about 10% of samples below 28 fps (5th percentile ≈ 26) |

These numbers come from real play sessions (Dec 12–13 2026), not a synthetic benchmark.

Settings: `--console series-x --stream-budget 2800`, 1080p output, DLSS upscaler (preset K), DLSS frame generation 2x, `LARP_FRAME_RATE=30`, `LARP_PIPELINE_SKIP_UNTIL_MADE=1`, `LARP_PIPELINE_WAIT_MS=8`, `LARP_OPT_COPY_BATCH=0`, `LARP_SHARPENING=0.4`.

### What op9 changes compared with LarpCity

1. **`LARP_PIPELINE_SKIP_UNTIL_MADE=1`**: if a pipeline isn't ready during play, it's skipped until it has been built, so the game doesn't freeze.
2. **Shadow perf**: the `.take(64)` backward scan is replaced by an O(log n) `BufferIndex` segment tree (port of LarpCity PR 1969, author credited).
3. **Fence**: lock-free fast path, with `SetEvent` called outside the lock (port of LarpCity PR 2009).
4. **`LARP_NO_XINPUT=1`**: ignores XInput pads (for benchmarks).
5. The window title, the log, the F10 settings menu and its texts show PolarLVD.

### What op10 adds on top of op9

Three fixes picked from LarpCity `main` (authors credited in the commits):

1. **Squares of sunlight** (LarpCity #6164, #4602): new replacement for the sun shadow tile count. On an RTX 5060 the old count returned far too few tiles, so sunlight showed as flickering 16x16 squares on railings, docks and foliage.
2. **Local shadow blocks** (LarpCity #3958): the denoise records are counted on the ballot taken before the branch, so no record is lost per wave (grainy columns / square blocks in shadows).
3. **Ray start** (LarpCity #4871): negative TMin is clamped to 0 in seven hand-written ray-query replacements.

Internal names haven't changed, so existing setups keep working: the `LARP_*` variables, the `Larp\` folder and `settings.ini`. The setup guide in [docs/](docs/) still applies.

## Build

```
cargo build --release
```

To get `PolarLVD op10` in the title, set the environment variable `LARP_BUILD=op10` before building. The output is `target\release\larp.exe`; the release zip ships it as `PolarLVD.exe`. The replacement shaders are compiled into `target\shader-replace\` by the same build.

To make the plug-and-play package: copy the `package\` folder, put `PolarLVD.exe` and the whole `target\shader-replace\` tree in its `bin\`, and add the `dlss\`, `fsr\` and `D3D12\` runtime DLLs listed in `package\THIRD-PARTY.txt`.

## License

GPL-3.0-or-later, same as LarpCity (see [LICENSE](LICENSE)). The full source of every release is in this repository.
