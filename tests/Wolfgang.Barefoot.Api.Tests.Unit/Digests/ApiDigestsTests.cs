using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Api.Digests;
using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Digests;

/// <summary>What the digests of a run need, as <see cref="ApiHost.Create"/> registers it (Barefoot#103).</summary>
public sealed class ApiDigestsTests
{
    [Fact]
    public async Task Create_when_the_barefoot_section_is_set_builds_the_layout_and_links_from_it()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example", "--Barefoot:WebUiBaseUrl=https://app.example.com", "--Barefoot:ProductName=Example Trips"]);

        var layout = app.Services.GetRequiredService<DigestLayout>();
        var link = app.Services.GetRequiredService<IDigestLinks>().ForSearch(Guid.Empty, Guid.Empty);

        Assert.Equal(new DigestLayout("Example Trips", "for Sandals & Beaches resorts", MaxRoomsPerResort: 5), layout);
        Assert.Equal("app.example.com", link.Host);
        Assert.Same(layout, app.Services.GetRequiredService<DigestLayout>());
    }



    [Fact]
    public async Task Create_when_the_barefoot_section_is_not_set_names_the_product_by_its_placeholder_and_starts()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        app.Services.GetRequiredService<IStartupValidator>().Validate();

        Assert.Equal("Barefoot Vacation", app.Services.GetRequiredService<DigestLayout>().ProductName);
    }



    [Fact]
    public async Task Create_when_the_web_ui_address_is_not_a_web_address_refuses_to_start_with_the_key_named()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example", "--Barefoot:WebUiBaseUrl=app.example.com"]);

        var thrown = Assert.Throws<OptionsValidationException>(() => app.Services.GetRequiredService<IStartupValidator>().Validate());

        Assert.Equal(["Barefoot:WebUiBaseUrl is not an absolute http or https address."], thrown.Failures);
    }



    [Fact]
    public void AddDigests_when_given_no_services_throws()
    {
        Assert.Throws<ArgumentNullException>("services", () => ApiDigests.AddDigests(null!));
    }
}
