using BrickBreaker.Core.Game;
using BrickBreaker.Core.Models;
using BrickBreaker.Services;

namespace BrickBreaker.Drawing;

/// <summary>
/// Draws the game onto a GraphicsView. It only READS the engine - it never changes
/// game state. GamePage calls GraphicsView.Invalidate() every frame, which makes
/// MAUI call Draw().
///
/// Scaling: the engine world is always 480 x 720. We work out the biggest scale
/// that fits the view, centre it, and then draw everything in world units.
/// The same Scale/Offset values are used by GamePage to convert a touch position
/// back into world units.
/// </summary>
public sealed class GameDrawable : IDrawable
{
    private static readonly Color DarkPage = Color.FromArgb("#0B0820");
    private static readonly Color LightPage = Color.FromArgb("#DCD8EE");
    private static readonly Color DarkFieldTop = Color.FromArgb("#221A52");
    private static readonly Color DarkFieldBottom = Color.FromArgb("#0F0B26");
    private static readonly Color LightFieldTop = Color.FromArgb("#FFFFFF");
    private static readonly Color LightFieldBottom = Color.FromArgb("#E9E5F8");
    private static readonly Color PaddleColor = Color.FromArgb("#6C4DF6");
    private static readonly Color PaddleWideColor = Color.FromArgb("#3DB7FF");
    private static readonly Color SteelColor = Color.FromArgb("#9AA3B5");
    private static readonly Color UnbreakableColor = Color.FromArgb("#4A4760");
    private static readonly Color ExplosiveColor = Color.FromArgb("#FF6B1A");
    private static readonly Color SlowColor = Color.FromArgb("#00E5FF");

    private readonly Random _random = new();

    public GameEngine? Engine { get; set; }
    public BrickPalette Palette { get; set; } = BrickPalette.Classic;
    public bool ShowBallTrail { get; set; } = true;
    public bool ReducedMotion { get; set; }

    // Calculated every frame; read by GamePage for input and the paddle image.
    public float Scale { get; private set; } = 1f;
    public float OffsetX { get; private set; }
    public float OffsetY { get; private set; }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        bool dark = ThemeService.IsDark;
        canvas.FillColor = dark ? DarkPage : LightPage;
        canvas.FillRectangle(dirtyRect);

        var engine = Engine;
        if (engine is null || dirtyRect.Width <= 0 || dirtyRect.Height <= 0) return;

        Scale = Math.Min(dirtyRect.Width / GameEngine.WorldWidth, dirtyRect.Height / GameEngine.WorldHeight);
        OffsetX = (dirtyRect.Width - GameEngine.WorldWidth * Scale) / 2f;
        OffsetY = (dirtyRect.Height - GameEngine.WorldHeight * Scale) / 2f;

        // Screen shake after explosions / losing a life
        float shakeX = 0, shakeY = 0;
        if (!ReducedMotion && engine.ShakeTimeLeft > 0)
        {
            float strength = 7f * Math.Min(1f, engine.ShakeTimeLeft / 0.35f);
            shakeX = ((float)_random.NextDouble() * 2 - 1) * strength;
            shakeY = ((float)_random.NextDouble() * 2 - 1) * strength;
        }

        canvas.SaveState();
        canvas.Translate(OffsetX + shakeX * Scale, OffsetY + shakeY * Scale);
        canvas.Scale(Scale, Scale);

        DrawField(canvas, engine, dark);
        DrawBricks(canvas, engine, dark);
        DrawPowerUps(canvas, engine);
        DrawPaddle(canvas, engine);
        DrawBalls(canvas, engine);
        if (!ReducedMotion) DrawParticles(canvas, engine);
        DrawDamageFlash(canvas, engine);

