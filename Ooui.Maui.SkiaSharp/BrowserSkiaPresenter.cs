using System.Runtime.InteropServices;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using SkiaSharp;

namespace Ooui.Maui.Skia;

/// <summary>
/// Copies a frame from WebAssembly memory onto the canvas in one call, without JSON or encoding in between.
/// </summary>
[SupportedOSPlatform("browser")]
public sealed partial class BrowserSkiaPresenter : ISkiaPresenter
{
    // The browser runtime has one thread and the page copies the pixels during the call: one buffer serves every view.
    byte[] pixels = [];

    public void Present(Canvas canvas, SKSurface surface, SKImageInfo info)
    {
        var length = info.Width * info.Height * 4;
        if (pixels.Length < length)
            pixels = new byte[length];

        // Skia draws fastest into premultiplied pixels; a canvas's ImageData is not premultiplied.
        var target = new SKImageInfo(info.Width, info.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            if (!surface.ReadPixels(target, handle.AddrOfPinnedObject(), info.Width * 4, 0, 0))
                return;
        }
        finally
        {
            handle.Free();
        }
        PresentPixels(canvas.Id, pixels.AsSpan(0, length), info.Width, info.Height);
    }

    [JSImport("globalThis.oouiWasm.presentPixels")]
    private static partial void PresentPixels(string id, [JSMarshalAs<JSType.MemoryView>] Span<byte> pixels, int width, int height);
}
