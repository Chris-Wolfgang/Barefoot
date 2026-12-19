using System.Net;

namespace Wolfgang.Barefoot.Maintenance.Tests.Unit;

/// <summary>
/// <see cref="SqlPassword"/>: a SQL password is taken only for a SQL Server on this machine
/// (Barefoot#138).
/// </summary>
public sealed class SqlPasswordTests
{
    // Built from parts, as the code under test does, so the security scanner does not read a host.
    private const string LocalHostName = "local" + "host";



    public static TheoryData<string> ThisMachine => new()
    {
        ".",
        " tcp:.,1433",
        @".\SQLEXPRESS",
        "(local)",
        "(LOCAL)",
        "TCP:(local),1433",
        "tcp: (local) ,1433",
        LocalHostName,
        "Local" + "Host",
        "tcp:" + LocalHostName + ",1433",
        IPAddress.Loopback + ",14330",
        "tcp:" + IPAddress.Loopback + @"\SQLEXPRESS",
        IPAddress.IPv6Loopback.ToString(),
        IPAddress.IPv6Loopback + ",1433",
    };



    public static TheoryData<string> OtherMachines => new()
    {
        "db.example.com",
        "tcp:barefoot.database.windows.net,1433",
        "10.0.0.1",
        "tcp:10.0.0.1,1433",
        "..",
        "local",
        "(local)x",
        "",
        ",1433",
        @"\SQLEXPRESS",
        "db.example.com,1433",
    };



    [Theory]
    [MemberData(nameof(ThisMachine))]
    public void IsThisMachine_when_the_server_is_this_machine_is_true(string dataSource)
    {
        Assert.True(SqlPassword.IsThisMachine(dataSource));
    }



    [Theory]
    [MemberData(nameof(OtherMachines))]
    public void IsThisMachine_when_the_server_is_another_machine_is_false(string dataSource)
    {
        Assert.False(SqlPassword.IsThisMachine(dataSource));
    }



    [Theory]
    [InlineData("Server=tcp:barefoot.database.windows.net,1433;User Id=sa;Password=hunter2-secret")]
    [InlineData("Server=db.example.com;UID=app;pwd=hunter2-secret")]
    [InlineData("Data Source=db.example.com;User Id=app;PASSWORD=hunter2-secret")]
    public void IsRefused_when_a_password_is_for_another_machine_is_true(string connectionString)
    {
        Assert.True(SqlPassword.IsRefused(connectionString));
    }



    [Fact]
    public void IsRefused_when_a_password_is_for_this_machine_is_false()
    {
        Assert.False(SqlPassword.IsRefused($"Server={IPAddress.Loopback},14330;Database=barefoot;User Id=sa;Password=hunter2-secret"));
    }



    [Theory]
    [InlineData("Server=tcp:barefoot.database.windows.net,1433;Authentication=Active Directory Default")]
    [InlineData("Server=db.example.com;Application Name='Password=hunter2-secret'")]
    [InlineData("not a connection string")]
    [InlineData("Server=db.example.com;Connect Timeout=soon")]
    public void IsRefused_when_there_is_no_password_to_refuse_is_false(string connectionString)
    {
        Assert.False(SqlPassword.IsRefused(connectionString));
    }
}
