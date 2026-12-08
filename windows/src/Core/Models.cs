using System;
using System.Collections.Generic;

namespace LimitTesting;

sealed record SubMeter(string Id, string Title, double Utilization)
{
    public double Fraction => Math.Clamp(Utilization / 100, 0, 1);
}

sealed record Meter(string Id, string Title, double Utilization, DateTimeOffset? ResetsAt, string? Caption, IReadOnlyList<SubMeter> SubMeters)
{
    public double Fraction => Math.Clamp(Utilization / 100, 0, 1);
}

sealed record InfoRow(string Id, string Title, string Value);

sealed record DateTile(string Label, DateTimeOffset Date, bool IsEstimate);

sealed record Offer(string Id, string Title, string? Detail, DateTimeOffset? ExpiresAt);

sealed record ProviderSnapshot(
    string? Plan,
    DateTile? DateTile,
    IReadOnlyList<Meter> Meters,
    IReadOnlyList<InfoRow> InfoRows,
    IReadOnlyList<Offer> Offers,
    DateTimeOffset FetchedAt)
{
    public bool ReportsUsage => Meters.Count > 0 || InfoRows.Count > 0;
}

sealed record ProviderState(ProviderSnapshot? Snapshot, bool IsLoading, string? ErrorMessage)
{
    public static readonly ProviderState Empty = new(null, false, null);
}

enum UsageLevel
{
    Normal,
    High,
    Critical
}

static class UsageLevels
{
    public static UsageLevel From(double utilization) =>
        utilization >= 95 ? UsageLevel.Critical : utilization >= 80 ? UsageLevel.High : UsageLevel.Normal;
}
