# Wind GPU comparison — 2026-11-11

Two native FrameTimingManager runs in the live FranksConveyor Editor, Apple M5 Pro / Metal. Same fixed camera per run at (0,0.60,-36), looking toward the house. Game View 3024x1576, gameplay world target 398x224. TimeScale 0 and a fixed shader gust time per run. User controller fields were not modified. Short warmup (45 frames) after each switch; four blocks ON/OFF/OFF/ON, 90 valid unique GPU timing samples per block.

| Run | Wind on median | Wind bypass median | Difference |
|---|---:|---:|---:|
| 1 | 12.922 ms | 12.833 ms | +0.089 ms / 0.69% |
| 2 | 11.796 ms | 11.604 ms | +0.192 ms / 1.65% |

DF_WIND_BYPASS is a compiled shader variant. It removes the wind offset and normal adjustment expressions from vegetation, and gust/offset expressions from grass; it does not change Strength. Both variants retain the same geometry, grass silhouette clipping, light setup and pixel resolution. Player frame timing stats were temporarily enabled and restored to false; keyword and shader gust globals restored; Play Mode exited.

Raw data and metadata: output/wind-gpu/run1 and run2. Each run includes 180 samples per mode. The editor baseline drift and frame-to-frame spread are greater than the observed difference: do not claim a precise stable production percentage or FPS improvement. This is not a standalone build benchmark, nor a full map survey. No GPU results for higher world resolution are implied.
