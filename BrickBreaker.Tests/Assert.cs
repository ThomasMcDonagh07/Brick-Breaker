namespace BrickBreaker.Tests;

public static class Assert
{
    public static void True(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public static void Equal<T>(T expected, T actual, string what)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new Exception($"{what}: expected {expected}, got {actual}");
    }

    public static void Near(float expected, float actual, float tolerance, string what)
    {
        if (MathF.Abs(expected - actual) > tolerance)
            throw new Exception($"{what}: expected ~{expected}, got {actual}");
    }
}
