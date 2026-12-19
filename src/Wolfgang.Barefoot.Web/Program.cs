namespace Wolfgang.Barefoot.Web;

/// <summary>
/// The entry point of the web host. It builds the host and runs it until the process is told to stop.
/// </summary>
/// <remarks>
/// It is abstract and not static because the tests name it to say which host to run in memory, and a
/// static class cannot be named that way.
/// </remarks>
internal abstract class Program
{
    internal static Task Main(string[] args)
    {
        return WebHost
            .Create(args)
            .RunAsync();
    }
}
