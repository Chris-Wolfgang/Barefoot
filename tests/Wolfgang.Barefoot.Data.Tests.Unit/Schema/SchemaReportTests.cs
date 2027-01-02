using Wolfgang.Barefoot.Contracts.SystemStatus;
using Wolfgang.Barefoot.Data.Schema;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Schema;

public sealed class SchemaReportTests
{
    private const string First = "20261125193944_InitialCreate";

    private const string Second = "20261201080000_Second";

    private const string Third = "20261215080000_Third";



    [Fact]
    public void Of_when_the_database_is_at_the_expected_schema_says_so()
    {
        var status = new SchemaStatus(Second, Second, pending: [], unknown: []);

        var report = SchemaReport.Of(status);

        Assert.Equal(Second, report.Current);
        Assert.Equal(Second, report.Expected);
        Assert.True(report.UpToDate);
    }



    [Fact]
    public void Of_when_the_database_is_behind_or_ahead_or_empty_reports_both_sides_and_not_up_to_date()
    {
        var behind = new SchemaStatus(First, Third, pending: [Second, Third], unknown: []);
        var ahead = new SchemaStatus(Third, Second, pending: [], unknown: [Third]);
        var empty = new SchemaStatus(current: null, First, pending: [First], unknown: []);

        Assert.Equal(new SchemaResponse(First, Third, UpToDate: false), SchemaReport.Of(behind));
        Assert.Equal(new SchemaResponse(Third, Second, UpToDate: false), SchemaReport.Of(ahead));
        Assert.Equal(new SchemaResponse(Current: null, First, UpToDate: false), SchemaReport.Of(empty));
    }



    [Fact]
    public void Of_when_the_status_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("status", () => SchemaReport.Of(null!));
    }
}
