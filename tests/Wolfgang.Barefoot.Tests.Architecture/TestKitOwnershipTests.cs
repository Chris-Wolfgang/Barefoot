using Wolfgang.Barefoot.Tests.Architecture.Rules;
using Wolfgang.Barefoot.Tests.Architecture.Scanning;

namespace Wolfgang.Barefoot.Tests.Architecture;

/// <summary>
/// Test doubles live in the test kit. No other test project defines a fake of its own (a type named as
/// one, or a type that implements a port of the production code whatever it is called), derives a
/// clock, or builds a fake clock without going through <c>TestClock</c>.
/// </summary>
public sealed class TestKitOwnershipTests
{
    private const string ClockPackage = "Microsoft.Extensions.TimeProvider.Testing";



    [Fact]
    public async Task DoublesOutsideTheKitIn_when_given_the_repository_reports_nothing()
    {
        var sources = await RepositoryFiles.TestSourcesAsync();
        var ports = TestSourceRules.PortsIn(await RepositoryFiles.SourcesUnderAsync(TestSourceRules.ProductionDirectory));

        Assert.NotEmpty(sources);
        Assert.Contains("IRunStore", ports);
        Assert.Empty(TestSourceRules.DoublesOutsideTheKitIn(sources, ports));
    }



    [Fact]
    public async Task ProjectsAsync_when_read_shows_only_the_test_kit_referencing_the_fake_clock_package()
    {
        var projects = await RepositoryFiles.ProjectsAsync();

        var owners = projects
            .Where(project => project.PackageReferences.Contains(ClockPackage, StringComparer.OrdinalIgnoreCase))
            .Select(project => project.Name);

        Assert.Equal([ProjectLayoutRules.TestKit], owners);
    }



    [Fact]
    public void DoublesOutsideTheKitIn_when_a_test_project_defines_its_own_reports_each()
    {
        var sources = new[]
        {
            new SourceFile
            (
                "tests/Wolfgang.Barefoot.Core.Tests.Unit/Doubles.cs",
                """
                internal sealed class FakeBookingClient : IBookingClient { }

                internal sealed class ClockStub { }

                internal sealed class FrozenClock : TimeProvider { }

                internal sealed class Fakery { }

                public sealed class WindowTests
                {
                    public void Run()
                    {
                        var clock = new FakeTimeProvider(start);
                        var other = new Microsoft.Extensions.Time.Testing.FakeTimeProvider();
                        var fine = TestClock.Create();
                    }
                }
                """
            ),
            new SourceFile
            (
                "tests/Wolfgang.Barefoot.TestKit/FakeBookingClient.cs",
                """
                public sealed class FakeBookingClient : IBookingClient
                {
                    private readonly FakeTimeProvider _clock = new FakeTimeProvider();
                }
                """
            ),
        };

        Assert.Equal
        (
            [
                "tests/Wolfgang.Barefoot.Core.Tests.Unit/Doubles.cs: ClockStub is named as a test double",
                "tests/Wolfgang.Barefoot.Core.Tests.Unit/Doubles.cs: FakeBookingClient is named as a test double",
                "tests/Wolfgang.Barefoot.Core.Tests.Unit/Doubles.cs: FrozenClock derives from a clock",
                "tests/Wolfgang.Barefoot.Core.Tests.Unit/Doubles.cs: constructs FakeTimeProvider instead of asking TestClock",
            ],
            TestSourceRules.DoublesOutsideTheKitIn(sources, ports: [])
        );
    }



    [Fact]
    public void PortsIn_when_given_production_sources_names_every_interface_and_the_package_ports()
    {
        var sources = new[]
        {
            new SourceFile
            (
                "src/Wolfgang.Barefoot.Core/Runs/IRunStore.cs",
                """
                namespace Wolfgang.Barefoot.Core.Runs;

                public interface IRunStore { }

                internal interface IPage<T> { }

                public sealed class RunState { }
                """
            ),
            new SourceFile("src/Wolfgang.Barefoot.Core/Access/ICaller.cs", "public interface ICaller { }"),
        };

        Assert.Equal
        (
            ["HttpMessageHandler", "IAuditUserProvider", "ICaller", "IErrorBoundaryLogger", "ILogger", "ILoggerProvider", "IPage", "IRunStore", "ITokenAcquisition"],
            TestSourceRules.PortsIn(sources)
        );
    }



    [Fact]
    public void DoublesOutsideTheKitIn_when_a_test_project_implements_a_package_port_reports_it_and_not_the_kit()
    {
        var sources = new[]
        {
            new SourceFile
            (
                "tests/Wolfgang.Barefoot.Api.Tests.Unit/Readiness/WatchedTests.cs",
                """
                public sealed class WatchedTests
                {
                    private sealed class Recording(RecordingLogger log) : Microsoft.Extensions.Logging.ILoggerProvider { }
                }
                """
            ),
            new SourceFile
            (
                "tests/Wolfgang.Barefoot.TestKit/RecordingLoggerProvider.cs",
                "public sealed class RecordingLoggerProvider : ILoggerProvider { }"
            ),
            new SourceFile
            (
                "tests/Wolfgang.Barefoot.TestKit/RecordingHttpHandler.cs",
                "public sealed class RecordingHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler { }"
            ),
        };

        Assert.Equal
        (
            ["tests/Wolfgang.Barefoot.Api.Tests.Unit/Readiness/WatchedTests.cs: Recording implements ILoggerProvider, which makes it a test double"],
            TestSourceRules.DoublesOutsideTheKitIn(sources, TestSourceRules.PortsIn([]))
        );
    }



