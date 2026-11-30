namespace Wolfgang.Barefoot.Business.Runs;

/// <summary>
/// The rule that makes reporting a result safe to repeat (ADR 0003, attempt token; ADR 0012 §4):
/// the row itself is the record of what was reported.
/// </summary>
public static class ResultAcceptance
{
    /// <summary>
    /// What happens to a result reported for a room lookup or a flight set.
    /// </summary>
    /// <param name="row">What the row says about its attempt.</param>
    /// <param name="attempt">The attempt token the result carries.</param>
    /// <param name="bodySha256">The hash of the reported result.</param>
    /// <param name="now">The present instant.</param>
    /// <exception cref="ArgumentException"><paramref name="bodySha256"/> is empty.</exception>
    public static ResultVerdict Decide
    (
        AttemptState row,
        Guid attempt,
        string bodySha256,
        DateTimeOffset now
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bodySha256);

        if (row.Attempt != attempt)
        {
            return ResultVerdict.Superseded;
        }

        if (row.ResultSha256 is { } stored)
        {
            return string.Equals(stored, bodySha256, StringComparison.OrdinalIgnoreCase)
                ? ResultVerdict.Repeat
                : ResultVerdict.Conflict;
        }

        return RunStart.IsLeaseLive(row.LeaseExpiresUtc, now)
            ? ResultVerdict.Store
            : ResultVerdict.Superseded;
    }
}
