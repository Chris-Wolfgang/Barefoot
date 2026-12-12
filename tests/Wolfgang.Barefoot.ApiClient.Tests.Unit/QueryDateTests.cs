namespace Wolfgang.Barefoot.ApiClient.Tests.Unit;

public sealed class QueryDateTests
{
    [Fact]
    public void DateOf_when_given_a_date_writes_it_as_the_contract_does()
    {
        Assert.Equal("2027-03-06", Query.DateOf(new DateOnly(2027, 3, 6)));
    }



    [Fact]
    public void DateOf_when_given_no_date_answers_null()
    {
        Assert.Null(Query.DateOf(null));
    }
}
