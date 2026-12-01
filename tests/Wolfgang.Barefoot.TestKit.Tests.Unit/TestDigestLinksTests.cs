namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class TestDigestLinksTests
{
    private static readonly Guid RunId = Guid.Parse("6a718293-a4b5-4c6d-97ef-8091a2b3c4d5");

    private static readonly Guid SearchId = Guid.Parse("7b8293a4-b5c6-4d7e-a8f9-0a1b2c3d4e5f");

    private static readonly Guid ResortId = Guid.Parse("8c93a4b5-c6d7-4e8f-b90a-1b2c3d4e5f60");

    private readonly TestDigestLinks _links = new();



    [Fact]
    public void ForSearch_when_called_names_the_run_and_the_search()
    {
        Assert.Equal
        (
            "https://app.example.com/runs/6a718293-a4b5-4c6d-97ef-8091a2b3c4d5/searches/7b8293a4-b5c6-4d7e-a8f9-0a1b2c3d4e5f",
            _links.ForSearch(RunId, SearchId).AbsoluteUri
        );
    }



    [Fact]
    public void ForResort_when_called_names_the_run_the_search_and_the_resort()
    {
        Assert.Equal
        (
            "https://app.example.com/runs/6a718293-a4b5-4c6d-97ef-8091a2b3c4d5/searches/7b8293a4-b5c6-4d7e-a8f9-0a1b2c3d4e5f/resorts/8c93a4b5-c6d7-4e8f-b90a-1b2c3d4e5f60",
            _links.ForResort(RunId, SearchId, ResortId).AbsoluteUri
        );
    }
}
