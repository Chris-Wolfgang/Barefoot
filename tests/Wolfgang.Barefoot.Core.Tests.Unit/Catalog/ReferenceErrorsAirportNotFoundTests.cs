using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Catalog;

public sealed class ReferenceErrorsAirportNotFoundTests
{
    [Fact]
    public void AirportNotFound_when_formatted_is_a_404_error_that_names_the_airport()
    {
        Assert.Equal("airport.not_found", ReferenceErrors.AirportNotFound.Name);
        Assert.Equal(404, ReferenceErrors.AirportNotFound.Status);
        Assert.Equal(ErrorSeverity.Error, ReferenceErrors.AirportNotFound.Severity);
        Assert.Equal("There is no airport 7.", ReferenceErrors.AirportNotFound.Format(7));
    }
}
