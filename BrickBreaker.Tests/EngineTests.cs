using BrickBreaker.Core.Game;

namespace BrickBreaker.Tests;

public static class EngineTests
{
    // Brick grid maths (must match GameEngine): width = (480 - 20 - 9*4) / 10 = 42.4
    private const float BrickW = 42.4f;
    private static float BrickCenterX(int col) => 10 + col * (BrickW + 4) + BrickW / 2;
    private static float BrickBottom(int row) => 70 + row * 26 + 22;

    private static GameEngine EngineWith(params string[] layout) => EngineWith(1, layout);

    private static GameEngine EngineWith(int levelNumber, params string[] layout)
    {
        var engine = new GameEngine(DifficultyLevel.Normal, randomSeed: 1);
        // PowerUpChance 0 so random capsules don't interfere with the test.
        var level = new LevelDefinition(levelNumber, "Test", layout, 1f, PowerUpChance: 0f, ParTimeSeconds: 60);
        engine.StartLevel(level, score: 0, lives: 3);
        engine.Launch();
        return engine;
    }

    private static Ball PlaceBall(GameEngine e, float x, float y, float vx, float vy)
    {
        var ball = e.Balls[0];
        ball.X = x; ball.Y = y; ball.VelocityX = vx; ball.VelocityY = vy;
        return ball;
    }

    private static void RunUntil(GameEngine e, Func<bool> done, int maxFrames = 600)
    {
        for (int i = 0; i < maxFrames && !done(); i++) e.Update(1f / 60f);
    }

    public static Task BoxIntersection()
    {
        var a = new Box(0, 0, 10, 10);
        Assert.True(a.Intersects(new Box(5, 5, 10, 10)), "overlapping boxes");
        Assert.True(!a.Intersects(new Box(10, 0, 5, 5)), "touching edges should not count");
        Assert.True(a.IntersectsCircle(12, 5, 3), "circle overlapping right edge");
        Assert.True(!a.IntersectsCircle(13, 13, 3), "circle near corner but not touching");
        return Task.CompletedTask;
    }

    public static Task LevelLayoutsAreValid()
    {
        Assert.True(LevelLibrary.Count >= 3, "brief needs at least 3 levels");
        float lastSpeed = 0;
        foreach (var level in LevelLibrary.Levels)
        {
            foreach (var row in level.Layout)
            {
                Assert.Equal(LevelLibrary.Columns, row.Length, $"row length in level {level.Number} '{row}'");
                Assert.True(row.All(c => c == '.' || LevelLibrary.ParseCell(c) is not null), $"bad char in level {level.Number}");
            }
            Assert.True(level.Layout.Any(r => r.Any(c => c is '1' or '2' or '3' or '*')), $"level {level.Number} has no breakable bricks");
            Assert.True(level.SpeedMultiplier > lastSpeed, "each level should be faster than the last");
            lastSpeed = level.SpeedMultiplier;
        }
        return Task.CompletedTask;
    }

    public static Task WallBounces()
    {
        var e = EngineWith("1.........");
        var ball = PlaceBall(e, 470, 400, 300, -100);
        e.Update(0.02f);
        Assert.True(ball.VelocityX < 0, "should bounce off right wall");

        ball = PlaceBall(e, 10, 400, -300, -100);
        e.Update(0.02f);
        Assert.True(ball.VelocityX > 0, "should bounce off left wall");

        ball = PlaceBall(e, 240, 10, 0, -300);
        e.Update(0.02f);
        Assert.True(ball.VelocityY > 0, "should bounce off top wall");
        Assert.True(e.DrainEvents().Count(ev => ev.Type == GameEventType.WallBounce) >= 3, "wall events recorded");
        return Task.CompletedTask;
    }

