using Wolfgang.Barefoot.Tests.Architecture.Rules;
using Wolfgang.Barefoot.Tests.Architecture.Scanning;

namespace Wolfgang.Barefoot.Tests.Architecture;

/// <summary>
/// DESIGN §2: <c>Scraper</c>, <c>Admin</c> and <c>Web</c> never reference <c>Data</c> or a data-access
/// package; <c>Admin</c> never references <c>Obe</c>; <c>Maintenance</c> never references
/// <c>ApiClient</c> or <c>Obe</c>; <c>Api</c> never references <c>Obe</c>; <c>Api</c> and <c>Web</c> never
/// reference <c>Hosting</c>; <c>Core</c>,
/// <c>Contracts</c> and <c>Presentation</c> reference no framework and no data-access package, except
/// that <c>Core</c> may hold <c>Wolfgang.AuditTrail.Abstractions</c> (ADR 0017 §8); <c>Contracts</c> references no
/// project and <c>Core</c> only <c>Contracts</c>; <c>Data</c> and <c>Business</c> reference only
/// <c>Core</c> and <c>Contracts</c>, so neither references the other; <c>Hosting</c> references no
/// project; <c>Maintenance</c> references only <c>Data</c> and <c>Hosting</c>; <c>Obe</c> references
/// only <c>Contracts</c> and <c>ApiClient</c> only <c>Core</c>.
/// </summary>
public sealed class ProjectDependencyTests
{
    [Fact]
    public async Task ViolationsIn_when_given_the_repository_reports_nothing()
    {
        var projects = await RepositoryFiles.ProjectsAsync();

        Assert.NotEmpty(projects);
        Assert.Empty(ProjectDependencyRules.ViolationsIn(projects));
    }



    [Fact]
    public void ViolationsIn_when_a_client_references_Data_reports_the_project()
    {
        var projects = new[]
        {
            Project("Wolfgang.Barefoot.Web", projects: ["Wolfgang.Barefoot.Data", "Wolfgang.Barefoot.ApiClient"]),
            Project("Wolfgang.Barefoot.Data"),
            Project("Wolfgang.Barefoot.ApiClient"),
        };

        Assert.Equal
        (
            ["Wolfgang.Barefoot.Web: project Wolfgang.Barefoot.Data"],
            ProjectDependencyRules.ViolationsIn(projects)
        );
    }



    [Fact]
    public void ViolationsIn_when_a_client_reaches_Data_through_another_project_reports_the_project()
    {
        var projects = new[]
        {
            Project("Wolfgang.Barefoot.Scraper", projects: ["Wolfgang.Barefoot.Relay"]),
            Project("Wolfgang.Barefoot.Relay", projects: ["Wolfgang.Barefoot.Shared"]),
            Project("Wolfgang.Barefoot.Shared", projects: ["Wolfgang.Barefoot.Data", "Wolfgang.Barefoot.Relay"]),
            Project("Wolfgang.Barefoot.Data"),
        };

        Assert.Equal
        (
            ["Wolfgang.Barefoot.Scraper: project Wolfgang.Barefoot.Data"],
            ProjectDependencyRules.ViolationsIn(projects)
        );
    }



    [Fact]
    public void ViolationsIn_when_a_client_has_a_data_package_reports_the_package()
    {
        var projects = new[]
        {
            Project("Wolfgang.Barefoot.Admin", packages: ["Microsoft.EntityFrameworkCore.SqlServer", "System.CommandLine"]),
            Project("Wolfgang.Barefoot.Web", projects: ["Wolfgang.Barefoot.Shared"]),
            Project("Wolfgang.Barefoot.Shared", packages: ["dapper"]),
        };

        Assert.Equal
        (
            [
                "Wolfgang.Barefoot.Admin: package Microsoft.EntityFrameworkCore.SqlServer",
                "Wolfgang.Barefoot.Web: package dapper",
            ],
            ProjectDependencyRules.ViolationsIn(projects)
        );
    }



    [Fact]
    public void ViolationsIn_when_Core_has_the_audit_abstractions_reports_nothing_for_Core_or_a_client()
    {
        var projects = new[]
        {
            Project("Wolfgang.Barefoot.Core", projects: ["Wolfgang.Barefoot.Contracts"], packages: ["Wolfgang.AuditTrail.Abstractions"]),
            Project("Wolfgang.Barefoot.Contracts"),
            Project("Wolfgang.Barefoot.Web", projects: ["Wolfgang.Barefoot.Core"]),
        };

        Assert.Empty(ProjectDependencyRules.ViolationsIn(projects));
    }



