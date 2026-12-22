using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Web.Presentation;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Presentation;

/// <summary>
/// A run priority is shown as the words of the mockup (Barefoot#72).
/// </summary>
public sealed class RunPriorityTextTests
{
    [Fact]
    public void Of_when_given_each_step_gives_its_words_from_the_last_to_run_to_the_first()
    {
        Assert.Equal
        (
            ["Low", "Below normal", "Normal", "Above normal", "High"],
            RunPriorityText.Steps.Select(RunPriorityText.Of)
        );
    }



    [Fact]
    public void Of_when_the_priority_is_not_one_of_the_five_says_what_it_may_be()
    {
        var thrown = Assert.Throws<ArgumentOutOfRangeException>("priority", () => RunPriorityText.Of((RunPriority)5));

        Assert.StartsWith("A run priority is one of the five steps from Low to High.", thrown.Message, StringComparison.Ordinal);
    }
}
