using BrickBreaker.Core.Game;
using BrickBreaker.Core.Models;
using BrickBreaker.Core.Services;
using BrickBreaker.Tests;

// A tiny test runner so the tests run with no extra NuGet packages:
//   dotnet run --project BrickBreaker.Tests
// Each test is a method that throws if something is wrong.

var tests = new (string Name, Func<Task> Run)[]
{
    ("Box overlap and circle overlap", EngineTests.BoxIntersection),
    ("Every level layout is valid", EngineTests.LevelLayoutsAreValid),
    ("Ball bounces off side and top walls", EngineTests.WallBounces),
    ("Paddle centre hit goes straight up", EngineTests.PaddleCentreHit),
    ("Paddle edge hit goes diagonally", EngineTests.PaddleEdgeHit),
    ("Normal brick breaks in one hit and scores", EngineTests.NormalBrick),
    ("Strong brick needs two hits", EngineTests.StrongBrick),
    ("Unbreakable brick never breaks", EngineTests.UnbreakableBrick),
    ("Explosive brick destroys neighbours (chain)", EngineTests.ExplosiveChain),
    ("Losing the ball costs a life, then game over", EngineTests.LivesAndGameOver),
    ("Level completes ignoring unbreakable bricks", EngineTests.LevelComplete),
    ("Final level gives Victory", EngineTests.VictoryOnLastLevel),
    ("Pause freezes the ball; resume continues", EngineTests.PauseAndResume),
    ("Power-ups: wide, life, slow, multi-ball", EngineTests.PowerUps),
    ("Fast ball does not tunnel through a brick", EngineTests.NoTunnelling),
    ("Ball trapped in a bounce loop escapes", EngineTests.StuckLoopIsBroken),
    ("Huge dt after app resume is clamped", EngineTests.HugeDeltaClamped),
    ("Bot plays every level x 40 seeds without errors", EngineTests.BotSimulation),
    ("Storage: first run returns defaults", StorageTests.FirstRun),
    ("Storage: save then load round-trip", StorageTests.RoundTrip),
    ("Storage: damaged JSON is backed up and reset", StorageTests.CorruptFile),
    ("Storage: file containing null", StorageTests.NullFile),
    ("Storage: nonsense values are sanitised", StorageTests.SanitiseBadValues),
    ("Progress: unlocks, bests and recent games", StorageTests.ProgressRules),
    ("Image validator: magic numbers and extensions", StorageTests.ImageValidator),
};

int passed = 0;
foreach (var (name, run) in tests)
{
    try
    {
        await run();
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine($"PASS  {name}");
        passed++;
    }
    catch (Exception ex)
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine($"FAIL  {name}\n      {ex.Message}");
    }
    Console.ResetColor();
}

Console.WriteLine($"\n{passed}/{tests.Length} tests passed");
return passed == tests.Length ? 0 : 1;
