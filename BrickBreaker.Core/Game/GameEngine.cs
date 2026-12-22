namespace BrickBreaker.Core.Game;

/// <summary>
/// All of the game rules live here: movement, collisions, scoring, lives,
/// levels and power-ups. It knows nothing about MAUI. The GamePage calls
/// Update(dt) from a timer, then the GameDrawable draws whatever state the
/// engine is in.
///
/// The world is a fixed 480 x 720 units. The drawable scales it to fit the
/// screen, so the game plays the same on a phone and on a desktop window.
/// </summary>
public sealed class GameEngine
{
    public const float WorldWidth = 480f;
    public const float WorldHeight = 720f;

    // Layout of the brick grid
    private const float BrickAreaTop = 70f;
    private const float SideMargin = 10f;
    private const float BrickGap = 4f;
    private const float BrickHeight = 22f;

    // Paddle and ball
    private const float PaddleY = 660f;
    private const float PaddleHeight = 14f;
    private const float BallRadius = 8f;
    private const float BaseBallSpeed = 330f;      // units per second
    private const float SpeedUpPerPaddleHit = 1.015f;
    private const float MaxSpeedFactor = 1.6f;     // ball never goes faster than 1.6x launch speed
    private const float MaxBounceAngle = MathF.PI / 3f; // 60 degrees either side of straight up
    private const float MinVerticalRatio = 0.25f;  // stop the ball going almost horizontal forever
    private const float StuckAfterSeconds = 8f;    // no paddle touch or brick damage for this long = probably looping
    private const float NudgeMaxRadians = 0.14f;   // about 8 degrees

    // Power-ups
    private const float WideDuration = 12f;
    private const float SlowDuration = 8f;
    private const float SlowFactor = 0.6f;
    private const int MaxBalls = 6;
    private const int MaxLives = 9;

    // Scoring
    private const int DamagePoints = 5;
    private const int NoLivesLostBonus = 500;
    private const int TimeBonusPerSecond = 10;

    private readonly Random _random;
    private readonly List<Ball> _balls = new();
    private readonly List<Brick> _bricks = new();
    private readonly List<PowerUp> _powerUps = new();
    private readonly List<Particle> _particles = new();
    private readonly List<GameEvent> _events = new();

    private LevelDefinition _level = LevelLibrary.Get(1);
    private float _launchSpeed;
    private GameState _stateBeforePause;
    private float _timeSinceProgress;

    public GameEngine(DifficultyLevel difficulty, int? randomSeed = null)
    {
        Difficulty = difficulty;
        DifficultySettings = DifficultySettings.For(difficulty);
        _random = randomSeed.HasValue ? new Random(randomSeed.Value) : new Random();
        Paddle = new Paddle(WorldWidth / 2f, PaddleY, DifficultySettings.PaddleWidth, PaddleHeight);
    }

    // ---------- Public state (read by the drawable and the page) ----------

    public DifficultyLevel Difficulty { get; }
    public DifficultySettings DifficultySettings { get; }
    public GameState State { get; private set; } = GameState.Ready;
    public int LevelNumber => _level.Number;
    public string LevelName => _level.Name;
    public int Score { get; private set; }
    public int Lives { get; private set; }
    public int Combo { get; private set; }
    public float LevelTime { get; private set; }
    public float SlowMotionTimeLeft { get; private set; }

    /// <summary>Score and lives when the current level started. Used for "continue" saves.</summary>
    public int ScoreAtLevelStart { get; private set; }
    public int LivesAtLevelStart { get; private set; }
    public bool LifeLostThisLevel { get; private set; }

    /// <summary>Seconds of screen shake left (drawable ignores it if reduced motion is on).</summary>
    public float ShakeTimeLeft { get; private set; }
    /// <summary>Seconds of red flash left after losing a life.</summary>
    public float DamageFlashTimeLeft { get; private set; }

    /// <summary>When false no particles are created (reduced-motion setting).</summary>
    public bool ParticlesEnabled { get; set; } = true;

