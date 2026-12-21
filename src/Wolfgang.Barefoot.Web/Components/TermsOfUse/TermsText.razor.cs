using System.Globalization;
using Wolfgang.Barefoot.Core.Users;

namespace Wolfgang.Barefoot.Web.Components.TermsOfUse;

/// <summary>
/// The terms of use a person accepts once per version (ADR 0008 §6): the text alone, for the dialog that
/// asks and for any page that shows it again.
/// </summary>
public sealed partial class TermsText
{
    /// <summary>
    /// Which text this is: the version in force (<see cref="Terms.CurrentVersion"/>, the one the API holds
    /// people to) and the day it was written.
    /// </summary>
    internal static readonly string Edition = string.Create(CultureInfo.InvariantCulture, $"v{Terms.CurrentVersion} · 2026-11-06");
}
