namespace Wolfgang.Barefoot.ApiClient.Tests.Unit;

public sealed class QueryTests
{
    [Fact]
    public void Of_when_some_values_are_given_appends_them_escaped_in_order_and_leaves_out_the_rest()
    {
        Assert.Equal("searches?b=x%20y&c=%26", Query.Of("searches", ("a", null), ("b", "x y"), ("c", "&")));
    }



    [Fact]
    public void Of_when_no_value_is_given_answers_the_path_alone()
    {
        Assert.Equal("searches", Query.Of("searches", ("a", null)));
    }



    [Fact]
    public void PageOf_when_given_a_page_names_its_four_values()
    {
        Assert.Equal
        (
            [("after", "a"), ("before", "b"), ("sort", "name"), ("size", "25")],
            Query.PageOf(new Contracts.PageRequest("a", "b", "name", 25))
        );
    }
}