    public Paddle Paddle { get; }
    public IReadOnlyList<Ball> Balls => _balls;
    public IReadOnlyList<Brick> Bricks => _bricks;
    public IReadOnlyList<PowerUp> PowerUps => _powerUps;
    public IReadOnlyList<Particle> Particles => _particles;
    public LevelResult? LastLevelResult { get; private set; }

    // Statistics for this run (saved by the page)
    public int BricksDestroyed { get; private set; }
    public int PowerUpsCollected { get; private set; }

    public int BreakableBricksRemaining => _bricks.Count(b => b.IsBreakable && !b.IsDestroyed);
    public bool IsLastLevel => _level.Number >= LevelLibrary.Count;

    // ---------- Setting up levels ----------

    /// <summary>Start a brand-new game on the given level.</summary>
    public void NewGame(int levelNumber) =>
        StartLevel(LevelLibrary.Get(levelNumber), score: 0, lives: DifficultySettings.StartingLives);

    public void StartLevel(int levelNumber, int score, int lives) =>
        StartLevel(LevelLibrary.Get(levelNumber), score, lives);

    public void StartLevel(LevelDefinition level, int score, int lives)
    {
        _level = level;
        Score = Math.Max(0, score);
        Lives = Math.Clamp(lives, 1, MaxLives);
        ScoreAtLevelStart = Score;
        LivesAtLevelStart = Lives;
        LifeLostThisLevel = false;
        LevelTime = 0;
        Combo = 0;
        LastLevelResult = null;
        _launchSpeed = BaseBallSpeed * level.SpeedMultiplier * DifficultySettings.BallSpeedMultiplier;

        BuildBricks(level);
        _powerUps.Clear();
        _particles.Clear();
        _events.Clear();
        ResetForNextBall();
    }

    private void BuildBricks(LevelDefinition level)
    {
        _bricks.Clear();
        float brickWidth = (WorldWidth - 2 * SideMargin - (LevelLibrary.Columns - 1) * BrickGap) / LevelLibrary.Columns;

        for (int row = 0; row < level.Layout.Length; row++)
        {
            string line = level.Layout[row];
            for (int col = 0; col < LevelLibrary.Columns && col < line.Length; col++)
            {
                BrickType? type = LevelLibrary.ParseCell(line[col]);
                if (type is null) continue;

                float x = SideMargin + col * (brickWidth + BrickGap);
                float y = BrickAreaTop + row * (BrickHeight + BrickGap);
                _bricks.Add(new Brick(new Box(x, y, brickWidth, BrickHeight), type.Value, row, col));
            }
        }
    }

    /// <summary>Puts a single ball back on the paddle and waits for launch.</summary>
    private void ResetForNextBall()
    {
        _balls.Clear();
        _powerUps.Clear();
        Paddle.ResetWidth();
        SlowMotionTimeLeft = 0;
        Combo = 0;
        _timeSinceProgress = 0;
        var ball = new Ball(Paddle.X, Paddle.Y - BallRadius - 1, BallRadius);
        _balls.Add(ball);
        State = GameState.Ready;
    }

    // ---------- Player input ----------

    /// <summary>Called when the user moves their finger or mouse. x is in world units.</summary>
    public void MovePaddleTo(float worldX)
    {
        if (State == GameState.Paused) return;
        Paddle.TargetX = Math.Clamp(worldX, 0, WorldWidth);
    }

    /// <summary>Launch the ball from the paddle. Only works in the Ready state.</summary>
    public void Launch()
    {
        if (State != GameState.Ready) return;

        // Random angle between -20 and +20 degrees so every launch is a bit different.
        float angle = ((float)_random.NextDouble() * 40f - 20f) * MathF.PI / 180f;
        foreach (var ball in _balls)
        {
            ball.SetDirection(angle, _launchSpeed);
        }
        State = GameState.Playing;
    }

    public void Pause()
    {
        if (State is GameState.Playing or GameState.Ready)
        {
            _stateBeforePause = State;
            State = GameState.Paused;
        }
    }

    public void Resume()
    {
        if (State == GameState.Paused) State = _stateBeforePause;
    }

    // ---------- Main update ----------

    /// <summary>Returns and clears the events that happened since the last call.</summary>
    public IReadOnlyList<GameEvent> DrainEvents()
    {
        var copy = _events.ToArray();
        _events.Clear();
        return copy;
    }

