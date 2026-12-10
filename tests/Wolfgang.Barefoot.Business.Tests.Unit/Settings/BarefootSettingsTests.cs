using System.Reflection;
using Wolfgang.Barefoot.Business.Settings;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Settings;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Settings;

/// <summary>
/// The registry of every setting the application reads (ADR 0011 §2).
/// </summary>
public sealed class BarefootSettingsTests
{
    [Fact]
    public void Registry_when_read_holds_every_setting_key_core_declares()
    {
        var declared = typeof(ISettings)
            .Assembly
            .GetExportedTypes()
            .Where(type => type is { IsAbstract: true, IsSealed: true })
            .SelectMany(type => type.GetFields(BindingFlags.Public | BindingFlags.Static))
            .Select(field => field.GetValue(obj: null))
            .OfType<SettingKey>()
            .Select(key => key.Name)
            .Order(StringComparer.Ordinal);

        Assert.Equal
        (
            declared,
            BarefootSettings.Registry.All.Select(entry => entry.Key.Name)
        );
    }



    [Fact]
    public void Registry_when_read_holds_the_settings_of_runs()
    {
        Assert.Same(RunSettings.LeaseSeconds, BarefootSettings.Registry.Find("run.lease_seconds")!.Key);
    }
}