    [Fact]
    public void DoublesOutsideTheKitIn_when_a_type_implements_a_port_under_any_name_reports_it()
    {
        var sources = new[]
        {
            new SourceFile
            (
                "tests/Wolfgang.Barefoot.Data.Tests.Unit/Audit/Helpers.cs",
                """
                public sealed class CallerTests
                {
                    private sealed class Caller : ICaller { }

                    private sealed class FixedUser(AuditUser user) : Wolfgang.AuditTrail.IAuditUserProvider { }

                    private sealed record InMemoryPage(int Size) : IDisposable, global::Wolfgang.Barefoot.Core.Paging.IPage<int>;

                    private readonly struct RecordingStore : IRunStore, ICaller { }

                    private sealed class Sample : IDisposable, IEquatable<Sample> { }

                    private sealed record Plain(int Size);
                }
                """
            ),
            new SourceFile
            (
                "tests/Wolfgang.Barefoot.TestKit/InMemoryRunStore.cs",
                "public sealed class InMemoryRunStore : IRunStore { }"
            ),
        };

        Assert.Equal
        (
            [
                "tests/Wolfgang.Barefoot.Data.Tests.Unit/Audit/Helpers.cs: Caller implements ICaller, which makes it a test double",
                "tests/Wolfgang.Barefoot.Data.Tests.Unit/Audit/Helpers.cs: FixedUser implements IAuditUserProvider, which makes it a test double",
                "tests/Wolfgang.Barefoot.Data.Tests.Unit/Audit/Helpers.cs: InMemoryPage implements IPage, which makes it a test double",
                "tests/Wolfgang.Barefoot.Data.Tests.Unit/Audit/Helpers.cs: RecordingStore implements ICaller, which makes it a test double",
                "tests/Wolfgang.Barefoot.Data.Tests.Unit/Audit/Helpers.cs: RecordingStore implements IRunStore, which makes it a test double",
            ],
            TestSourceRules.DoublesOutsideTheKitIn(sources, ports: ["IAuditUserProvider", "ICaller", "IPage", "IRunStore"])
        );
    }



    [Fact]
    public void DoublesOutsideTheKitIn_when_a_record_or_a_struct_is_named_as_a_double_or_derives_a_clock_reports_it()
    {
        var sources = new[]
        {
            new SourceFile
            (
                "tests/Wolfgang.Barefoot.Core.Tests.Unit/Records.cs",
                """
                internal sealed record FakeBooking(string Code);

                internal readonly record struct PriceStub(decimal Amount);

                internal sealed record FrozenClock : TimeProvider;

                internal sealed record Booking(string Code);
                """
            ),
        };

        Assert.Equal
        (
            [
                "tests/Wolfgang.Barefoot.Core.Tests.Unit/Records.cs: FakeBooking is named as a test double",
                "tests/Wolfgang.Barefoot.Core.Tests.Unit/Records.cs: FrozenClock derives from a clock",
                "tests/Wolfgang.Barefoot.Core.Tests.Unit/Records.cs: PriceStub is named as a test double",
            ],
            TestSourceRules.DoublesOutsideTheKitIn(sources, ports: [])
        );
    }



    [Theory]
    [InlineData("FakeTimeProvider clock = new(start);")]
    [InlineData("FakeTimeProvider? clock = new();")]
    [InlineData("Microsoft.Extensions.Time.Testing.FakeTimeProvider clock = new();")]
    public void DoublesOutsideTheKitIn_when_a_local_is_a_fake_clock_built_without_its_type_name_reports_it(string statement)
    {
        var source = new SourceFile
        (
            "tests/Wolfgang.Barefoot.Core.Tests.Unit/WindowTests.cs",
            $"public sealed class WindowTests {{ public void Run() {{ {statement} }} }}"
        );

        Assert.Equal
        (
            ["tests/Wolfgang.Barefoot.Core.Tests.Unit/WindowTests.cs: constructs FakeTimeProvider instead of asking TestClock"],
            TestSourceRules.DoublesOutsideTheKitIn([source], ports: [])
        );
    }



    [Theory]
    [InlineData("private readonly FakeTimeProvider _clock = new();")]
    [InlineData("private FakeTimeProvider Clock { get; } = new(start);")]
    public void DoublesOutsideTheKitIn_when_a_field_or_a_property_is_a_fake_clock_built_without_its_type_name_reports_it(string member)
    {
        var source = new SourceFile
        (
            "tests/Wolfgang.Barefoot.Core.Tests.Unit/WindowTests.cs",
            $"public sealed class WindowTests {{ {member} }}"
        );

        Assert.Equal
        (
            ["tests/Wolfgang.Barefoot.Core.Tests.Unit/WindowTests.cs: constructs FakeTimeProvider instead of asking TestClock"],
            TestSourceRules.DoublesOutsideTheKitIn([source], ports: [])
        );
    }



    [Fact]
    public void DoublesOutsideTheKitIn_when_new_without_a_type_name_builds_something_else_reports_nothing()
    {
        var source = new SourceFile
        (
            "tests/Wolfgang.Barefoot.Core.Tests.Unit/WindowTests.cs",
            """
            public sealed class WindowTests
            {
                private readonly List<int> _numbers = new();

                private Dictionary<string, int> Counts { get; } = new();

                public void Run()
                {
                    StringBuilder text = new();
                    Use(new());
                    _clock = new();
                }
            }
            """
        );

        Assert.Empty(TestSourceRules.DoublesOutsideTheKitIn([source], ports: []));
    }
}
