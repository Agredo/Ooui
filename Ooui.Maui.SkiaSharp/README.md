# Ooui.Maui.SkiaSharp

SkiaSharp's `SKCanvasView` and `SKGLView` for Ooui.Maui (experimental).

```csharp
builder.UseMauiApp<App>().UseOoui().UseOouiSkiaSharp();   // in place of UseSkiaSharp()
```

| View | WebAssembly | Server |
|---|---|---|
| `SKGLView` | Skia draws on the GPU with WebGL 2 (or 1), without copying pixels. Falls back to the CPU without WebGL. | CPU, frames as PNG |
| `SKCanvasView` | Skia draws on the CPU, and each frame is copied onto the canvas | CPU, frames as PNG |

- **WebAssembly:** add `SkiaSharp.NativeAssets.WebAssembly` to the app, build it with `Microsoft.NET.Sdk.WebAssembly`
  and install the `wasm-tools` workload. `PlatformSamples/SkiaWasm` is a complete app. An app that references this
  project instead of the package also imports `buildTransitive/Ooui.Maui.SkiaSharp.props`.
- **Server:** suits charts and signatures, not games. Linux servers need `SkiaSharp.NativeAssets.Linux.NoDependencies`.

`PaintSurface` runs when the browser is about to paint. For an animation set `HasRenderLoop` on `SKGLView`, or call
`InvalidateSurface()` inside `PaintSurface`. `IgnorePixelScaling` and `EnableTouchEvents` (mouse, touch, pen, wheel) work.

`SKGLView.GRContext` is null while the view draws on the CPU and after the browser took the GPU away. Every `SKGLView`
has its own WebGL context, and browsers allow about 16 of them on a page: use `SKCanvasView` for many small drawings.

Not supported yet: SkiaSharp's image sources. Skia has no system fonts in the browser: load one with `SKTypeface.FromStream`.

## Origin

`AgredoApplication.Ooui.Maui.SkiaSharp` belongs to a [fork](https://github.com/Agredo/Ooui) of [Ooui](https://github.com/praeclarum/Ooui) by Frank A. Krueger ([praeclarum](https://github.com/praeclarum)). Namespaces and assembly names carry no prefix. MIT, Copyright (c) Krueger Systems, Inc.
