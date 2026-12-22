using SkiaSharp;

namespace SkiaWasm;

/// <summary>A crowd of little creatures wandering about. It knows nothing of MAUI, so it can move to a game.</summary>
public sealed class Swarm : IDisposable
{
    const int Cell = 48, Kinds = 6, Frames = 4;

    readonly record struct Shape(SKColor Body, SKColor Dark, int Horns, bool Tail);

    static readonly Shape[] shapes =
    [
        new(new(0xFF7FC8A9), new(0xFF35705A), 2, false),
        new(new(0xFFF2A65A), new(0xFF8F4A1D), 1, true),
        new(new(0xFF8AA6E8), new(0xFF38508F), 3, false),
        new(new(0xFFE08BB4), new(0xFF85345C), 0, true),
        new(new(0xFFD9CF6B), new(0xFF7A6E1E), 2, true),
        new(new(0xFFB59AE0), new(0xFF573A87), 1, false),
    ];

    struct Creature
    {
        public float X, Y, SpeedX, SpeedY, Phase;
        public int Kind;
    }

    static readonly SKSamplingOptions sampling = new(SKFilterMode.Nearest);
    readonly SKImage atlas = DrawAtlas();
    readonly Random random = new(7);
    Creature[] creatures = [];
    double carried;

    public int Count => creatures.Length;

    public void Resize(int count)
    {
        creatures = new Creature[count];
        for (var i = 0; i < count; i++)
        {
            var angle = random.NextSingle() * MathF.Tau;
            var speed = 30 + random.NextSingle() * 60;
            creatures[i] = new Creature
            {
                X = random.NextSingle(), Y = random.NextSingle(), Kind = i % Kinds, Phase = random.NextSingle() * Frames,
                SpeedX = MathF.Cos(angle) * speed, SpeedY = MathF.Sin(angle) * speed,
            };
        }
        placed = false;
    }

    bool placed;

    /// <summary>Moves the swarm in fixed steps, so it behaves the same at every frame rate.</summary>
    public void Update(double seconds, float width, float height)
    {
        if (!placed)
        {
            for (var i = 0; i < creatures.Length; i++)
            {
                creatures[i].X *= width;
                creatures[i].Y *= height;
            }
            placed = true;
        }
        const float step = 1 / 60f;
        // After a pause (a hidden tab) the swarm goes on where it was instead of catching up.
        carried = Math.Min(carried + seconds, 0.1);
        for (; carried >= step; carried -= step)
        {
            for (var i = 0; i < creatures.Length; i++)
            {
                ref var c = ref creatures[i];
                c.X += c.SpeedX * step;
                c.Y += c.SpeedY * step;
                c.Phase = (c.Phase + step * 8) % Frames;
                if (c.X < 0) { c.X = 0; c.SpeedX = MathF.Abs(c.SpeedX); }
                if (c.X > width) { c.X = width; c.SpeedX = -MathF.Abs(c.SpeedX); }
                if (c.Y < 0) { c.Y = 0; c.SpeedY = MathF.Abs(c.SpeedY); }
                if (c.Y > height) { c.Y = height; c.SpeedY = -MathF.Abs(c.SpeedY); }
            }
        }
    }

    public void Scatter(float x, float y)
    {
        for (var i = 0; i < creatures.Length; i++)
        {
            ref var c = ref creatures[i];
            float dx = c.X - x, dy = c.Y - y, distance = MathF.Sqrt(dx * dx + dy * dy);
            if (distance is > 0 and < 140)
            {
                c.SpeedX = dx / distance * 140;
                c.SpeedY = dy / distance * 140;
            }
        }
    }

    public void Draw(SKCanvas canvas)
    {
        canvas.Clear(new SKColor(0xFF1B2A33));
        foreach (ref readonly var c in creatures.AsSpan())
        {
            var source = SKRect.Create((int)c.Phase % Frames * Cell, c.Kind * Cell, Cell, Cell);
            canvas.DrawImage(atlas, source, SKRect.Create(MathF.Round(c.X) - Cell / 2, MathF.Round(c.Y) - Cell / 2, Cell, Cell), sampling);
        }
    }

    // One sheet for all creatures: a row per kind, a column per frame of the hop.
    static SKImage DrawAtlas()
    {
        using var surface = SKSurface.Create(new SKImageInfo(Cell * Frames, Cell * Kinds, SKColorType.Rgba8888, SKAlphaType.Premul));
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);
        using var paint = new SKPaint { IsAntialias = true };
        for (var kind = 0; kind < Kinds; kind++)
        {
            var shape = shapes[kind];
            for (var frame = 0; frame < Frames; frame++)
            {
                float x = frame * Cell + Cell / 2f, floor = kind * Cell + 42;
                var hop = MathF.Sin(frame * MathF.PI / Frames) * 6;
                var squash = frame == 0 ? 2 : 0;
                var y = floor - 13 - hop;
                paint.Color = new SKColor(0, 0, 0, 70);
                canvas.DrawOval(x, floor, 12 - hop / 2, 3, paint);
                paint.Color = shape.Dark;
                if (shape.Tail)
                    canvas.DrawCircle(x - 15, y + 4, 5, paint);
                for (var horn = 0; horn < shape.Horns; horn++)
                    canvas.DrawOval(x + (horn - (shape.Horns - 1) / 2f) * 9, y - 12 + squash, 3, 7, paint);
                canvas.DrawOval(x, y, 15 + squash, 13 - squash, paint);
                paint.Color = shape.Body;
                canvas.DrawOval(x, y - 1, 13 + squash, 11 - squash, paint);
                paint.Color = SKColors.White;
                canvas.DrawCircle(x + 5, y - 2, 4, paint);
                paint.Color = new SKColor(0xFF20262B);
                canvas.DrawCircle(x + 6, y - 2, 2, paint);
            }
        }
        return surface.Snapshot();
    }

    public void Dispose() => atlas.Dispose();
}
