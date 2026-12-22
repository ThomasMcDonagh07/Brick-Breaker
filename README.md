# Brick Breaker — .NET MAUI (.NET 10)

A Breakout-style arcade game for **Windows and Android**, built with standard .NET MAUI
(no Community Toolkit, no extra NuGet packages).

- 5 levels with different layouts and increasing ball speed
- 5 brick types: normal, strong (2 hits), steel (3 hits), unbreakable, explosive (chain reactions)
- 4 power-ups: wide paddle, extra life, slow motion, multi-ball
- Combo scoring, time bonus, "no lives lost" bonus, 1–3 stars per level
- Pause / resume, level complete, game over and victory states
- Continue a saved game from the menu
- Level select with locked levels, statistics page with a recent-scores chart
- 6 settings (difficulty, theme, brick colours, reduced motion, vibration, ball trail)
- Custom paddle image chosen with the MAUI `FilePicker`
- Everything saved as JSON in the app data folder, with damaged-file recovery

---

## 1. How to run

1. Open `BrickBreaker.sln` in Visual Studio 2026 (or 2022 17.14+) with the **.NET MAUI** workload.
2. Set **BrickBreaker** as the startup project.
3. Choose **Windows Machine** or an **Android emulator** and press F5.

Run the tests (no emulator needed):

```
dotnet run --project BrickBreaker.Tests
```

---

## 2. Solution structure

```
BrickBreaker.sln
│
├── BrickBreaker.Core/          Plain .NET 10 class library — NO MAUI code
│   ├── Game/                   All the game rules
│   │   ├── GameEngine.cs       Movement, collisions, scoring, lives, levels, power-ups
│   │   ├── Ball.cs, Paddle.cs, Brick.cs, PowerUp.cs, Particle.cs
│   │   ├── Box.cs              Rectangle + circle/rectangle overlap test
│   │   ├── LevelLibrary.cs     The 5 level layouts (as text grids)
│   │   ├── Difficulty.cs       Lives / speed / paddle width per difficulty
│   │   ├── GameEvent.cs        Events the engine reports to the page; LevelResult
│   │   └── Enums.cs            GameState, BrickType, PowerUpType, ...
│   ├── Models/
│   │   ├── GameSettings.cs     → settings.json
│   │   └── PlayerProgress.cs   → progress.json (high score, level records, stats, saved game)
│   └── Services/
│       ├── JsonStorage.cs      Safe JSON load/save
│       ├── GameDataService.cs  Holds settings + progress for the whole app
│       └── ImageFileValidator.cs
│
├── BrickBreaker/               The .NET MAUI app
│   ├── MauiProgram.cs          Dependency injection setup
│   ├── App.xaml(.cs)           Creates the window, applies theme
│   ├── AppShell.xaml(.cs)      Shell navigation + routes
│   ├── Views/                  MenuPage, GamePage, LevelSelectPage, SettingsPage, StatsPage
│   ├── ViewModels/             Data-binding classes (INotifyPropertyChanged)
│   ├── Drawing/GameDrawable.cs Draws the game on a GraphicsView
│   ├── Services/               Theme, haptics, paddle image picker
│   ├── Helpers/                Animations, responsive width helper
│   ├── Resources/              Styles, colours, icon, splash, images
│   └── Platforms/              Android + Windows start-up files
│
└── BrickBreaker.Tests/         Console test runner (25 tests incl. a bot that plays every level)
```

**Why a separate Core library?** The game rules don't need MAUI. Keeping them separate means
(1) they can be tested in a normal console app without an emulator, and (2) the page code
only deals with UI, so each class has one job. The MAUI project references Core with a
`<ProjectReference>`.

---

## 3. How a frame works (the game loop)

```
IDispatcherTimer tick (every ~16 ms)
      │
      ▼
GamePage.OnTick
  1. dt = real time since last tick (Stopwatch)
  2. engine.Update(dt)                ← all game rules happen here
  3. engine.DrainEvents()             ← vibrate, animate labels, show "Multi-ball!"
  4. if engine.State changed          ← show Paused / Level complete / Game over overlay, save
  5. hud.Update(engine)               ← data binding updates score / lives labels
  6. GameCanvas.Invalidate()          ← MAUI calls GameDrawable.Draw()
```

### Why `dt` (delta time)?
Timers are not exact — a tick may come after 16 ms or 30 ms. Velocities are stored in
**units per second**, and each update moves the ball by `velocity × dt`. So the ball moves at
the same speed on a fast PC and a slow phone. The brief suggests "per update" velocities;
per-second is the same idea made frame-rate independent.

