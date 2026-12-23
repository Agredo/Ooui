using System.Diagnostics;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using SkiaSharp;
using SkiaSharp.Views.Maui;
using SkiaSharp.Views.Maui.Controls;

namespace SkiaWasm;

public class App : Application
{
    protected override Window CreateWindow(IActivationState? activationState) => new(new SwarmPage());
}

/// <summary>Moving sprites with a frame counter: MAUI controls from Ooui, the picture from Skia on the GPU or the CPU.</summary>
public class SwarmPage : ContentPage
{
    readonly Swarm swarm = new();
    readonly SKGLView gpu = new() { IgnorePixelScaling = true, EnableTouchEvents = true, HasRenderLoop = true, AutomationId = "gpu" };
    readonly SKCanvasView cpu = new() { IgnorePixelScaling = true, EnableTouchEvents = true, AutomationId = "cpu" };
    readonly Grid stage = new();
    readonly Label rate = new() { AutomationId = "rate", TextColor = Colors.White, VerticalOptions = LayoutOptions.Center, Text = "Starting" };
    readonly Stopwatch clock = Stopwatch.StartNew();
    double last, second, drawing;
    int frames;

    public SwarmPage()
    {
        Title = "Ooui with SkiaSharp";
        swarm.Resize(500);
        gpu.PaintSurface += (_, args) => Paint(args.Surface.Canvas, args.Info, gpu.GRContext is null ? "no WebGL, CPU" : "GPU");
        cpu.PaintSurface += (_, args) =>
        {
            Paint(args.Surface.Canvas, args.Info, "CPU");
            cpu.InvalidateSurface();
        };
        gpu.Touch += OnTouch;
        cpu.Touch += OnTouch;

        var bar = new HorizontalStackLayout { Spacing = 8, Padding = 10, BackgroundColor = Color.FromArgb("#101A20") };
        AddButton(bar, "GPU", "use-gpu", () => Show(gpu));
        AddButton(bar, "CPU", "use-cpu", () => Show(cpu));
        foreach (var count in new[] { 500, 2000, 5000, 10000 })
            AddButton(bar, count.ToString(), $"count-{count}", () => swarm.Resize(count));
        bar.Children.Add(rate);

        var grid = new Grid { RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star) } };
        grid.Children.Add(bar);
        grid.Children.Add(stage);
        Grid.SetRow(stage, 1);
        Content = grid;
        Show(gpu);
    }

    static void AddButton(HorizontalStackLayout bar, string text, string id, Action clicked)
    {
        var button = new Button { Text = text, AutomationId = id };
        button.Clicked += (_, _) => clicked();
        bar.Children.Add(button);
    }

    // The view that is off the page has no size, so its loop stops by itself.
    void Show(View view)
    {
        if (stage.Children.Contains(view))
            return;
        stage.Children.Clear();
        stage.Children.Add(view);
    }

    void OnTouch(object? sender, SKTouchEventArgs args)
    {
        if (args.ActionType == SKTouchAction.Pressed)
            swarm.Scatter(args.Location.X, args.Location.Y);
        args.Handled = true;
    }

    void Paint(SKCanvas canvas, SKImageInfo info, string renderer)
    {
        var now = clock.Elapsed.TotalSeconds;
        swarm.Update(now - last, info.Width, info.Height);
        last = now;
        swarm.Draw(canvas);
        drawing += clock.Elapsed.TotalSeconds - now;
        frames++;
        if (now - second >= 1)
        {
            rate.Text = $"{renderer}: {swarm.Count} sprites, {frames / (now - second):0} fps, {drawing / frames * 1000:0.0} ms per frame in C#";
            (second, frames, drawing) = (now, 0, 0);
        }
    }
}
