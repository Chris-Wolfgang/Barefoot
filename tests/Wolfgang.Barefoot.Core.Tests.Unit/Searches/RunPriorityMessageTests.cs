using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Searches;

/// <summary>
/// A run priority that is not one of the five is refused with a sentence that says what it may be
/// (Barefoot#72).
/// </summary>
public sealed class RunPriorityMessageTests
{
    [Fact]
    public void OrderOf_when_the_priority_is_not_one_of_the_five_says_what_it_may_be()
    {
        var thrown = Assert.Throws<ArgumentOutOfRangeException>(() => RunPriorities.OrderOf((RunPriority)5));

        Assert.StartsWith("A run priority is one of the five steps from Low to High.", thrown.Message, StringComparison.Ordinal);
    }
}
