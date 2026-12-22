using System.Globalization;
using Microsoft.Maui;
using Microsoft.Maui.Graphics;
using Ooui.Maui.Handlers;
using SkiaSharp;
using SkiaSharp.Views.Maui;

namespace Ooui.Maui.Skia;

/// <summary>
/// Renders SkiaSharp's <see cref="ISKCanvasView"/> (<c>SKCanvasView</c>) on an HTML canvas. Skia draws into a
/// surface in memory at the browser's pixel ratio, and an <see cref="ISkiaPresenter"/> brings the frame to the page.
/// </summary>
/// <remarks>
/// The browser sets the pace. <c>InvalidateSurface()</c> asks it for a frame, and <c>PaintSurface</c> is raised when
/// the browser is about to paint, so any number of invalidations make one drawing. Calling
/// <c>InvalidateSurface()</c> from <c>PaintSurface</c> gives a render loop that rests while the tab is hidden.
/// </remarks>
public class SKCanvasViewHandler : OouiViewHandler<ISKCanvasView, Canvas>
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

    // On a server, frames, input and property changes can arrive on different threads.
    readonly object sync = new();
    readonly ISkiaPresenter presenter;
    SKSurface? surface;
    SKImageInfo info;
    SKSizeI reportedSize;
    double width, height, ratio = 1;
    bool framePending;
    bool touching;

    public SKCanvasViewHandler() : this(CreatePresenter()) { }

    /// <summary>Creates a handler with its own way to bring frames to the browser.</summary>
    public SKCanvasViewHandler(ISkiaPresenter presenter) : base(Mapper, CommandMapper) =>
        this.presenter = presenter ?? throw new ArgumentNullException(nameof(presenter));

    static ISkiaPresenter? browserPresenter;

    static ISkiaPresenter CreatePresenter() =>
        OperatingSystem.IsBrowser() ? browserPresenter ??= new BrowserSkiaPresenter() : new ImageSkiaPresenter();

    protected override Canvas CreatePlatformView()
    {
        var canvas = new Canvas { ClassName = "ooui-skia" };
        canvas.SetAttribute("role", "img");
        canvas.SetAttribute("data-ooui-skia", "true");
        canvas.Style["display"] = "block";
        canvas.Style["width"] = "100%";
        canvas.Style["height"] = "100%";
        canvas.Style["min-height"] = "1px";
        return canvas;
    }

    protected override void ConnectHandler(Canvas platformView)
    {
        base.ConnectHandler(platformView);
        platformView.AddEventListener("oouiresize", OnResized);
        platformView.AddEventListener("oouiskiaframe", OnFrame);
    }

    protected override void DisconnectHandler(Canvas platformView)
    {
        platformView.RemoveEventListener("oouiresize", OnResized);
        platformView.RemoveEventListener("oouiskiaframe", OnFrame);
        ListenToTouch(platformView, false);
        lock (sync)
        {
            surface?.Dispose();
            surface = null;
            framePending = false;
            width = height = 0;
        }
        base.DisconnectHandler(platformView);
    }

    // The canvas fills the box its parent gives it, and the browser reports the size.
    public override void PlatformArrange(Rect frame) { }

    public static void MapInvalidateSurface(SKCanvasViewHandler handler, ISKCanvasView view, object? args) => handler.RequestFrame();

    public static void MapIgnorePixelScaling(SKCanvasViewHandler handler, ISKCanvasView view) => handler.RequestFrame();

    public static void MapEnableTouchEvents(SKCanvasViewHandler handler, ISKCanvasView view)
    {
        if (handler.PlatformView is { } canvas)
            handler.ListenToTouch(canvas, view.EnableTouchEvents);
    }

    // ----- Drawing -----

    void RequestFrame()
    {
        lock (sync)
        {
            // Before the first size there is nothing to draw on; the size event asks for the first frame.
            if (framePending || width <= 0 || height <= 0 || PlatformView is null)
                return;
            framePending = true;
        }
        PlatformView.Call("oouiRequestFrame");
    }

    void TakeSize(TargetEventArgs args)
    {
        width = args.ClientWidth;
        height = args.ClientHeight;
        if (double.TryParse(args.GetString("devicePixelRatio"), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && value > 0)
            ratio = value;
    }

    void OnResized(object? sender, TargetEventArgs args)
    {
        lock (sync)
            TakeSize(args);
        RequestFrame();
    }

    void OnFrame(object? sender, TargetEventArgs args)
    {
        lock (sync)
        {
            // Cleared first: an InvalidateSurface() from PaintSurface asks for the next frame.
            framePending = false;
            TakeSize(args);
            Draw();
        }
    }

    void Draw()
    {
        if (PlatformView is not { } canvas || VirtualView is not { } view)
            return;
        var pixelWidth = (int)Math.Round(width * ratio);
        var pixelHeight = (int)Math.Round(height * ratio);
        if (pixelWidth <= 0 || pixelHeight <= 0)
            return;

        if (surface is null || info.Width != pixelWidth || info.Height != pixelHeight)
        {
            surface?.Dispose();
            info = new SKImageInfo(pixelWidth, pixelHeight, SKColorType.Rgba8888, SKAlphaType.Premul);
            surface = SKSurface.Create(info);
            if (surface is null)
                return;
        }

        // With IgnorePixelScaling the app draws in MAUI's units and the canvas scales, so the result stays sharp.
        var visible = view.IgnorePixelScaling ? new SKImageInfo((int)Math.Round(width), (int)Math.Round(height), info.ColorType, info.AlphaType) : info;
        var size = new SKSizeI(visible.Width, visible.Height);
        if (size != reportedSize)
        {
            reportedSize = size;
            view.OnCanvasSizeChanged(size);
        }

        // The surface is reused, but every frame starts clean.
        var skia = surface.Canvas;
        skia.Clear(SKColors.Transparent);
        var saved = skia.Save();
        if (view.IgnorePixelScaling)
            skia.Scale((float)ratio);
        try
        {
            view.OnPaintSurface(new SKPaintSurfaceEventArgs(surface, visible, info));
        }
        finally
        {
            skia.RestoreToCount(saved);
        }
        presenter.Present(canvas, surface, info);
    }

    // ----- Touch -----

    static readonly string[] touchEvents =
        ["pointerdown", "pointermove", "pointerup", "pointercancel", "mouseenter", "mouseleave", "wheel"];

    void ListenToTouch(Canvas canvas, bool listen)
    {
        if (listen == touching)
            return;
        touching = listen;
        foreach (var name in touchEvents)
        {
            var handler = TouchHandler(name);
            if (listen) canvas.AddEventListener(name, handler);
            else canvas.RemoveEventListener(name, handler);
        }
        // The page must not scroll or zoom under a finger that draws, or under the wheel.
        canvas.Style["touch-action"] = listen ? "none" : "auto";
        if (listen) canvas.SetAttribute("data-ooui-touch", "true");
        else canvas.RemoveAttribute("data-ooui-touch");
    }

    TargetEventHandler TouchHandler(string name) => name switch
    {
        "pointerdown" => OnPointerDown,
        "pointermove" => OnPointerMove,
        "pointerup" => OnPointerUp,
        "pointercancel" => OnPointerCancel,
        "mouseenter" => OnMouseEnter,
        "mouseleave" => OnMouseLeave,
        _ => OnWheel,
    };

    void OnPointerDown(object? sender, TargetEventArgs args)
    {
        // A press the app handles keeps its pointer when it leaves the canvas.
        if (Touch(SKTouchAction.Pressed, args, true) && args.PointerId >= 0)
            PlatformView.Call("setPointerCapture", args.PointerId);
    }

    void OnPointerMove(object? sender, TargetEventArgs args) => Touch(SKTouchAction.Moved, args, args.Buttons != 0);
    void OnPointerUp(object? sender, TargetEventArgs args) => Touch(SKTouchAction.Released, args, false);
    void OnPointerCancel(object? sender, TargetEventArgs args) => Touch(SKTouchAction.Cancelled, args, false);
    void OnMouseEnter(object? sender, TargetEventArgs args) => Touch(SKTouchAction.Entered, args, args.Buttons != 0);
    void OnMouseLeave(object? sender, TargetEventArgs args) => Touch(SKTouchAction.Exited, args, args.Buttons != 0);

    // The DOM counts down as positive, SkiaSharp up.
    void OnWheel(object? sender, TargetEventArgs args) =>
        Touch(SKTouchAction.WheelChanged, args, args.Buttons != 0, (int)Math.Round(-args.DeltaY));

    bool Touch(SKTouchAction action, TargetEventArgs args, bool inContact, int wheel = 0)
    {
        if (VirtualView is not { IsEnabled: true } view)
            return false;
        // Locations use the units the app draws in.
        var scale = view.IgnorePixelScaling ? 1 : ratio;
        var hasBox = args.Width > 0;
        var x = (hasBox ? args.ClientX - args.Left : args.OffsetX) * scale;
        var y = (hasBox ? args.ClientY - args.Top : args.OffsetY) * scale;
        var device = args.PointerType switch
        {
            "touch" => SKTouchDeviceType.Touch,
            "pen" => SKTouchDeviceType.Pen,
            _ => SKTouchDeviceType.Mouse,
        };
        var button = args.Button switch
        {
            0 => SKMouseButton.Left,
            1 => SKMouseButton.Middle,
            2 => SKMouseButton.Right,
            _ => SKMouseButton.Unknown,
        };
        _ = float.TryParse(args.GetString("pressure"), NumberStyles.Float, CultureInfo.InvariantCulture, out var pressure);
        var touch = new SKTouchEventArgs(args.PointerId, action, button, device, new SKPoint((float)x, (float)y), inContact, wheel, pressure);
        view.OnTouch(touch);
        return touch.Handled;
    }
}