    [Fact]
    public void ViolationsIn_when_Core_has_another_package_of_the_audit_family_reports_it_for_Core_and_each_client()
    {
        var projects = new[]
        {
            Project("Wolfgang.Barefoot.Core", projects: ["Wolfgang.Barefoot.Contracts"], packages: ["Wolfgang.AuditTrail.EntityFrameworkCore"]),
            Project("Wolfgang.Barefoot.Contracts"),
            Project("Wolfgang.Barefoot.Admin", projects: ["Wolfgang.Barefoot.Core"]),
        };

        Assert.Equal
        (
            [
                "Wolfgang.Barefoot.Admin: package Wolfgang.AuditTrail.EntityFrameworkCore",
                "Wolfgang.Barefoot.Core: package Wolfgang.AuditTrail.EntityFrameworkCore",
            ],
            ProjectDependencyRules.ViolationsIn(projects)
        );
    }



    [Fact]
    public void ViolationsIn_when_the_Api_or_Web_host_references_Hosting_reports_the_project()
    {
        var projects = new[]
        {
            Project("Wolfgang.Barefoot.Api", projects: ["Wolfgang.Barefoot.Hosting"]),
            Project("Wolfgang.Barefoot.Web", projects: ["Wolfgang.Barefoot.Hosting"]),
            Project("Wolfgang.Barefoot.Maintenance", projects: ["Wolfgang.Barefoot.Hosting"]),
            Project("Wolfgang.Barefoot.Hosting"),
        };

        Assert.Equal
        (
            [
                "Wolfgang.Barefoot.Api: project Wolfgang.Barefoot.Hosting",
                "Wolfgang.Barefoot.Web: project Wolfgang.Barefoot.Hosting",
            ],
            ProjectDependencyRules.ViolationsIn(projects)
        );
    }



    [Fact]
    public void ViolationsIn_when_a_host_references_Obe_against_the_design_reports_the_project()
    {
        var projects = new[]
        {
            Project("Wolfgang.Barefoot.Admin", projects: ["Wolfgang.Barefoot.Obe"]),
            Project("Wolfgang.Barefoot.Api", projects: ["Wolfgang.Barefoot.Obe"]),
            Project("Wolfgang.Barefoot.Maintenance", projects: ["Wolfgang.Barefoot.Obe", "Wolfgang.Barefoot.ApiClient"]),
            Project("Wolfgang.Barefoot.Scraper", projects: ["Wolfgang.Barefoot.Obe"]),
        };

        Assert.Equal
        (
            [
                "Wolfgang.Barefoot.Admin: project Wolfgang.Barefoot.Obe",
                "Wolfgang.Barefoot.Api: project Wolfgang.Barefoot.Obe",
                "Wolfgang.Barefoot.Maintenance: project Wolfgang.Barefoot.ApiClient",
                "Wolfgang.Barefoot.Maintenance: project Wolfgang.Barefoot.Obe",
            ],
            ProjectDependencyRules.ViolationsIn(projects)
        );
    }



    [Fact]
    public void ViolationsIn_when_Core_uses_a_framework_reports_the_package_the_reference_and_the_sdk()
    {
        var projects = new[]
        {
            ProjectFile.Parse
            (
                "src/Wolfgang.Barefoot.Core/Wolfgang.Barefoot.Core.csproj",
                """
                <Project Sdk="Microsoft.NET.Sdk.Web">
                  <ItemGroup>
                    <FrameworkReference Include="Microsoft.AspNetCore.App" />
                    <PackageReference Include="Microsoft.Playwright" Version="1.0.0" />
                    <PackageReference Include="Microsoft.Extensions.Logging.Abstractions" Version="10.0.0" />
                  </ItemGroup>
                </Project>
                """
            ),
        };

        Assert.Equal
        (
            [
                "Wolfgang.Barefoot.Core: framework reference Microsoft.AspNetCore.App",
                "Wolfgang.Barefoot.Core: package Microsoft.Playwright",
                "Wolfgang.Barefoot.Core: sdk Microsoft.NET.Sdk.Web",
            ],
            ProjectDependencyRules.ViolationsIn(projects)
        );
    }



    [Fact]
    public void ViolationsIn_when_Contracts_references_a_project_or_Core_another_than_Contracts_reports_each()
    {
        var projects = new[]
        {
            Project("Wolfgang.Barefoot.Contracts", projects: ["Wolfgang.Barefoot.Core"]),
            Project("Wolfgang.Barefoot.Core", projects: ["Wolfgang.Barefoot.Contracts", "Wolfgang.Barefoot.Presentation"]),
            Project("Wolfgang.Barefoot.Presentation"),
        };

        Assert.Equal
        (
            [
                "Wolfgang.Barefoot.Contracts: project Wolfgang.Barefoot.Core",
                "Wolfgang.Barefoot.Core: project Wolfgang.Barefoot.Presentation",
            ],
            ProjectDependencyRules.ViolationsIn(projects)
        );
    }



