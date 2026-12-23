using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Hosting;
using Microsoft.Maui.Hosting;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;
using Ooui.Maui.Skia;
using SkiaSharp;
using SkiaSharp.Views.Maui;
using SkiaSharp.Views.Maui.Controls;

namespace Ooui.Maui.SkiaSharpTests;

[TestClass]
public sealed class SKCanvasViewTests
{
    static MauiApp app = null!;

    [ClassInitialize]
    public static void Initialize(TestContext context) =>
        app = MauiApp.CreateBuilder().UseMauiApp<Application>().UseOoui().UseOouiSkiaSharp().Build();

    readonly List<Message> calls = [];

    Canvas Render(View view)
    {
        var canvas = (Canvas)view.ToOouiElement(new MauiContext(app.Services));
        canvas.MessageSent += message =>
        {
            if (message.MessageType == MessageType.Call)
                calls.Add(message);
        };
        return canvas;
    }

    int Calls(string name) => calls.Count(message => message.Key == name);

    static void Send(Element element, string name, object value) => element.Receive(Message.Event(element.Id, name, value));

    static JObject Size(double width, double height, double ratio) => new(
        new JProperty("clientWidth", width), new JProperty("clientHeight", height), new JProperty("devicePixelRatio", ratio));

    static JObject Pointer(double x, double y, int buttons = 1) => new(
        new JProperty("offsetX", 0.0), new JProperty("offsetY", 0.0),
        new JProperty("clientX", x + 100), new JProperty("clientY", y + 50),
        new JProperty("left", 100.0), new JProperty("top", 50.0), new JProperty("width", 200.0), new JProperty("height", 100.0),
        new JProperty("pointerType", "touch"), new JProperty("pointerId", 7),
        new JProperty("button", 0), new JProperty("buttons", buttons), new JProperty("pressure", 0.5));

    [TestMethod]
    public void ItDrawsAtThePixelRatioWhenTheBrowserGivesAFrame()
    {
        var view = new SKCanvasView();
        var sizes = new List<SKSizeI>();
        view.PaintSurface += (_, args) =>
        {
            sizes.Add(new SKSizeI(args.Info.Width, args.Info.Height));
            args.Surface.Canvas.Clear(SKColors.Red);
        };
        var canvas = Render(view);

        view.InvalidateSurface();
        Assert.AreEqual(0, Calls("oouiRequestFrame"), "no size yet, nothing to draw on");

        Send(canvas, "oouiresize", Size(200, 100, 2));
        Assert.AreEqual(1, Calls("oouiRequestFrame"));
        Assert.AreEqual(0, sizes.Count, "the browser sets the pace");

        Send(canvas, "oouiskiaframe", Size(200, 100, 2));
        CollectionAssert.AreEqual(new[] { new SKSizeI(400, 200) }, sizes);
        Assert.AreEqual(new SKSizeI(400, 200), new SKSizeI((int)view.CanvasSize.Width, (int)view.CanvasSize.Height));
        Assert.AreEqual(1, Calls("oouiShowImage"), "a server sends the frame as an image");
    }

    [TestMethod]
    public void ManyInvalidationsAskForOneFrame()
    {
        var view = new SKCanvasView();
        var paints = 0;
        view.PaintSurface += (_, _) => paints++;
        var canvas = Render(view);
        Send(canvas, "oouiresize", Size(200, 100, 1));
        for (var i = 0; i < 10; i++)
            view.InvalidateSurface();
        Assert.AreEqual(1, Calls("oouiRequestFrame"));
        Send(canvas, "oouiskiaframe", Size(200, 100, 1));
        Assert.AreEqual(1, paints);
    }

    [TestMethod]
    public void InvalidatingWhilePaintingKeepsTheLoopRunning()
    {
        var view = new SKCanvasView();
        view.PaintSurface += (_, _) => view.InvalidateSurface();
        var canvas = Render(view);
        Send(canvas, "oouiresize", Size(200, 100, 1));
        for (var i = 0; i < 3; i++)
            Send(canvas, "oouiskiaframe", Size(200, 100, 1));
        Assert.AreEqual(4, Calls("oouiRequestFrame"));
    }

    [TestMethod]
    public void IgnorePixelScalingDrawsInViewUnitsAtFullResolution()
    {
        var view = new SKCanvasView { IgnorePixelScaling = true };
        SKImageInfo info = default, raw = default;
        view.PaintSurface += (_, args) => (info, raw) = (args.Info, args.RawInfo);
        var canvas = Render(view);
        Send(canvas, "oouiresize", Size(200, 100, 2));
        Send(canvas, "oouiskiaframe", Size(200, 100, 2));
        Assert.AreEqual(200, info.Width);
        Assert.AreEqual(400, raw.Width);
    }

    [TestMethod]
    public void TouchesArriveInPixelsAndAHandledPressCapturesThePointer()
    {
        var view = new SKCanvasView { EnableTouchEvents = true };
        var seen = new List<string>();
        view.Touch += (_, args) =>
        {
            seen.Add($"{args.ActionType} {args.Location.X},{args.Location.Y} {args.InContact} {args.DeviceType} {args.Id}");
            args.Handled = true;
        };
        var canvas = Render(view);
        Send(canvas, "oouiresize", Size(200, 100, 2));

        Send(canvas, "pointerdown", Pointer(10, 20));
        Send(canvas, "pointermove", Pointer(30, 20));
        Send(canvas, "pointerup", Pointer(30, 20, 0));
        CollectionAssert.AreEqual(new[]
        {
            "Pressed 20,40 True Touch 7", "Moved 60,40 True Touch 7", "Released 60,40 False Touch 7",
        }, seen);
        Assert.AreEqual(1, Calls("setPointerCapture"));

        view.EnableTouchEvents = false;
        Send(canvas, "pointerdown", Pointer(10, 20));
        Assert.AreEqual(3, seen.Count);
    }

    [TestMethod]
    public void WithoutWebGLTheGpuViewDrawsOnTheCpu()
    {
        var view = new SKGLView();
        var sizes = new List<SKSizeI>();
        view.PaintSurface += (_, args) => sizes.Add(new SKSizeI(args.Info.Width, args.Info.Height));
        var canvas = Render(view);
        Send(canvas, "oouiresize", Size(200, 100, 2));
        Send(canvas, "oouiskiaframe", Size(200, 100, 2));
        CollectionAssert.AreEqual(new[] { new SKSizeI(400, 200) }, sizes);
        Assert.AreEqual(1, Calls("oouiShowImage"));
        Assert.AreEqual(1, Calls("oouiRequestFrame"), "no render loop, no further frame");
        Assert.AreEqual(true, view.GRContext is null);
    }

    [TestMethod]
    public void AViewThatComesBackToThePageDrawsAgain()
    {
        var view = new SKCanvasView();
        var paints = 0;
        view.PaintSurface += (_, _) => { paints++; view.InvalidateSurface(); };
        var canvas = Render(view);
        Send(canvas, "oouiresize", Size(200, 100, 1));
        Send(canvas, "oouiskiaframe", Size(200, 100, 1));
        var asked = Calls("oouiRequestFrame");

        // Off the page, the frame it asked for is lost. Back on it, the browser reports the size.
        Send(canvas, "oouiresize", Size(200, 100, 1));
        Assert.AreEqual(asked + 1, Calls("oouiRequestFrame"));
        Send(canvas, "oouiskiaframe", Size(200, 100, 1));
        Assert.AreEqual(2, paints);
    }
}