    public static Task PaddleCentreHit()
    {
        var e = EngineWith("1.........");
        var ball = PlaceBall(e, 240, 620, 0, 300);
        RunUntil(e, () => ball.VelocityY < 0, 60);
        Assert.True(ball.VelocityY < 0, "ball should bounce up");
        Assert.True(MathF.Abs(ball.VelocityX) < 5, $"centre hit should be nearly vertical, vx={ball.VelocityX}");
        return Task.CompletedTask;
    }

    public static Task PaddleEdgeHit()
    {
        var e = EngineWith("1.........");
        var ball = PlaceBall(e, 240 + 40, 620, 0, 300);
        RunUntil(e, () => ball.VelocityY < 0, 60);
        Assert.True(ball.VelocityY < 0, "ball should bounce up");
        Assert.True(ball.VelocityX > ball.Speed * 0.5f, $"right-edge hit should send ball right, vx={ball.VelocityX}");
        return Task.CompletedTask;
    }

    public static Task NormalBrick()
    {
        var e = EngineWith("1........1");
        var ball = PlaceBall(e, BrickCenterX(0), BrickBottom(0) + 30, 0, -300);
        RunUntil(e, () => e.Bricks[0].IsDestroyed, 60);
        Assert.True(e.Bricks[0].IsDestroyed, "brick destroyed");
        Assert.Equal(10, e.Score, "score");
        Assert.True(ball.VelocityY > 0, "ball reflected downwards");
        return Task.CompletedTask;
    }

    public static Task StrongBrick()
    {
        var e = EngineWith("2........1");
        var brick = e.Bricks[0];
        PlaceBall(e, BrickCenterX(0), BrickBottom(0) + 30, 0, -300);
        RunUntil(e, () => brick.HitsRemaining < 2, 60);
        Assert.True(!brick.IsDestroyed, "should survive first hit");
        Assert.Equal(5, e.Score, "damage points");

        PlaceBall(e, BrickCenterX(0), BrickBottom(0) + 30, 0, -300);
        RunUntil(e, () => brick.IsDestroyed, 60);
        Assert.True(brick.IsDestroyed, "destroyed on second hit");
        return Task.CompletedTask;
    }

    public static Task UnbreakableBrick()
    {
        var e = EngineWith("#........1");
        PlaceBall(e, BrickCenterX(0), BrickBottom(0) + 30, 0, -300);
        RunUntil(e, () => e.Balls[0].VelocityY > 0, 60);
        Assert.True(!e.Bricks[0].IsDestroyed, "unbreakable must survive");
        Assert.True(e.DrainEvents().Any(ev => ev.Type == GameEventType.UnbreakableHit), "event raised");
        Assert.Equal(0, e.Score, "no points for unbreakable");
        return Task.CompletedTask;
    }

    public static Task ExplosiveChain()
    {
        var e = EngineWith(
            "1*1......1",
            "11*1......",
            "....1.....");
        // Drop the ball onto the top of the explosive brick at row 0, column 1.
        PlaceBall(e, BrickCenterX(1), 40, 0, 300);
        RunUntil(e, () => e.Bricks.Any(b => b.IsDestroyed), 60);
        // (0,1) explodes -> destroys (0,0),(0,2),(1,0),(1,1),(1,2)
        // (1,2) is explosive -> destroys (1,3). Left: (0,9) and (2,4).
        Assert.Equal(2, e.BreakableBricksRemaining, "bricks left after chain");
        Assert.True(e.DrainEvents().Count(ev => ev.Type == GameEventType.Explosion) == 2, "two explosions");
        return Task.CompletedTask;
    }

    public static Task LivesAndGameOver()
    {
        var e = EngineWith("1.........");
        for (int life = 3; life >= 1; life--)
        {
            if (e.State == GameState.Ready) e.Launch();
            PlaceBall(e, 20, 700, 0, 400);
            RunUntil(e, () => e.State != GameState.Playing, 120);
        }
        Assert.Equal(GameState.GameOver, e.State, "state");
        Assert.Equal(0, e.Lives, "lives");
        Assert.True(e.DrainEvents().Any(ev => ev.Type == GameEventType.GameOver), "game over event");
        return Task.CompletedTask;
    }

