using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Results;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Results;

public sealed class ResultErrorsTests
{
    [Fact]
    public void FlightSetNotFound_when_formatted_is_a_404_error_that_names_the_flight_set()
    {
        Assert.Equal("result.flight_set_not_found", ResultErrors.FlightSetNotFound.Name);
        Assert.Equal(404, ResultErrors.FlightSetNotFound.Status);
        Assert.Equal(ErrorSeverity.Error, ResultErrors.FlightSetNotFound.Severity);
        Assert.Equal("There is no flight set 7.", ResultErrors.FlightSetNotFound.Format(7));
    }
}
