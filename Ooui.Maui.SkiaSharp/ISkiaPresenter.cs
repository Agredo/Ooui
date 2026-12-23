using SkiaSharp;

namespace Ooui.Maui.Skia;

/// <summary>Brings a finished frame from Skia's surface to the canvas in the browser.</summary>
public interface ISkiaPresenter
{
    /// <summary>Shows the surface on the canvas. The surface is reused for the next frame, so nothing may keep it.</summary>
    void Present(Canvas canvas, SKSurface surface, SKImageInfo info);
}

/// <summary>
/// Sends each frame as an encoded image through Ooui's messages. It works wherever Ooui works, a server included,
/// and suits charts, signatures and other drawings that change now and then. It is not meant for games.
/// </summary>
public sealed class ImageSkiaPresenter : ISkiaPresenter
{
    public void Present(Canvas canvas, SKSurface surface, SKImageInfo info)
    {
        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        if (data is null)
            return;
        canvas.Call("oouiShowImage", "data:image/png;base64," + Convert.ToBase64String(data.ToArray()), info.Width, info.Height);
    }
}