`dt` is capped at 0.05 s. If the app was in the background, the first `dt` could be several
seconds and the ball would teleport through bricks.

### Fixed world, scaled to the screen
The engine always works in a **480 × 720** world. `GameDrawable` calculates
`Scale = min(viewWidth/480, viewHeight/720)` and centres it (letterboxing). Touch/mouse
positions are converted back: `worldX = (viewX − OffsetX) / Scale`. This is what makes the
game work at any phone or desktop window size.

---

## 4. Key algorithms (likely defence questions)

### Ball movement & sub-steps — `GameEngine.MoveBall`
The ball is split into small steps of at most half its radius per step. Without this a fast
ball could move 30 units in one frame and jump straight over a 22-unit-tall brick
("tunnelling"). The test `NoTunnelling` fires a ball at 3000 units/s to prove it works.

### Walls — `CollideWithWalls`
Left wall: `VelocityX = Abs(VelocityX)` (force it to point right). Right wall: `-Abs(...)`.
Top: `VelocityY = Abs(VelocityY)`. Using `Abs` instead of `= -VelocityX` means a ball that is
still overlapping the wall next step can't flip back and get stuck inside it.

### Paddle angle — `CollideWithPaddle`
```
offset = (ball.X − paddle.CentreX) / (paddle.Width / 2)   // −1 left edge … 0 centre … +1 right edge
angle  = offset × 60°
VelocityX =  speed × sin(angle)
VelocityY = −speed × cos(angle)                           // negative = up
```
Centre hits go straight up, edge hits go diagonally — this gives the player control.
Speed is kept the same (plus 1.5% per hit, capped at 1.6× the launch speed).
Only bounces if the ball is moving **down**, so it can't hit the paddle twice.

### Bricks — `BounceOffBox`
Find the point on the brick closest to the ball centre. If the horizontal gap is bigger than
the vertical gap, the ball hit a side → reverse X. Otherwise top/bottom → reverse Y.
Only one brick is handled per sub-step, so hitting two bricks at once doesn't reverse twice.

### Explosive bricks — `Explode`
Uses a **queue** (breadth-first) instead of recursion: destroy all 8 neighbours; if a
neighbour is also explosive, add it to the queue. A long chain can't cause a stack overflow.

### Stuck-ball fix — `NudgeIfStuck` (bug found by testing)
The bot test found that on level 4 the ball could get trapped above the fortress, bouncing
between the ceiling and unbreakable bricks in a perfect loop forever. Fix: if 8 seconds pass
without touching the paddle or damaging a brick, each wall/unbreakable bounce rotates the
direction by up to ±8°. The test `StuckLoopIsBroken` reproduces the exact loop.

### Engine events
The engine never calls UI code. It adds `GameEvent`s (BrickDestroyed, LifeLost,
PowerUpCollected, …) to a list. The page reads them each frame with `DrainEvents()` and
decides what to do (vibrate, animate). This keeps the engine testable.

### Game states
`Ready` (ball on paddle) → tap → `Playing` ⇄ `Paused`
`Playing` → last breakable brick gone → `LevelComplete` (or `Victory` on level 5)
`Playing` → last ball lost → `Ready` (if lives left) or `GameOver`

---

## 5. Saving & loading

| File | Class | Contains |
|---|---|---|
| `settings.json` | `GameSettings` | difficulty, theme, palette, reduced motion, vibration, trail, paddle image file name |
| `progress.json` | `PlayerProgress` | high score, unlocked level, per-level best score / time / stars, totals, last 20 games, saved game |
| `paddle_<timestamp>.png` | — | copy of the user's chosen image |

All in `FileSystem.AppDataDirectory`. Settings and progress are separate so "Reset progress"
doesn't wipe settings.

**`JsonStorage` error handling**
- File missing (first run) → returns defaults.
- Invalid JSON → renames the file to `*.corrupt` (so nothing is silently lost), returns
  defaults, and the menu shows a warning.
- Saving writes to `*.tmp` then moves it over the real file, so a crash mid-save can't leave a
  half-written file. A `SemaphoreSlim` stops two saves writing at the same time.
- Save failures return `false` instead of throwing; the UI shows "Couldn't save".

**`Sanitize()`** — after loading, impossible values are repaired: invalid enum numbers,
negative scores, unlocked level 99, stars > 3, a saved game on a level that doesn't exist, or a
paddle image "file name" containing a path like `../../`.

