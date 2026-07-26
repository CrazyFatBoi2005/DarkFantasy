# ASCII Renderer for Unity 6 URP

This package targets Unity `6000.5.4f1` and Universal Render Pipeline `17.5`. It provides one shared ASCII glyph shader for a URP full-screen camera effect and safe one-shot PNG/JPG processing.

## Runtime setup

1. Open the Universal Renderer asset used by the active Universal Render Pipeline Asset.
2. Choose **Add Renderer Feature > Full Screen Pass Renderer Feature**.
3. Set **Injection Point** to **After Rendering Post Processing**.
4. Enable **Fetch Color Buffer**. In URP 17.5 this is the setting that binds the camera color to `_BlitTexture` for this shader.
5. Leave **Requirements** at **None** unless another effect needs the listed inputs. Keep depth and stencil binding disabled.
6. Set **Pass Index** to `0`.
7. Add `AsciiRuntimeController` to one scene object.
8. Assign the Full Screen Pass Renderer Feature subasset to **Renderer Feature**, `Assets/AsciiRenderer/Materials/AsciiB1.mat` to **Material Template**, and `Assets/AsciiRenderer/Textures/ascii-glyph-atlas.png` to **Glyph Atlas**.

The controller clones the B1 material and owns that runtime clone. It assigns only the clone to the renderer feature, so scene tuning does not mutate the project material. Disabling or destroying the controller unassigns and destroys its clone. Missing assignments safely remove the owned material from the feature instead of leaving a black camera frame.

The revised visible B1 values are `Columns 64`, `Glyph Aspect 0.58`, `Luma Exposure 1.2`, `Gamma 0.65`, `Minimum Glyph Index 1`, `Local Contrast 0.2`, `Color Gain 2`, `Color Lift 0.12`, and background `#061018` (linear material values `0.0235, 0.0627, 0.0941`). Source color preservation is enabled. Index `1` prevents dark cells from collapsing to spaces, so the character grid remains recognizable at normal viewing size.

The material template keeps `_SOURCE_MAIN_TEX` disabled; the runtime pass reads `_BlitTexture`. The controller enables `_ASCII_LOCAL_CONTRAST` when Local Contrast is greater than zero. The fast variant samples camera color once per output fragment. The local-contrast variant samples the center plus four neighboring cell centers, then performs the same single atlas lookup and pure-ASCII composite. Set Local Contrast to `0` to select the compiled one-source-sample path.

## One-shot image processing

In the Editor, choose **Tools > ASCII Renderer > Process Image with B1**, select a PNG/JPG, then choose a `.png` output path.

Command line (PowerShell):

```powershell
$asciiEditor = 'C:\Program Files\Unity\Hub\Editor\6000.5.4f1\Editor\Unity.exe'
$asciiProject = (Resolve-Path '.\outputs\UnityAsciiRendererProject').Path
$asciiInput = 'C:\Images\input.jpg'
$asciiOutput = 'C:\Images\output-ascii.png'
& $asciiEditor -batchmode -quit -projectPath $asciiProject -executeMethod AsciiRenderer.Editor.AsciiImageProcessor.ProcessFromCommandLine -asciiInput $asciiInput -asciiOutput $asciiOutput
```

The processor accepts PNG, JPG, or JPEG input and always encodes PNG output. Input and output must resolve to different paths; source overwrite is rejected before rendering. Parent output directories are created as needed. The one-shot path temporarily enables `_SOURCE_MAIN_TEX` on its cloned material and does not alter the B1 asset.

The offline shader variant derives its grid from `_MainTex_TexelSize.zw`, not the Unity Editor window dimensions. This keeps the requested column count exact for arbitrary image sizes. The URP runtime variant uses `_ScaledScreenParams` so it follows the active camera target and dynamic resolution.

The Pinterest source JPG is not included as a standalone project asset. The validation comparison contains a reduced reference panel solely to audit the requested conversion. For your own processing, supply an input image at a path outside the archive, as shown above.

## 4K/144 profiling

Build a Development Player at `3840x2160`. Disable VSync and set `Application.targetFrameRate = 144` in your player bootstrap. Use the same URP asset, render scale, HDR state, and graphics API intended for release. After at least 300 warm-up frames, capture a representative run in the Unity Profiler GPU module (or RenderDoc), locate the `AsciiGlyph` pass, and record at least its median and 95th-percentile GPU duration. Also record GPU model and driver, graphics API, Unity `6000.5.4f1`, URP `17.5`, render scale, resolution, HDR/MSAA state, and player build type.

The design target is `<= 0.8 ms` for the pass at 4K/144, but performance is hardware-, driver-, API-, and project-dependent. There is no hardware-independent timing guarantee, and Editor or synthetic `Graphics.Blit` measurements are not definitive runtime camera-pass timings.

An exploratory Editor probe on an NVIDIA GeForce RTX 5060 Laptop GPU using Direct3D 11 measured raw amortized medians of `2.102 ms/blit` for the fast variant and `2.294 ms/blit` for the five-tap variant. The readback baseline was noisier than the batches, so baseline-corrected values were unusable; only the approximately `0.192 ms` relative overhead is informative. Profile a standalone URP Player before making a 4K/144 shipping decision.

## Validation artifacts

- `Validation/wizard-ascii-b1-visible.png`: revised 64-column output.
- `Validation/wizard-ascii-comparison.png`: original, obsolete 96-column output, revised output, and face crops.

The obsolete output is retained only to make the fixed grid-dimension bug and visual improvement auditable.
