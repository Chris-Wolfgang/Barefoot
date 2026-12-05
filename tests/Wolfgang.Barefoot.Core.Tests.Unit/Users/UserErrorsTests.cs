using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Users;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Users;

public sealed class UserErrorsTests
{
    [Fact]
    public void NotFound_when_formatted_is_a_404_that_names_the_id()
    {
        var id = Guid.Parse("40000000-0000-4000-8000-000000000002");

        Assert.Equal("user.not_found", UserErrors.NotFound.Name);
        Assert.Equal(404, UserErrors.NotFound.Status);
        Assert.Equal(ErrorSeverity.Error, UserErrors.NotFound.Severity);
        Assert.Equal("There is no person 40000000-0000-4000-8000-000000000002.", UserErrors.NotFound.Format(id));
    }



    [Fact]
    public void CurrentVersion_when_read_is_the_first_version_of_the_terms()
    {
        Assert.Equal(1, Terms.CurrentVersion);
    }



    [Fact]
    public void TermsVersionNotCurrent_when_formatted_is_a_422_warning_that_names_both_versions()
    {
        Assert.Equal("user.terms_version_not_current", UserErrors.TermsVersionNotCurrent.Name);
        Assert.Equal(422, UserErrors.TermsVersionNotCurrent.Status);
        Assert.Equal(ErrorSeverity.Warning, UserErrors.TermsVersionNotCurrent.Severity);
        Assert.Equal
        (
            "Version 2 of the terms is not the one in force. Reload the page and read version 3.",
            UserErrors.TermsVersionNotCurrent.Format(2, 3)
        );
    }



    [Fact]
    public void TimeZoneUnknown_when_formatted_is_a_422_warning_that_quotes_what_was_given()
    {
        Assert.Equal("user.time_zone_unknown", UserErrors.TimeZoneUnknown.Name);
        Assert.Equal(422, UserErrors.TimeZoneUnknown.Status);
        Assert.Equal(ErrorSeverity.Warning, UserErrors.TimeZoneUnknown.Severity);
        Assert.Equal("'soon' is not a time zone the application knows.", UserErrors.TimeZoneUnknown.Format("soon"));
    }



    [Fact]
    public void AdultsNotPositive_when_read_is_a_422_warning()
    {
        Assert.Equal("user.adults_not_positive", UserErrors.AdultsNotPositive.Name);
        Assert.Equal(422, UserErrors.AdultsNotPositive.Status);
        Assert.Equal(ErrorSeverity.Warning, UserErrors.AdultsNotPositive.Severity);
        Assert.Equal("A party has at least 1 adult.", UserErrors.AdultsNotPositive.Format());
    }



    [Fact]
    public void YoungTravellersNegative_when_read_is_a_422_warning()
    {
        Assert.Equal("user.young_travellers_negative", UserErrors.YoungTravellersNegative.Name);
        Assert.Equal(422, UserErrors.YoungTravellersNegative.Status);
        Assert.Equal(ErrorSeverity.Warning, UserErrors.YoungTravellersNegative.Severity);
        Assert.Equal("The number of children and of infants cannot be below 0.", UserErrors.YoungTravellersNegative.Format());
    }
}