        canvas.RestoreState();
    }

    private static void DrawField(ICanvas canvas, GameEngine engine, bool dark)
    {
        var rect = new RectF(0, 0, GameEngine.WorldWidth, GameEngine.WorldHeight);
        var paint = new LinearGradientPaint
        {
            StartColor = dark ? DarkFieldTop : LightFieldTop,
            EndColor = dark ? DarkFieldBottom : LightFieldBottom,
            StartPoint = new Point(0, 0),
            EndPoint = new Point(0, 1)
        };
        canvas.SetFillPaint(paint, rect);
        canvas.FillRoundedRectangle(rect, 14);

        // Cyan tint while slow motion is active
        if (engine.SlowMotionTimeLeft > 0)
        {
            canvas.FillColor = SlowColor.WithAlpha(0.07f);
            canvas.FillRoundedRectangle(rect, 14);
        }

        canvas.StrokeColor = dark ? Color.FromArgb("#3A3170") : Color.FromArgb("#C9C2EA");
        canvas.StrokeSize = 2;
        canvas.DrawRoundedRectangle(rect, 14);
    }

    private void DrawBricks(ICanvas canvas, GameEngine engine, bool dark)
    {
        foreach (var brick in engine.Bricks)
        {
            if (brick.IsDestroyed) continue;
            Box b = brick.Bounds;

            Color color = brick.Type switch
            {
                BrickType.Unbreakable => UnbreakableColor,
                BrickType.Steel => SteelColor,
                BrickType.Explosive => ExplosiveColor,
                _ => BrickPalettes.ForRow(Palette, brick.Row)
            };

            // Damaged bricks get paler so the player can see they've been hit.
            if (brick.MaxHits > 1 && brick.HitsRemaining < brick.MaxHits)
            {
                float damage = 1f - (float)brick.HitsRemaining / brick.MaxHits;
                color = BrickPalettes.Mix(color, dark ? Colors.Black : Colors.White, damage * 0.55f);
            }

            // Flash white when hit
            if (brick.FlashTimeLeft > 0)
                color = BrickPalettes.Mix(color, Colors.White, brick.FlashTimeLeft / 0.15f);

            canvas.FillColor = color;
            canvas.FillRoundedRectangle(b.X, b.Y, b.Width, b.Height, 5);

            // Shine along the top
            canvas.FillColor = Colors.White.WithAlpha(0.22f);
            canvas.FillRoundedRectangle(b.X + 3, b.Y + 2, b.Width - 6, b.Height * 0.3f, 3);

            switch (brick.Type)
            {
                case BrickType.Strong:
                    canvas.StrokeColor = Colors.White.WithAlpha(0.7f);
                    canvas.StrokeSize = 2;
                    canvas.DrawRoundedRectangle(b.X + 2, b.Y + 2, b.Width - 4, b.Height - 4, 4);
                    if (brick.HitsRemaining < brick.MaxHits) DrawCrack(canvas, b);
                    break;

                case BrickType.Steel:
                    canvas.FontColor = Color.FromArgb("#2A2D3A");
                    canvas.FontSize = 13;
                    canvas.Font = Microsoft.Maui.Graphics.Font.DefaultBold;
                    canvas.DrawString(brick.HitsRemaining.ToString(), b.X, b.Y, b.Width, b.Height,
                        Microsoft.Maui.Graphics.HorizontalAlignment.Center, Microsoft.Maui.Graphics.VerticalAlignment.Center);
                    if (brick.HitsRemaining < brick.MaxHits) DrawCrack(canvas, b);
                    break;

                case BrickType.Unbreakable:
                    // Diagonal hazard stripes
                    canvas.StrokeColor = Colors.Black.WithAlpha(0.3f);
                    canvas.StrokeSize = 3;
                    for (float x = b.X + 4; x < b.Right - 4; x += 10)
                        canvas.DrawLine(x, b.Bottom - 3, Math.Min(x + 8, b.Right - 2), b.Y + 3);
                    break;

                case BrickType.Explosive:
                    // A little "burst" symbol
                    float cx = b.CenterX, cy = b.CenterY;
                    canvas.StrokeColor = Color.FromArgb("#3A1400");
                    canvas.StrokeSize = 2;
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * MathF.PI / 4;
                        canvas.DrawLine(cx + MathF.Cos(a) * 3, cy + MathF.Sin(a) * 3, cx + MathF.Cos(a) * 8, cy + MathF.Sin(a) * 8);
                    }
                    canvas.FillColor = Color.FromArgb("#3A1400");
                    canvas.FillCircle(cx, cy, 3);
                    break;
            }
        }
    }

    private static void DrawCrack(ICanvas canvas, Box b)
    {
        canvas.StrokeColor = Colors.Black.WithAlpha(0.45f);
        canvas.StrokeSize = 1.5f;
        float x = b.X + b.Width * 0.35f;
        canvas.DrawLine(x, b.Y + 2, x + 5, b.CenterY);
        canvas.DrawLine(x + 5, b.CenterY, x + 1, b.Bottom - 2);
        canvas.DrawLine(x + 5, b.CenterY, x + 12, b.CenterY + 3);
    }

    private static void DrawPowerUps(ICanvas canvas, GameEngine engine)
    {
        foreach (var p in engine.PowerUps)
        {
            Box b = p.Bounds;
            Color color = p.Type switch
            {
                PowerUpType.WidePaddle => Color.FromArgb("#3DB7FF"),
                PowerUpType.ExtraLife => Color.FromArgb("#FF4F81"),
                PowerUpType.SlowMotion => SlowColor,
                PowerUpType.MultiBall => Color.FromArgb("#FFC83D"),
                _ => Colors.White
            };

            // Soft glow behind the capsule
            canvas.FillColor = color.WithAlpha(0.25f);
            canvas.FillCircle(b.CenterX, b.CenterY, b.Width * 0.85f);

            canvas.FillColor = color;
            canvas.FillRoundedRectangle(b.X, b.Y, b.Width, b.Height, b.Height / 2);
            canvas.FontColor = Color.FromArgb("#1B1640");
            canvas.FontSize = 15;
            canvas.Font = Microsoft.Maui.Graphics.Font.DefaultBold;
            canvas.DrawString(p.Label, b.X, b.Y, b.Width, b.Height, Microsoft.Maui.Graphics.HorizontalAlignment.Center, Microsoft.Maui.Graphics.VerticalAlignment.Center);
        }
    }

    private static void DrawPaddle(ICanvas canvas, GameEngine engine)
    {
        Box b = engine.Paddle.Bounds;
        bool wide = engine.Paddle.WideTimeLeft > 0;
        Color color = wide ? PaddleWideColor : PaddleColor;

        if (wide)
        {
            canvas.FillColor = color.WithAlpha(0.25f);
            canvas.FillRoundedRectangle(b.X - 4, b.Y - 4, b.Width + 8, b.Height + 8, (b.Height + 8) / 2);
        }

        canvas.FillColor = color;
        canvas.FillRoundedRectangle(b.X, b.Y, b.Width, b.Height, b.Height / 2);
        canvas.FillColor = Colors.White.WithAlpha(0.35f);
        canvas.FillRoundedRectangle(b.X + 6, b.Y + 2, b.Width - 12, b.Height * 0.3f, 2);
    }

    private void DrawBalls(ICanvas canvas, GameEngine engine)
    {
        bool slow = engine.SlowMotionTimeLeft > 0;
        foreach (var ball in engine.Balls)
        {
            if (ShowBallTrail && !ReducedMotion)
            {
                int i = 0;
                foreach (var (x, y) in ball.Trail)
                {
                    i++;
                    float t = (float)i / Ball.TrailLength;
                    canvas.FillColor = (slow ? SlowColor : Color.FromArgb("#B9A8FF")).WithAlpha(0.35f * t);
                    canvas.FillCircle(x, y, ball.Radius * (0.4f + 0.5f * t));
                }
            }

            if (slow)
            {
                canvas.FillColor = SlowColor.WithAlpha(0.3f);
                canvas.FillCircle(ball.X, ball.Y, ball.Radius + 5);
            }

            canvas.FillColor = Colors.White;
            canvas.FillCircle(ball.X, ball.Y, ball.Radius);
            canvas.StrokeColor = PaddleColor;
            canvas.StrokeSize = 2;
            canvas.DrawCircle(ball.X, ball.Y, ball.Radius);
        }
    }

    private void DrawParticles(ICanvas canvas, GameEngine engine)
    {
        foreach (var p in engine.Particles)
        {
            Color color = p.SourceType switch
            {
                BrickType.Explosive => ExplosiveColor,
                BrickType.Steel => SteelColor,
                _ => BrickPalettes.ForRow(Palette, p.ColorIndex)
            };
            canvas.FillColor = color.WithAlpha(p.Opacity);
            canvas.FillRectangle(p.X - p.Size / 2, p.Y - p.Size / 2, p.Size, p.Size);
        }
    }

    private static void DrawDamageFlash(ICanvas canvas, GameEngine engine)
    {
        if (engine.DamageFlashTimeLeft <= 0) return;
        canvas.FillColor = Color.FromArgb("#E5484D").WithAlpha(0.35f * engine.DamageFlashTimeLeft / 0.4f);
        canvas.FillRoundedRectangle(0, 0, GameEngine.WorldWidth, GameEngine.WorldHeight, 14);
    }
}
