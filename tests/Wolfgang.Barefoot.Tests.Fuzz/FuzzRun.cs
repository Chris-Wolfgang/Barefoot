using System.Globalization;

namespace Wolfgang.Barefoot.Tests.Fuzz;

/// <summary>
/// How many inputs each property is tried with. A test run tries 1000; the scheduled sweep sets
/// <c>FUZZ_ITER</c> far higher.
/// </summary>
internal static class FuzzRun
{
    private const long Default = 1000;



    /// <summary>The number of inputs per property.</summary>
    public static long Iterations => IterationsOf(Environment.GetEnvironmentVariable("FUZZ_ITER"));



    /// <summary>
    /// The number of inputs <paramref name="text"/> asks for, or the default when it is not a
    /// positive whole number.
    /// </summary>
    /// <param name="text">The value of <c>FUZZ_ITER</c>, or <see langword="null"/> when it is not set.</param>
    public static long IterationsOf(string? text)
    {
        var asked = long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var count);

        return asked && count > 0 ? count : Default;
    }
}