    public static Task LevelComplete()
    {
        var e = EngineWith("#........1");
        PlaceBall(e, BrickCenterX(9), BrickBottom(0) + 30, 0, -300);
        RunUntil(e, () => e.State != GameState.Playing, 60);
        Assert.Equal(GameState.LevelComplete, e.State, "state");
        Assert.True(e.LastLevelResult is not null, "result created");
        Assert.Equal(500, e.LastLevelResult!.NoLivesLostBonus, "no-lives-lost bonus");
        Assert.Equal(3, e.LastLevelResult.Stars, "stars for a perfect quick level");

        e.StartNextLevel();
        Assert.Equal(2, e.LevelNumber, "moved to level 2");
        Assert.Equal(GameState.Ready, e.State, "ready on new level");
        return Task.CompletedTask;
    }

    public static Task VictoryOnLastLevel()
    {
        var e = EngineWith(LevelLibrary.Count, ".........1");
        PlaceBall(e, BrickCenterX(9), BrickBottom(0) + 30, 0, -300);
        RunUntil(e, () => e.State != GameState.Playing, 60);
        Assert.Equal(GameState.Victory, e.State, "state");
        return Task.CompletedTask;
    }

    public static Task PauseAndResume()
    {
        var e = EngineWith("1.........");
        var ball = PlaceBall(e, 240, 400, 100, -200);
        e.Pause();
        e.Update(0.1f);
        Assert.Near(240, ball.X, 0.001f, "paused ball x");
        Assert.Equal(GameState.Paused, e.State, "paused state");
        e.Resume();
        Assert.Equal(GameState.Playing, e.State, "resumed to playing");
        e.Update(0.02f);
        Assert.True(ball.X > 240, "ball moves after resume");
        return Task.CompletedTask;
    }

    public static Task PowerUps()
    {
        var e = EngineWith("1.........");
        PlaceBall(e, 240, 300, 0, -200);
        float baseWidth = e.Paddle.Width;
        int lives = e.Lives;

        void Catch(PowerUpType t)
        {
            e.SpawnPowerUp(t, e.Paddle.X, e.Paddle.Y);
            e.Update(1f / 60f);
        }

        Catch(PowerUpType.WidePaddle);
        Assert.Near(baseWidth * 1.5f, e.Paddle.Width, 0.01f, "wide paddle");
        Catch(PowerUpType.ExtraLife);
        Assert.Equal(lives + 1, e.Lives, "extra life");
        Catch(PowerUpType.SlowMotion);
        Assert.True(e.SlowMotionTimeLeft > 0, "slow motion active");
        Catch(PowerUpType.MultiBall);
        Assert.Equal(3, e.Balls.Count, "multi-ball makes 3");
        for (int i = 0; i < 5; i++) Catch(PowerUpType.MultiBall);
        Assert.True(e.Balls.Count <= 6, "never more than 6 balls");
        for (int i = 0; i < 20; i++) Catch(PowerUpType.ExtraLife);
        Assert.Equal(9, e.Lives, "lives capped at 9");
        Assert.Equal(29, e.PowerUpsCollected, "power-ups counted (4 + 5 + 20)");

        // Wide paddle wears off
        for (int i = 0; i < 60 * 13; i++) e.Update(1f / 60f);
        Assert.Near(baseWidth, e.Paddle.Width, 0.01f, "wide paddle wears off");
        return Task.CompletedTask;
    }

    public static Task NoTunnelling()
    {
        var e = EngineWith("1........1");
        var ball = PlaceBall(e, BrickCenterX(0), 200, 0, -3000);
        e.Update(0.05f); // 150 units in one frame - would skip the 22-unit brick without sub-steps
        Assert.True(e.Bricks[0].IsDestroyed, "fast ball should still hit brick");
        Assert.True(ball.VelocityY > 0, "and bounce back");
        return Task.CompletedTask;
    }

