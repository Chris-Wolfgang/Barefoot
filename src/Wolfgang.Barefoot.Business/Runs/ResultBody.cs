using System.Security.Cryptography;
using System.Text.Json;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Core.Entities;

namespace Wolfgang.Barefoot.Business.Runs;

/// <summary>
/// What a reported result says, and the hash that tells one body from another (ADR 0003, attempt
/// token; ADR 0017 §9).
/// </summary>
public static class ResultBody
{
    /// <summary>
    /// Where a room lookup stands once this result is stored, or <see langword="null"/> when the
    /// result does not say exactly one thing.
    /// </summary>
    /// <param name="result">The reported result.</param>
    public static WorkStatus? StatusOf(RoomsResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        return StatusOf(result.Rooms is not null, result.SkippedPrices, result.Error, result.NotAvailable);
    }



    /// <summary>
    /// Where a flight set stands once this result is stored, or <see langword="null"/> when the
    /// result does not say exactly one thing.
    /// </summary>
    /// <param name="result">The reported result.</param>
    public static WorkStatus? StatusOf(FlightsResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        return StatusOf(result.Options is not null, result.SkippedPrices, result.Error, result.NotAvailable);
    }



    /// <summary>
    /// The SHA-256 of the result, as 64 lower-case hexadecimal digits. Two results with the same
    /// content have the same hash.
    /// </summary>
    /// <param name="result">The reported result.</param>
    public static string Sha256Of(RoomsResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        return Sha256(JsonSerializer.SerializeToUtf8Bytes(result));
    }



    /// <inheritdoc cref="Sha256Of(RoomsResult)"/>
    public static string Sha256Of(FlightsResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        return Sha256(JsonSerializer.SerializeToUtf8Bytes(result));
    }



    /// <summary>
    /// A result says exactly one thing: what the site showed, why the lookup failed, or that the
    /// site does not offer what was asked. An error or a "not available" without text says nothing,
    /// and skipped prices come only with what the site showed (Barefoot#916).
    /// </summary>
    private static WorkStatus? StatusOf(bool hasFindings, IReadOnlyList<SkippedPrice>? skipped, string? error, string? notAvailable)
    {
        var failed = error is not null;
        var notOffered = notAvailable is not null;

        if (hasFindings)
        {
            return failed || notOffered ? null : WorkStatus.Succeeded;
        }

        if (skipped is not null)
        {
            return null;
        }

        if (failed == notOffered)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(failed ? error : notAvailable))
        {
            return null;
        }

        return failed ? WorkStatus.Failed : WorkStatus.NotAvailable;
    }



    private static string Sha256(byte[] body)
    {
        return Convert.ToHexStringLower(SHA256.HashData(body));
    }
}
