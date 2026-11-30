using Wolfgang.Barefoot.Business.Runs;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Runs;

/// <summary>
/// A result is stored once for the current attempt; a repeat changes nothing; a late one is refused
/// (ADR 0003; the table in <c>docs/API-CONVENTIONS.md</c>).
/// </summary>
public sealed class ResultAcceptanceTests
{
    private const string Body = "3f1c9a7e5b2d4086a1c3e5f708192a3b4c5d6e7f8091a2b3c4d5e6f708192a3b";

    private const string OtherBody = "7a2b4c6d8e0f1a3b5c7d9e1f2a4b6c8d0e2f4a6b8c0d1e3f5a7b9c1d2e4f6a8b";

    private static readonly Guid Current = Guid.Parse("aeb5c6d7-e8f9-4a01-9b23-c4d5e6f70819");

    private static readonly Guid Earlier = Guid.Parse("bfc6d7e8-f9a0-4b12-8c34-d5e6f708192a");

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);



    [Fact]
    public void Decide_when_the_result_is_the_first_for_the_current_attempt_stores_it()
    {
        var row = new AttemptState(Current, Now.AddTicks(1), ResultSha256: null);

        Assert.Equal(ResultVerdict.Store, ResultAcceptance.Decide(row, Current, Body, Now));
    }



    [Fact]
    public void Decide_when_the_same_result_was_stored_for_the_attempt_is_a_repeat()
    {
        var row = new AttemptState(Current, LeaseExpiresUtc: null, Body);

        Assert.Equal(ResultVerdict.Repeat, ResultAcceptance.Decide(row, Current, Body, Now));
    }



    [Fact]
    public void Decide_when_the_stored_hash_differs_only_in_the_case_of_its_digits_is_a_repeat()
    {
        var row = new AttemptState(Current, LeaseExpiresUtc: null, Body.ToUpperInvariant());

        Assert.Equal(ResultVerdict.Repeat, ResultAcceptance.Decide(row, Current, Body, Now));
    }



    [Fact]
    public void Decide_when_the_same_result_is_repeated_long_after_the_lease_is_still_a_repeat()
    {
        var row = new AttemptState(Current, Now.AddDays(-3), Body);

        Assert.Equal(ResultVerdict.Repeat, ResultAcceptance.Decide(row, Current, Body, Now));
    }



    [Fact]
    public void Decide_when_a_different_result_was_stored_for_the_attempt_is_a_conflict()
    {
        var row = new AttemptState(Current, LeaseExpiresUtc: null, Body);

        Assert.Equal(ResultVerdict.Conflict, ResultAcceptance.Decide(row, Current, OtherBody, Now));
    }



    [Fact]
    public void Decide_when_the_attempt_is_not_the_current_one_is_superseded()
    {
        var waiting = new AttemptState(Current, Now.AddMinutes(5), ResultSha256: null);
        var stored = new AttemptState(Current, LeaseExpiresUtc: null, Body);

        Assert.Equal(ResultVerdict.Superseded, ResultAcceptance.Decide(waiting, Earlier, Body, Now));
        Assert.Equal(ResultVerdict.Superseded, ResultAcceptance.Decide(stored, Earlier, Body, Now));
    }



    [Fact]
    public void Decide_when_the_work_was_never_claimed_is_superseded()
    {
        var row = new AttemptState(Attempt: null, LeaseExpiresUtc: null, ResultSha256: null);

        Assert.Equal(ResultVerdict.Superseded, ResultAcceptance.Decide(row, Current, Body, Now));
        Assert.Equal(ResultVerdict.Superseded, ResultAcceptance.Decide(row, Guid.Empty, Body, Now));
    }



    [Fact]
    public void Decide_when_the_lease_ran_out_before_the_result_came_is_superseded()
    {
        Assert.Equal
        (
            ResultVerdict.Superseded,
            ResultAcceptance.Decide(new AttemptState(Current, Now, ResultSha256: null), Current, Body, Now)
        );
        Assert.Equal
        (
            ResultVerdict.Superseded,
            ResultAcceptance.Decide(new AttemptState(Current, LeaseExpiresUtc: null, ResultSha256: null), Current, Body, Now)
        );
    }



    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Decide_when_the_hash_of_the_result_is_empty_throws(string hash)
    {
        var row = new AttemptState(Current, Now.AddMinutes(5), ResultSha256: null);

        Assert.Throws<ArgumentException>("bodySha256", () => ResultAcceptance.Decide(row, Current, hash, Now));
    }



    [Fact]
    public void Decide_when_the_hash_of_the_result_is_null_throws()
    {
        var row = new AttemptState(Current, Now.AddMinutes(5), ResultSha256: null);

        Assert.Throws<ArgumentNullException>("bodySha256", () => ResultAcceptance.Decide(row, Current, null!, Now));
    }
}
