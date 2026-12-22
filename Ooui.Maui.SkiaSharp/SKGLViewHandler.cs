using Microsoft.Maui;
using Ooui.Maui.Handlers;
using SkiaSharp;
using SkiaSharp.Views.Maui;

namespace Ooui.Maui.Skia;

/// <summary>
/// Renders SkiaSharp's <see cref="ISKGLView"/> (<c>SKGLView</c>) with WebGL: Skia draws on the GPU straight into the
/// canvas, and no pixels are copied. Without WebGL, or on a server, the same view draws on the CPU instead; its
/// <c>GRContext</c> is null then.
/// </summary>
public class SKGLViewHandler : SkiaViewHandler<ISKGLView>
{
    public static readonly IPropertyMapper<ISKGLView, SKGLViewHandler> Mapper =
        new PropertyMapper<ISKGLView, SKGLViewHandler>(OouiViewMapper.Mapper)
        {
            [nameof(ISKGLView.IgnorePixelScaling)] = MapIgnorePixelScaling,
            [nameof(ISKGLView.EnableTouchEvents)] = MapEnableTouchEvents,
            [nameof(ISKGLView.HasRenderLoop)] = MapHasRenderLoop,
        };

    public static readonly CommandMapper<ISKGLView, SKGLViewHandler> CommandMapper = new(OouiViewMapper.CommandMapper)
    {
        [nameof(ISKGLView.InvalidateSurface)] = MapInvalidateSurface,
    };

    const GRSurfaceOrigin origin = GRSurfaceOrigin.BottomLeft;

    BrowserGLContext? gl;
    bool glTried;

    public SKGLViewHandler() : base(Mapper, CommandMapper, null) { }

    /// <summary>True while this view draws on the GPU.</summary>
    public bool IsHardwareAccelerated => gl is not null;

    protected override void ConnectHandler(Canvas platformView)
    {
        base.ConnectHandler(platformView);
        platformView.AddEventListener("oouigllost", OnContextLost);
        platformView.AddEventListener("oouiglrestored", OnContextRestored);
    }

    protected override void DisconnectHandler(Canvas platformView)
    {
        platformView.RemoveEventListener("oouigllost", OnContextLost);
        platformView.RemoveEventListener("oouiglrestored", OnContextRestored);
        base.DisconnectHandler(platformView);
        glTried = false;
    }

    public static void MapInvalidateSurface(SKGLViewHandler handler, ISKGLView view, object? args) => handler.RequestFrame();

    public static void MapIgnorePixelScaling(SKGLViewHandler handler, ISKGLView view) => handler.RequestFrame();

    public static void MapHasRenderLoop(SKGLViewHandler handler, ISKGLView view)
    {
        if (view.HasRenderLoop)
            handler.RequestFrame();
    }

    public static void MapEnableTouchEvents(SKGLViewHandler handler, ISKGLView view)
    {
        if (handler.PlatformView is { } canvas)
            handler.ListenToTouch(canvas, view.EnableTouchEvents);
    }

    private protected override bool IgnoresPixelScaling => VirtualView.IgnorePixelScaling;
    private protected override void SizeChanged(SKSizeI size) => VirtualView.OnCanvasSizeChanged(size);
    private protected override void Touched(SKTouchEventArgs args) => VirtualView.OnTouch(args);

    private protected override void ReleaseSurface()
    {
        base.ReleaseSurface();
        if (gl is null || !OperatingSystem.IsBrowser())
            return;
        gl.Dispose();
        gl = null;
        VirtualView?.OnGRContextChanged(null);
    }

    private protected override void DrawFrame(Canvas canvas, SKImageInfo visible)
    {
        if (OperatingSystem.IsBrowser())
        {
            if (!glTried)
            {
                // Once: a canvas that has drawn with one kind of context cannot switch to the other.
                glTried = true;
                gl = BrowserGLContext.TryCreate(canvas);
                if (gl is not null)
                    VirtualView.OnGRContextChanged(gl.Context);
            }
            if (gl is not null)
            {
                if (gl.Begin(Info) is { } surface)
                {
                    var renderTarget = gl.RenderTarget!;
                    Paint(surface, target => VirtualView.OnPaintSurface(
                        new SKPaintGLSurfaceEventArgs(target, renderTarget, origin, visible, Info)));
                    gl.End();
                    Continue();
                }
                return;
            }
        }

        // The CPU has no render target. SkiaSharp's own views always pass one, but apps rarely look at it.
        DrawInMemory(canvas, surface => VirtualView.OnPaintSurface(
            new SKPaintGLSurfaceEventArgs(surface, null!, GRSurfaceOrigin.TopLeft, visible, Info)));
        Continue();
    }

    void Continue()
    {
        if (VirtualView.HasRenderLoop)
            RequestFrame();
    }

    // The browser can take the GPU away, for instance when the driver restarts. Nothing may be freed through it then.
    void OnContextLost(object? sender, TargetEventArgs args)
    {
        if (gl is null || !OperatingSystem.IsBrowser())
            return;
        gl.Abandon();
        VirtualView?.OnGRContextChanged(null);
    }

    void OnContextRestored(object? sender, TargetEventArgs args)
    {
        if (gl is null || !OperatingSystem.IsBrowser() || !gl.Restore())
            return;
        VirtualView?.OnGRContextChanged(gl.Context);
        RequestFrame();
    }
}