    /// <summary>Regression test for the level 4 infinite loop the bot found (seed 0).</summary>
    public static Task StuckLoopIsBroken()
    {
        var e = new GameEngine(DifficultyLevel.Normal, 0);
        e.StartLevel(4, 0, 3);
        e.Launch();
        // Trap the ball above the fortress on the exact path the bot found.
        foreach (var b in e.Bricks.Where(b => b.Row == 0)) b.ForceDestroy();
        var ball = PlaceBall(e, 121, 30, 552, 352);
        bool cameDown = false;
        for (int i = 0; i < 60 * 60 && !cameDown; i++)
        {
            e.MovePaddleTo(ball.X);
            e.Update(1f / 60f);
            cameDown = e.Balls.Count > 0 && e.Balls[0].Y > 500;
        }
        Assert.True(cameDown, "ball should escape the loop within a minute");
        return Task.CompletedTask;
    }

    public static Task HugeDeltaClamped()
    {
        var e = EngineWith("1.........");
        var ball = PlaceBall(e, 240, 400, 0, -300);
        e.Update(5f);
        Assert.Near(400 - 300 * 0.05f, ball.Y, 0.5f, "movement limited to 0.05s");
        return Task.CompletedTask;
    }

    /// <summary>
    /// A simple bot follows the ball with the paddle (with a random offset so it
    /// hits at different angles). Checks: no exceptions, ball never leaves the
    /// side walls, no NaN values, and every level can actually be finished.
    /// </summary>
    public static Task BotSimulation()
    {
        int completed = 0, gameOvers = 0, timeouts = 0, runs = 0;
        double totalSeconds = 0;

        foreach (var level in LevelLibrary.Levels)
        {
            for (int seed = 0; seed < 40; seed++)
            {
                runs++;
                var rng = new Random(seed);
                var e = new GameEngine(DifficultyLevel.Normal, seed);
                e.StartLevel(level.Number, 0, 9);
                float aimOffset = 0;
                float t = 0;

                while (t < 900 && e.State is GameState.Ready or GameState.Playing)
                {
                    if (e.State == GameState.Ready) e.Launch();

                    var target = e.Balls.Where(b => b.VelocityY > 0).OrderByDescending(b => b.Y).FirstOrDefault()
                                 ?? e.Balls.FirstOrDefault();
                    if (target is not null) e.MovePaddleTo(target.X + aimOffset);

                    e.Update(1f / 60f);
                    t += 1f / 60f;

                    foreach (var ev in e.DrainEvents())
                        if (ev.Type == GameEventType.PaddleBounce) aimOffset = (float)(rng.NextDouble() * 60 - 30);

                    foreach (var b in e.Balls)
                    {
                        Assert.True(float.IsFinite(b.X) && float.IsFinite(b.Y) && float.IsFinite(b.VelocityX), "NaN in ball");
                        Assert.True(b.X >= b.Radius - 0.01f && b.X <= GameEngine.WorldWidth - b.Radius + 0.01f, $"ball left the field x={b.X}");
                        Assert.True(b.Y >= b.Radius - 0.01f, $"ball above the top wall y={b.Y}");
                    }
                }

                totalSeconds += t;
                switch (e.State)
                {
                    case GameState.LevelComplete or GameState.Victory: completed++; break;
                    case GameState.GameOver: gameOvers++; break;
                    default: timeouts++; break;
                }
            }
        }

        Console.WriteLine($"      bot: {completed}/{runs} levels cleared, {gameOvers} game overs, {timeouts} timeouts, avg {totalSeconds / runs:F0}s per run");
        Assert.Equal(0, timeouts, "runs that never finished (ball stuck in a loop?)");
        Assert.True(completed >= runs * 0.8, "levels should be clearable");
        return Task.CompletedTask;
    }
}
