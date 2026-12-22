# Ooui.Maui.SkiaSharp

SkiaSharp's `SKCanvasView` for Ooui.Maui (experimental).

```csharp
builder.UseMauiApp<App>().UseOoui().UseOouiSkiaSharp();   // in place of UseSkiaSharp()
```

- **WebAssembly:** Skia draws in the browser, and each frame is copied onto a `<canvas>` in one call. Add
  `SkiaSharp.NativeAssets.WebAssembly` to the app, build it with `Microsoft.NET.Sdk.WebAssembly` and install the
  `wasm-tools` workload. `PlatformSamples/SkiaWasm` is a complete app.
- **Server:** Skia draws on the server and each frame travels as a PNG. That suits charts and signatures, not games.
  Linux servers need `SkiaSharp.NativeAssets.Linux.NoDependencies`.

`PaintSurface` runs when the browser is about to paint. Call `InvalidateSurface()` inside it for a render loop.
`IgnorePixelScaling` and `EnableTouchEvents` (mouse, touch, pen, wheel) work.

Not supported yet: `SKGLView` (drawing is on the CPU) and SkiaSharp's image sources. Skia has no system fonts in the
browser: load a font with `SKTypeface.FromStream`.
