using Microsoft.Maui;
using Ooui.Maui.Handlers;
using SkiaSharp;
using SkiaSharp.Views.Maui;

namespace Ooui.Maui.Skia;

/// <summary>
/// Renders SkiaSharp's <see cref="ISKCanvasView"/> (<c>SKCanvasView</c>) on an HTML canvas. Skia draws into a
/// surface in memory at the browser's pixel ratio, and an <see cref="ISkiaPresenter"/> brings the frame to the page.
/// </summary>
public class SKCanvasViewHandler : SkiaViewHandler<ISKCanvasView>
{
    public static readonly IPropertyMapper<ISKCanvasView, SKCanvasViewHandler> Mapper =
        new PropertyMapper<ISKCanvasView, SKCanvasViewHandler>(OouiViewMapper.Mapper)
        {
            [nameof(ISKCanvasView.IgnorePixelScaling)] = MapIgnorePixelScaling,
            [nameof(ISKCanvasView.EnableTouchEvents)] = MapEnableTouchEvents,
        };

    public static readonly CommandMapper<ISKCanvasView, SKCanvasViewHandler> CommandMapper = new(OouiViewMapper.CommandMapper)
    {
        [nameof(ISKCanvasView.InvalidateSurface)] = MapInvalidateSurface,
    };

    public SKCanvasViewHandler() : base(Mapper, CommandMapper, null) { }

    /// <summary>Creates a handler with its own way to bring frames to the browser.</summary>
    public SKCanvasViewHandler(ISkiaPresenter presenter)
        : base(Mapper, CommandMapper, presenter ?? throw new ArgumentNullException(nameof(presenter))) { }

    public static void MapInvalidateSurface(SKCanvasViewHandler handler, ISKCanvasView view, object? args) => handler.RequestFrame();

    public static void MapIgnorePixelScaling(SKCanvasViewHandler handler, ISKCanvasView view) => handler.RequestFrame();

    public static void MapEnableTouchEvents(SKCanvasViewHandler handler, ISKCanvasView view)
    {
        if (handler.PlatformView is { } canvas)
            handler.ListenToTouch(canvas, view.EnableTouchEvents);
    }

    private protected override bool IgnoresPixelScaling => VirtualView.IgnorePixelScaling;
    private protected override void SizeChanged(SKSizeI size) => VirtualView.OnCanvasSizeChanged(size);
    private protected override void Touched(SKTouchEventArgs args) => VirtualView.OnTouch(args);

    private protected override void DrawFrame(Canvas canvas, SKImageInfo visible) =>
        DrawInMemory(canvas, surface => VirtualView.OnPaintSurface(new SKPaintSurfaceEventArgs(surface, visible, Info)));
}