    /// <summary>Advance the game by dt seconds.</summary>
    public void Update(float dt)
    {
        // If the app was in the background the first dt could be huge.
        // Limit it so the ball can't teleport through bricks.
        if (dt <= 0) return;
        dt = MathF.Min(dt, 0.05f);

        UpdateEffects(dt);

        if (State is GameState.Paused or GameState.GameOver or GameState.LevelComplete or GameState.Victory)
            return;

        Paddle.Update(dt, WorldWidth);

        if (State == GameState.Ready)
        {
            // Ball sits on top of the paddle and follows it.
            foreach (var ball in _balls)
            {
                ball.X = Paddle.X;
                ball.Y = Paddle.Y - ball.Radius - 1;
                ball.ClearTrail();
            }
            return;
        }

        // ---- Playing ----
        LevelTime += dt;
        _timeSinceProgress += dt;
        float timeScale = 1f;
        if (SlowMotionTimeLeft > 0)
        {
            SlowMotionTimeLeft = MathF.Max(0, SlowMotionTimeLeft - dt);
            timeScale = SlowFactor;
        }

        foreach (var ball in _balls.ToArray())
        {
            MoveBall(ball, dt * timeScale);
            ball.RecordTrail();
        }

        UpdatePowerUps(dt);
        HandleLostBalls();

        if (State == GameState.Playing && BreakableBricksRemaining == 0)
        {
            CompleteLevel();
        }
    }