    [Fact]
    public void ViolationsIn_when_Data_and_Business_reference_each_other_reports_both()
    {
        var projects = new[]
        {
            Project("Wolfgang.Barefoot.Data", projects: ["Wolfgang.Barefoot.Core", "Wolfgang.Barefoot.Business"]),
            Project("Wolfgang.Barefoot.Business", projects: ["Wolfgang.Barefoot.Contracts", "Wolfgang.Barefoot.Data"]),
        };

        Assert.Equal
        (
            [
                "Wolfgang.Barefoot.Business: project Wolfgang.Barefoot.Data",
                "Wolfgang.Barefoot.Data: project Wolfgang.Barefoot.Business",
            ],
            ProjectDependencyRules.ViolationsIn(projects)
        );
    }



    [Fact]
    public void ViolationsIn_when_Hosting_references_a_project_or_Maintenance_another_than_Data_and_Hosting_reports_each()
    {
        var projects = new[]
        {
            Project("Wolfgang.Barefoot.Hosting", projects: ["Wolfgang.Barefoot.Data"]),
            Project
            (
                "Wolfgang.Barefoot.Maintenance",
                projects: ["Wolfgang.Barefoot.Data", "Wolfgang.Barefoot.Hosting", "Wolfgang.Barefoot.Business", "Wolfgang.Barefoot.Core"]
            ),
        };

        Assert.Equal
        (
            [
                "Wolfgang.Barefoot.Hosting: project Wolfgang.Barefoot.Data",
                "Wolfgang.Barefoot.Maintenance: project Wolfgang.Barefoot.Business",
                "Wolfgang.Barefoot.Maintenance: project Wolfgang.Barefoot.Core",
            ],
            ProjectDependencyRules.ViolationsIn(projects)
        );
    }



    [Fact]
    public void ViolationsIn_when_Obe_references_a_project_other_than_Contracts_reports_the_project()
    {
        var projects = new[]
        {
            Project
            (
                "Wolfgang.Barefoot.Obe",
                projects: ["Wolfgang.Barefoot.Contracts", "Wolfgang.Barefoot.Data"],
                packages: ["Microsoft.EntityFrameworkCore.SqlServer"]
            ),
            Project("Wolfgang.Barefoot.Contracts"),
            Project("Wolfgang.Barefoot.Data", projects: ["Wolfgang.Barefoot.Contracts", "Wolfgang.Barefoot.Core"]),
            Project("Wolfgang.Barefoot.Core", projects: ["Wolfgang.Barefoot.Contracts"]),
        };

        Assert.Equal
        (
            ["Wolfgang.Barefoot.Obe: project Wolfgang.Barefoot.Data"],
            ProjectDependencyRules.ViolationsIn(projects)
        );
    }



    [Fact]
    public void ViolationsIn_when_ApiClient_references_a_project_other_than_Core_reports_the_project()
    {
        var projects = new[]
        {
            Project("Wolfgang.Barefoot.ApiClient", projects: ["Wolfgang.Barefoot.Core", "Wolfgang.Barefoot.Data"]),
            Project("Wolfgang.Barefoot.Core", projects: ["Wolfgang.Barefoot.Contracts"]),
            Project("Wolfgang.Barefoot.Contracts"),
            Project("Wolfgang.Barefoot.Data", projects: ["Wolfgang.Barefoot.Contracts", "Wolfgang.Barefoot.Core"]),
        };

        Assert.Equal
        (
            ["Wolfgang.Barefoot.ApiClient: project Wolfgang.Barefoot.Data"],
            ProjectDependencyRules.ViolationsIn(projects)
        );
    }



    [Fact]
    public void ViolationsIn_when_Contracts_has_a_framework_package_reports_it_for_everything_above()
    {
        var projects = new[]
        {
            Project("Wolfgang.Barefoot.Core", projects: ["Wolfgang.Barefoot.Contracts"]),
            Project("Wolfgang.Barefoot.Contracts", packages: ["Microsoft.AspNetCore.Http.Abstractions"]),
        };

        Assert.Equal
        (
            [
                "Wolfgang.Barefoot.Contracts: package Microsoft.AspNetCore.Http.Abstractions",
                "Wolfgang.Barefoot.Core: package Microsoft.AspNetCore.Http.Abstractions",
            ],
            ProjectDependencyRules.ViolationsIn(projects)
        );
    }



