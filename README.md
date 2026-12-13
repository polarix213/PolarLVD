# PolarLVD

**PolarLVD** combines three projects: **L**arp ([LarpCity](https://github.com/larpcity/larp)), **V**Ictory and **D**arner. It's our own tuned build. It runs an Xbox Series title natively on Windows, using game files you supply yourself.

It's built on LarpCity `main` (11994ed), which itself comes from VIctory. On top of that, it adds the performance and stability work we did on our VIctory and Darner builds. All the credit for the base engine goes to the LarpCity and VIctory contributors. See [docs/LARPCITY-README.md](docs/LARPCITY-README.md) for the original README, documentation and credits.

**This repository contains no game files, code or assets.** You need your own copy of the game. It isn't affiliated with or endorsed by the game's developer or publisher.

## Current release: op9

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
5. The window title and log show `PolarLVD op9`.

Internal names haven't changed, so existing setups keep working: the `LARP_*` variables, the `Larp\` folder and `settings.ini`. The setup guide in [docs/](docs/) still applies.

## Build

```
cargo build --release
```

To get `PolarLVD op9` in the title, set the environment variable `LARP_BUILD=op9` before building. The output is `target\release\larp.exe`; the release zip ships it as `PolarLVD.exe`.

## License

GPL-3.0-or-later, same as LarpCity (see [LICENSE](LICENSE)). The full source of every release is in this repository.