    private void UpdateEffects(float dt)
    {
        foreach (var brick in _bricks) brick.Update(dt);

        if (ShakeTimeLeft > 0) ShakeTimeLeft = MathF.Max(0, ShakeTimeLeft - dt);
        if (DamageFlashTimeLeft > 0) DamageFlashTimeLeft = MathF.Max(0, DamageFlashTimeLeft - dt);

        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            p.X += p.VelocityX * dt;
            p.Y += p.VelocityY * dt;
            p.VelocityY += 600f * dt; // gravity
            p.Life -= dt;
            if (p.Life <= 0) _particles.RemoveAt(i);
        }
    }

    // ---------- Ball movement and collisions ----------

    /// <summary>
    /// Moves the ball in small sub-steps. If the ball moved its full distance in
    /// one go at high speed it could jump straight over a thin brick ("tunnelling").
    /// Each sub-step moves at most half the ball's radius.
    /// </summary>
    private void MoveBall(Ball ball, float dt)
    {
        float distance = ball.Speed * dt;
        int steps = Math.Max(1, (int)MathF.Ceiling(distance / (ball.Radius * 0.5f)));
        float stepDt = dt / steps;

        for (int i = 0; i < steps; i++)
        {
            ball.X += ball.VelocityX * stepDt;
            ball.Y += ball.VelocityY * stepDt;

            CollideWithWalls(ball);
            CollideWithPaddle(ball);
            CollideWithBricks(ball);

            if (ball.Y - ball.Radius > WorldHeight)
            {
                ball.IsLost = true;
                return;
            }
        }
    }

    private void CollideWithWalls(Ball ball)
    {
        if (ball.X - ball.Radius < 0)
        {
            ball.X = ball.Radius;
            ball.VelocityX = MathF.Abs(ball.VelocityX);
            NudgeIfStuck(ball);
            AddEvent(GameEventType.WallBounce, ball.X, ball.Y);
        }
        else if (ball.X + ball.Radius > WorldWidth)
        {
            ball.X = WorldWidth - ball.Radius;
            ball.VelocityX = -MathF.Abs(ball.VelocityX);
            NudgeIfStuck(ball);
            AddEvent(GameEventType.WallBounce, ball.X, ball.Y);
        }

        if (ball.Y - ball.Radius < 0)
        {
            ball.Y = ball.Radius;
            ball.VelocityY = MathF.Abs(ball.VelocityY);
            NudgeIfStuck(ball);
            AddEvent(GameEventType.WallBounce, ball.X, ball.Y);
        }
    }

    private void CollideWithPaddle(Ball ball)
    {
        // Only bounce if the ball is moving down. Otherwise a ball that has just
        // bounced could hit the paddle again on the next step and get stuck.
        if (ball.VelocityY <= 0) return;

        Box paddle = Paddle.Bounds;
        if (!paddle.IntersectsCircle(ball.X, ball.Y, ball.Radius)) return;

        // Ignore if the ball is already below the middle of the paddle - it has missed.
        if (ball.Y > paddle.CenterY) return;

        // -1 = far left edge, 0 = centre, +1 = far right edge
        float offset = (ball.X - paddle.CenterX) / (paddle.Width / 2f);
        offset = Math.Clamp(offset, -1f, 1f);

        float angle = offset * MaxBounceAngle;
        float speed = MathF.Min(ball.Speed * SpeedUpPerPaddleHit, _launchSpeed * MaxSpeedFactor);
        ball.SetDirection(angle, speed);
        ball.Y = paddle.Top - ball.Radius;

        Combo = 0;
        _timeSinceProgress = 0;
        AddEvent(GameEventType.PaddleBounce, ball.X, ball.Y);
    }

    private void CollideWithBricks(Ball ball)
    {
        // Handle at most one brick per sub-step. This stops the ball reversing
        // twice (and carrying on through) when it touches two bricks at once.
        foreach (var brick in _bricks)
        {
            if (brick.IsDestroyed) continue;
            Box b = brick.Bounds;
            if (!b.IntersectsCircle(ball.X, ball.Y, ball.Radius)) continue;

            BounceOffBox(ball, b);
            if (brick.IsBreakable) _timeSinceProgress = 0;
            else NudgeIfStuck(ball);
            HitBrick(brick);
            return;
        }
    }

    /// <summary>
    /// Works out which side of the box the ball hit and reflects it.
    /// We compare the gap between the ball centre and the closest point on the box:
    /// a bigger horizontal gap means the ball hit a side, otherwise the top/bottom.
    /// </summary>
    private static void BounceOffBox(Ball ball, Box box)
    {
        float closestX = Math.Clamp(ball.X, box.Left, box.Right);
        float closestY = Math.Clamp(ball.Y, box.Top, box.Bottom);
        float dx = ball.X - closestX;
        float dy = ball.Y - closestY;

        if (dx == 0 && dy == 0)
        {
            // Centre is inside the box (very fast ball). Push it back the way it came.
            ball.VelocityY = -ball.VelocityY;
            ball.Y = ball.VelocityY > 0 ? box.Bottom + ball.Radius : box.Top - ball.Radius;
            return;
        }

        if (MathF.Abs(dx) > MathF.Abs(dy))
        {
            // Hit the left or right side
            ball.VelocityX = MathF.Sign(dx) * MathF.Abs(ball.VelocityX);
            ball.X = closestX + MathF.Sign(dx) * ball.Radius;
        }
        else
        {
            // Hit the top or bottom
            ball.VelocityY = MathF.Sign(dy) * MathF.Abs(ball.VelocityY);
            ball.Y = closestY + MathF.Sign(dy) * ball.Radius;
        }

        KeepAngleSensible(ball);
    }

    /// <summary>Stops the ball getting stuck bouncing almost horizontally between the walls.</summary>
    private static void KeepAngleSensible(Ball ball)
    {
        float speed = ball.Speed;
        if (speed <= 0) return;
        float minVy = speed * MinVerticalRatio;
        if (MathF.Abs(ball.VelocityY) < minVy)
        {
            float sign = ball.VelocityY >= 0 ? 1 : -1;
            ball.VelocityY = sign * minVy;
            ball.SetSpeed(speed);
        }
    }

    /// <summary>
    /// The ball can end up in a perfect repeating loop between the ceiling, walls and
    /// unbreakable bricks, never coming back down (found by the bot test on level 4).
    /// If nothing useful has happened for a while, every bounce changes the angle a
    /// little, which breaks the loop within a few bounces.
    /// </summary>
    private void NudgeIfStuck(Ball ball)
    {
        if (_timeSinceProgress < StuckAfterSeconds) return;
        float speed = ball.Speed;
        float angle = MathF.Atan2(ball.VelocityX, -ball.VelocityY);
        angle += ((float)_random.NextDouble() * 2f - 1f) * NudgeMaxRadians;
        ball.SetDirection(angle, speed);
        KeepAngleSensible(ball);
    }

    // ---------- Bricks, score and power-ups ----------

    private void HitBrick(Brick brick)
    {
        if (!brick.IsBreakable)
        {
            brick.Hit(); // just flashes
            AddEvent(GameEventType.UnbreakableHit, brick.Bounds.CenterX, brick.Bounds.CenterY);
            return;
        }

        bool destroyed = brick.Hit();
        if (!destroyed)
        {
            Score += DamagePoints;
            AddEvent(GameEventType.BrickDamaged, brick.Bounds.CenterX, brick.Bounds.CenterY);
            return;
        }

        OnBrickDestroyed(brick);

        if (brick.Type == BrickType.Explosive)
        {
            Explode(brick);
        }
    }

    private void OnBrickDestroyed(Brick brick)
    {
        Combo++;
        // Combo: each brick in a row without touching the paddle is worth 25% more (max 3x).
        float multiplier = 1f + MathF.Min(Combo - 1, 8) * 0.25f;
        Score += (int)MathF.Round(brick.Points * multiplier);
        BricksDestroyed++;

        AddEvent(GameEventType.BrickDestroyed, brick.Bounds.CenterX, brick.Bounds.CenterY);
        SpawnParticles(brick);
        MaybeSpawnPowerUp(brick);
    }

    /// <summary>
    /// Destroys every brick touching the explosive one. Uses a queue instead of
    /// recursion so a chain of explosive bricks can't overflow the stack.
    /// </summary>
    private void Explode(Brick origin)
    {
        var queue = new Queue<Brick>();
        queue.Enqueue(origin);
        ShakeTimeLeft = 0.3f;

        while (queue.Count > 0)
        {
            Brick centre = queue.Dequeue();
            AddEvent(GameEventType.Explosion, centre.Bounds.CenterX, centre.Bounds.CenterY);

            foreach (var other in _bricks)
            {
                if (other.IsDestroyed || !other.IsBreakable) continue;
                if (Math.Abs(other.Row - centre.Row) > 1 || Math.Abs(other.Column - centre.Column) > 1) continue;

                if (other.ForceDestroy())
                {
                    OnBrickDestroyed(other);
                    if (other.Type == BrickType.Explosive) queue.Enqueue(other);
                }
            }
        }
    }

    private void SpawnParticles(Brick brick)
    {
        if (!ParticlesEnabled) return;

        for (int i = 0; i < 10; i++)
        {
            float angle = (float)(_random.NextDouble() * Math.PI * 2);
            float speed = 60f + (float)_random.NextDouble() * 160f;
            _particles.Add(new Particle
            {
                X = brick.Bounds.CenterX + ((float)_random.NextDouble() - 0.5f) * brick.Bounds.Width,
                Y = brick.Bounds.CenterY,
                VelocityX = MathF.Cos(angle) * speed,
                VelocityY = MathF.Sin(angle) * speed - 80f,
                Size = 3f + (float)_random.NextDouble() * 4f,
                Life = 0.6f,
                MaxLife = 0.6f,
                ColorIndex = brick.Row,
                SourceType = brick.Type
            });
        }

        // Keep the list from growing without limit in big chain explosions.
        if (_particles.Count > 400) _particles.RemoveRange(0, _particles.Count - 400);
    }

    private void MaybeSpawnPowerUp(Brick brick)
    {
        float chance = _level.PowerUpChance * DifficultySettings.PowerUpChanceMultiplier;
        if (_random.NextDouble() >= chance) return;

        // Extra lives are rarer than the other power-ups.
        double roll = _random.NextDouble();
        PowerUpType type = roll switch
        {
            < 0.30 => PowerUpType.WidePaddle,
            < 0.55 => PowerUpType.MultiBall,
            < 0.85 => PowerUpType.SlowMotion,
            _ => PowerUpType.ExtraLife
        };
        _powerUps.Add(new PowerUp(type, brick.Bounds.CenterX, brick.Bounds.CenterY));
    }

    /// <summary>Public so tests (and a future "cheat" menu) can drop a specific power-up.</summary>
    public void SpawnPowerUp(PowerUpType type, float x, float y) => _powerUps.Add(new PowerUp(type, x, y));

    private void UpdatePowerUps(float dt)
    {
        Box paddle = Paddle.Bounds;
        foreach (var p in _powerUps)
        {
            p.Y += PowerUp.FallSpeed * dt;
            if (p.Bounds.Intersects(paddle))
            {
                p.IsCollected = true;
                ApplyPowerUp(p.Type);
                PowerUpsCollected++;
                AddEvent(GameEventType.PowerUpCollected, p.X, p.Y, p.Type);
            }
            else if (p.Y - PowerUp.Size > WorldHeight)
            {
                p.IsMissed = true;
            }
        }
        _powerUps.RemoveAll(p => p.IsCollected || p.IsMissed);
    }

    private void ApplyPowerUp(PowerUpType type)
    {
        switch (type)
        {
            case PowerUpType.WidePaddle:
                Paddle.MakeWide(WideDuration);
                break;
            case PowerUpType.ExtraLife:
                Lives = Math.Min(Lives + 1, MaxLives);
                break;
            case PowerUpType.SlowMotion:
                SlowMotionTimeLeft = SlowDuration;
                break;
            case PowerUpType.MultiBall:
                AddExtraBalls();
                break;
        }
    }

    /// <summary>Splits the first ball into three, angled 25 degrees apart.</summary>
    private void AddExtraBalls()
    {
        var source = _balls.FirstOrDefault(b => !b.IsLost);
        if (source is null) return;

        float speed = source.Speed;
        float baseAngle = MathF.Atan2(source.VelocityX, -source.VelocityY);
        foreach (float offset in new[] { -0.44f, 0.44f })
        {
            if (_balls.Count >= MaxBalls) break;
            var extra = new Ball(source.X, source.Y, source.Radius);
            extra.SetDirection(baseAngle + offset, speed);
            // Make sure the new ball is heading up, away from the paddle.
            if (extra.VelocityY > 0) extra.VelocityY = -extra.VelocityY;
            _balls.Add(extra);
        }
    }

    // ---------- Lives and level completion ----------

    private void HandleLostBalls()
    {
        int removed = _balls.RemoveAll(b => b.IsLost);
        if (removed == 0 || _balls.Count > 0) return;

        // Last ball gone - lose a life.
        Lives--;
        LifeLostThisLevel = true;
        ShakeTimeLeft = 0.35f;
        DamageFlashTimeLeft = 0.4f;

        if (Lives <= 0)
        {
            Lives = 0;
            State = GameState.GameOver;
            AddEvent(GameEventType.GameOver);
        }
        else
        {
            AddEvent(GameEventType.LifeLost);
            ResetForNextBall();
        }
    }

    private void CompleteLevel()
    {
        int timeBonus = Math.Max(0, (int)(_level.ParTimeSeconds - LevelTime)) * TimeBonusPerSecond;
        int livesBonus = LifeLostThisLevel ? 0 : NoLivesLostBonus;
        Score += timeBonus + livesBonus;

        bool underPar = LevelTime <= _level.ParTimeSeconds;
        int stars = 1 + (underPar ? 1 : 0) + (LifeLostThisLevel ? 0 : 1);

        LastLevelResult = new LevelResult(
            _level.Number,
            Score - ScoreAtLevelStart,
            timeBonus,
            livesBonus,
            LevelTime,
            stars,
            IsLastLevel);

        _powerUps.Clear();
        _balls.Clear();

        if (IsLastLevel)
        {
            State = GameState.Victory;
            AddEvent(GameEventType.Victory);
        }
        else
        {
            State = GameState.LevelComplete;
            AddEvent(GameEventType.LevelComplete);
        }
    }

    /// <summary>Moves on to the next level, keeping score and lives.</summary>
    public void StartNextLevel()
    {
        if (State != GameState.LevelComplete) return;
        StartLevel(LevelLibrary.Get(_level.Number + 1), Score, Lives);
    }

    private void AddEvent(GameEventType type, float x = 0, float y = 0, PowerUpType? powerUp = null) =>
        _events.Add(new GameEvent(type, x, y, powerUp));
}
