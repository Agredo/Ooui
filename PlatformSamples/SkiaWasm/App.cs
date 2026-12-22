using System.Diagnostics;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using SkiaSharp.Views.Maui;
using SkiaSharp.Views.Maui.Controls;

namespace SkiaWasm;

public class App : Application
{
    protected override Window CreateWindow(IActivationState? activationState) => new(new SwarmPage());
}

/// <summary>Moving sprites with a frame counter: MAUI controls from Ooui, the picture from Skia.</summary>
public class SwarmPage : ContentPage
{
    readonly Swarm swarm = new();
    readonly SKCanvasView view = new() { IgnorePixelScaling = true, EnableTouchEvents = true, AutomationId = "swarm" };
    readonly Label rate = new() { AutomationId = "rate", TextColor = Colors.White, VerticalOptions = LayoutOptions.Center, Text = "Starting" };
    readonly Stopwatch clock = Stopwatch.StartNew();
    double last, second, drawing;
    int frames;

    public SwarmPage()
    {
        Title = "Ooui with SkiaSharp";
        swarm.Resize(500);
        view.PaintSurface += OnPaint;
        view.Touch += (_, args) =>
        {
            if (args.ActionType == SKTouchAction.Pressed)
                swarm.Scatter(args.Location.X, args.Location.Y);
            args.Handled = true;
        };

        var bar = new HorizontalStackLayout { Spacing = 8, Padding = 10, BackgroundColor = Color.FromArgb("#101A20") };
        foreach (var count in new[] { 100, 500, 1000, 2000 })
        {
            var button = new Button { Text = count.ToString(), AutomationId = $"count-{count}" };
            button.Clicked += (_, _) => swarm.Resize(count);
            bar.Children.Add(button);
        }
        bar.Children.Add(rate);

        var grid = new Grid { RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star) } };
        grid.Children.Add(bar);
        grid.Children.Add(view);
        Grid.SetRow(view, 1);
        Content = grid;
    }

    void OnPaint(object? sender, SKPaintSurfaceEventArgs args)
    {
        var now = clock.Elapsed.TotalSeconds;
        swarm.Update(now - last, args.Info.Width, args.Info.Height);
        last = now;
        swarm.Draw(args.Surface.Canvas);
        drawing += clock.Elapsed.TotalSeconds - now;
        frames++;
        if (now - second >= 1)
        {
            rate.Text = $"{swarm.Count} sprites, {frames / (now - second):0} fps, {drawing / frames * 1000:0.0} ms per frame in C# and Skia";
            (second, frames, drawing) = (now, 0, 0);
        }
        view.InvalidateSurface();
    }
}