**Enums are saved as text** (`"Hard"` not `2`) using `JsonStringEnumConverter` — readable, and
reordering the enum later won't change saved meaning.

**Continue game** saves the score and lives from the **start** of the current level, so you
can't quit mid-level to undo a lost life.

### Custom paddle image — `PaddleImageService`
`FilePicker.PickAsync` with `FilePickerFileType.Images`. The file is **copied** into app data
because on Android the picker often returns a temporary cache file that disappears later.
Before copying, the first 12 bytes are checked against PNG/JPEG/GIF/BMP/WEBP signatures, so a
renamed text file is rejected with a message. Each new image gets a new file name, so the
`Image` control never shows a cached old picture. In game, an `Image` control is positioned
over the drawn paddle every frame; if the image is missing, the normal paddle still shows.

---

## 6. Settings (all saved and all change the game)

| Setting | Effect |
|---|---|
| Difficulty | Lives 5/3/2, ball speed ×0.85/1.0/1.2, paddle width, power-up drop rate |
| Theme | Follow device / Light / Dark via `Application.UserAppTheme` + `AppThemeBinding` styles |
| Brick colours | Classic / Neon / Pastel palettes used by `GameDrawable` |
| Reduced motion | No particles, screen shake, ball trail or page animations (`Anim.Reduced`) |
| Vibration | `HapticFeedback` on brick breaks / lost lives (phones) |
| Ball trail | Fading trail behind the ball |
| Paddle image | Custom picture on the paddle (FilePicker) |

---

## 7. MAUI concepts used

- **Shell navigation** with routes and query parameters (`game?level=3`, `game?continue=true`),
  received with `IQueryAttributable`.
- **Dependency injection** (`MauiProgram`): services are singletons, pages/view models transient.
- **Data binding** with my own `BaseViewModel : INotifyPropertyChanged` and `SetProperty`, which
  only raises `PropertyChanged` if the value changed (important — the HUD updates 60×/s).
  Compiled bindings (`x:DataType`) on every page.
- **GraphicsView + IDrawable** for the game; `StartInteraction`/`DragInteraction` for touch,
  `PointerGestureRecognizer` for mouse movement on Windows.
- **CollectionView** with an adaptive `GridItemsLayout` (1–3 columns by window width).
- **BindableLayout** for the stats lists and bar chart.
- **Async everywhere for I/O**: file loads/saves, FilePicker, dialogs. Nothing blocks the UI thread.
- **.NET 10 APIs**: `FadeToAsync`/`ScaleToAsync`/`TranslateToAsync` (old ones are obsolete),
  `DisplayAlertAsync`, `CreateWindow` (not `MainPage`), `Border` (not `Frame`),
  `CollectionView` (not `ListView`), `SafeAreaEdges`.
- **Lifecycle**: `Window.Deactivated` pauses and saves when the app goes to the background.

---

## 8. Testing

`BrickBreaker.Tests` is a console app with its own tiny test runner (no NuGet test packages
needed). 25 tests cover collisions, every brick type, lives, level completion, power-ups,
tunnelling, pause, storage round-trips, corrupt/null/nonsense files and the image validator.

The **bot test** plays every level 40 times with different random seeds, checking that the ball
never leaves the play area, no value becomes NaN, and every level can actually be finished.

```
bot: 200/200 levels cleared, 0 game overs, 0 timeouts
25/25 tests passed
```

Manual test checklist for both platforms is in section 10.

---

## 9. Known limitations / ideas for later

- No sound effects — MAUI has no built-in audio player and extra packages aren't allowed;
  vibration is used for feedback instead.
- No keyboard controls on Windows (mouse only).
- `GamePage.xaml.cs` is the largest UI class; saving logic could move to its own service.

## 10. Manual test checklist (do on BOTH Windows and Android)

- [ ] First launch with no saved files
- [ ] Play level 1, lose a life, lose all lives → game over → high score saved
- [ ] Clear a level → stars + bonuses → next level unlocked on Level Select
- [ ] Pause, resume, restart level; minimise app mid-game → comes back paused
- [ ] Quit mid-game → Continue appears on menu with correct level
- [ ] Each setting changes something; close and reopen → settings kept
- [ ] Pick paddle image → shows on menu, settings and in game; restart app → still there
- [ ] Pick a non-image file → friendly error, no crash
- [ ] Resize the Windows window very narrow and very wide; rotate phone
- [ ] Edit `progress.json` to garbage → app starts, shows warning, doesn't crash
