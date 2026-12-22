using Wolfgang.Barefoot.Api.Platform;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Platform;

/// <summary>
/// <see cref="DatabaseStatusOptions"/> names an Azure SQL database, or nothing (Barefoot#130).
/// </summary>
public sealed class DatabaseStatusOptionsTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("/subscriptions/0000/resourceGroups/rg/providers/Microsoft.Sql/servers/sql-1/databases/barefoot")]
    [InlineData("/SUBSCRIPTIONS/0000/resourceGroups/rg/providers/microsoft.sql/servers/sql-1/DATABASES/barefoot")]
    public void IsValid_when_blank_or_a_database_accepts_it(string? resourceId)
    {
        Assert.True(DatabaseStatusOptions.IsValid(resourceId));
    }



    [Theory]
    [InlineData("barefoot")]
    [InlineData("subscriptions/0000/resourceGroups/rg/providers/Microsoft.Sql/servers/sql-1/databases/barefoot")]
    [InlineData("/subscriptions/0000/resourceGroups/rg/providers/Microsoft.Web/sites/app/databases/barefoot")]
    [InlineData("/subscriptions/0000/resourceGroups/rg/providers/Microsoft.Sql/servers/sql-1")]
    [InlineData("/subscriptions/0000/resourceGroups/rg/providers/Microsoft.Sql/servers/sql-1/databases/barefoot?x=1")]
    [InlineData("/subscriptions/0000/resourceGroups/rg/providers/Microsoft.Sql/servers/sql-1/databases/barefoot#x")]
    public void IsValid_when_it_names_no_database_refuses_it(string resourceId)
    {
        Assert.False(DatabaseStatusOptions.IsValid(resourceId));
    }
}
