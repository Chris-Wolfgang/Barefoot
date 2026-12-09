using Microsoft.Extensions.Time.Testing;
using Wolfgang.Barefoot.Data.Readiness;
using Wolfgang.Barefoot.Data.Schema;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Readiness;

/// <summary>Real <see cref="DatabaseReadiness"/> instances brought to each state by the probe they are given.</summary>
internal static class Readinesses
{
    public static readonly SchemaStatus Current = SchemaProbe.Compare(["001_a", "002_b"], ["001_a", "002_b"]);

    public static readonly SchemaStatus Behind = SchemaProbe.Compare(["001_a", "002_b", "003_c"], ["001_a"]);

    public static readonly SchemaStatus Ahead = SchemaProbe.Compare(["001_a"], ["001_a", "009_z"]);



    /// <summary>A readiness that has probed once with <paramref name="probe"/>, on <paramref name="clock"/>.</summary>
    public static async Task<DatabaseReadiness> AfterAsync(Func<CancellationToken, Task<SchemaStatus>> probe, FakeTimeProvider? clock = null)
    {
        var readiness = New(probe, clock ?? TestClock.Create());

        await readiness.WaitUntilReadyAsync(CancellationToken.None);

        return readiness;
    }



    /// <summary>A readiness that has never been asked.</summary>
    public static DatabaseReadiness New(Func<CancellationToken, Task<SchemaStatus>> probe, TimeProvider clock)
    {
        return new DatabaseReadiness
        (
            probe,
            new FreeQuotaClassifier(FreeQuotaClassifier.DefaultErrorNumbers, FreeQuotaClassifier.DefaultMessagePattern, _ => []),
            clock
        );
    }
}