    [Fact]
    public void ViolationsIn_when_a_shared_build_file_adds_a_framework_or_data_package_reports_it_for_each_project_under_it()
    {
        var buildFiles = new[]
        {
            ProjectFile.Parse
            (
                "src/Directory.Build.props",
                """
                <Project>
                  <ItemGroup>
                    <PackageReference Include="Microsoft.EntityFrameworkCore" Version="10.0.0" />
                    <FrameworkReference Include="Microsoft.AspNetCore.App" />
                  </ItemGroup>
                </Project>
                """
            ),
        };
        var projects = new[]
        {
            Project("Wolfgang.Barefoot.Contracts"),
            Project("Wolfgang.Barefoot.Admin"),
        };

        Assert.Empty(ProjectDependencyRules.ViolationsIn(projects));
        Assert.Equal
        (
            [
                "Wolfgang.Barefoot.Admin: package Microsoft.EntityFrameworkCore",
                "Wolfgang.Barefoot.Contracts: framework reference Microsoft.AspNetCore.App",
                "Wolfgang.Barefoot.Contracts: package Microsoft.EntityFrameworkCore",
            ],
            ProjectDependencyRules.ViolationsIn([.. projects.Select(project => project.WithSharedItemsFrom(buildFiles))])
        );
    }



    [Fact]
    public void ViolationsIn_when_Presentation_reaches_a_framework_through_another_project_reports_it()
    {
        var projects = new[]
        {
            Project("Wolfgang.Barefoot.Presentation", projects: ["Wolfgang.Barefoot.Core"]),
            Project("Wolfgang.Barefoot.Core", packages: ["Microsoft.AspNetCore.Components"]),
        };

        Assert.Equal
        (
            [
                "Wolfgang.Barefoot.Core: package Microsoft.AspNetCore.Components",
                "Wolfgang.Barefoot.Presentation: package Microsoft.AspNetCore.Components",
            ],
            ProjectDependencyRules.ViolationsIn(projects)
        );
    }



    [Fact]
    public void ViolationsIn_when_every_project_follows_the_design_reports_nothing()
    {
        var projects = new[]
        {
            Project("Wolfgang.Barefoot.Core", projects: ["Wolfgang.Barefoot.Contracts"]),
            Project("Wolfgang.Barefoot.Contracts"),
            Project("Wolfgang.Barefoot.Data", projects: ["Wolfgang.Barefoot.Core"], packages: ["Microsoft.EntityFrameworkCore.SqlServer"]),
            Project("Wolfgang.Barefoot.Api", projects: ["Wolfgang.Barefoot.Data"]),
            Project("Wolfgang.Barefoot.ApiClient", projects: ["Wolfgang.Barefoot.Core"]),
            Project("Wolfgang.Barefoot.Scraper", projects: ["Wolfgang.Barefoot.ApiClient", "Wolfgang.Barefoot.Obe"]),
            Project("Wolfgang.Barefoot.Obe", packages: ["Microsoft.Playwright"]),
            Project("Wolfgang.Barefoot.Maintenance", projects: ["Wolfgang.Barefoot.Data"]),
            Project("Wolfgang.Barefoot.Web", projects: ["Wolfgang.Barefoot.ApiClient", "Wolfgang.Barefoot.Missing"]),
        };

        Assert.Empty(ProjectDependencyRules.ViolationsIn(projects));
    }



    [Theory]
    [InlineData("Dapper", "Dapper", true)]
    [InlineData("dapper.contrib", "Dapper", true)]
    [InlineData("DapperExtensions", "Dapper", false)]
    [InlineData("Microsoft.Data.Sqlite.Core", "Microsoft.Data.Sqlite", true)]
    public void IsInFamily_when_given_an_id_matches_the_family_and_ids_under_it
    (
        string packageId,
        string family,
        bool expected
    )
    {
        Assert.Equal(expected, ProjectDependencyRules.IsInFamily(packageId, family));
    }



    private static ProjectFile Project
    (
        string name,
        string[]? projects = null,
        string[]? packages = null
    )
    {
        var items = (projects ?? [])
            .Select(reference => $"<ProjectReference Include=\"..\\{reference}\\{reference}.csproj\" />")
            .Concat((packages ?? []).Select(id => $"<PackageReference Include=\"{id}\" Version=\"1.0.0\" />"));

        return ProjectFile.Parse
        (
            $"src/{name}/{name}.csproj",
            $"<Project Sdk=\"Microsoft.NET.Sdk\"><ItemGroup>{string.Concat(items)}</ItemGroup></Project>"
        );
    }
}
