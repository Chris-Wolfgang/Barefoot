using System.Text.Json;
using Wolfgang.Barefoot.Contracts.Catalog;

namespace Wolfgang.Barefoot.Contracts.Tests.Unit.Catalog;

/// <summary>
/// An airport carries its city, so a picker can show it beside the code (Barefoot#67).
/// </summary>
public sealed class AirportResponseCityTests
{
    private static readonly AirportResponse Kingston = new
    (
        Guid.Parse("5d0c6f0e-3a51-4c1d-8a43-1b2c3d4e5f60"),
        "KIN",
        "Norman Manley International",
        "Kingston",
        "America/Jamaica",
        IsDeparture: true,
        IsGateway: true,
        new DateTimeOffset(2026, 11, 7, 6, 0, 0, TimeSpan.Zero),
        SearchCount: null,
        Version: 1
    );



    [Fact]
    public void Serialize_when_given_an_airport_writes_its_city()
    {
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(Kingston, ContractsJson.Default.AirportResponse));

        Assert.Equal("Kingston", json.RootElement.GetProperty("city").GetString());
    }



    [Fact]
    public void Deserialize_when_given_what_Serialize_wrote_keeps_the_city()
    {
        var json = JsonSerializer.Serialize(Kingston, ContractsJson.Default.AirportResponse);

        Assert.Equal
        (
            Kingston,
            JsonSerializer.Deserialize(json, ContractsJson.Default.AirportResponse)
        );
    }
}
