using Microsoft.AspNetCore.Components.Web;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// An <see cref="IErrorBoundaryLogger"/> that keeps the exceptions it is given, in order, so a test can
/// check which failures of a page are logged.
/// </summary>
public sealed class RecordingErrorBoundaryLogger : IErrorBoundaryLogger
{
    private readonly List<Exception> _logged = [];



    /// <summary>What was logged, oldest first.</summary>
    public IReadOnlyList<Exception> Logged => _logged;



    /// <inheritdoc />
    public ValueTask LogErrorAsync(Exception exception)
    {
        _logged.Add(exception);

        return ValueTask.CompletedTask;
    }
}
