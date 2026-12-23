using Microsoft.Maui.Hosting;
using SkiaSharp.Views.Maui.Controls;

namespace Ooui.Maui.Skia;

public static class OouiSkiaExtensions
{
    /// <summary>
    /// Renders SkiaSharp's <see cref="SKCanvasView"/> and <see cref="SKGLView"/> in the browser. Call it after <c>UseOoui()</c>, in place of
    /// SkiaSharp's own <c>UseSkiaSharp()</c>, whose handlers exist only for the native platforms.
    /// </summary>
    public static MauiAppBuilder UseOouiSkiaSharp(this MauiAppBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.ConfigureMauiHandlers(handlers =>
        {
            handlers.AddHandler<SKCanvasView, SKCanvasViewHandler>();
            handlers.AddHandler<SKGLView, SKGLViewHandler>();
        });
    }
}
