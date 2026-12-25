// Copyright (c) 2026 Sergio Hernandez. All rights reserved.

namespace Common.Domain.Time;

public static class DeviceClock
{
    /// <summary>A position dated further ahead than this comes from a wrong clock. Stored, it would win every freshness comparison and freeze the unit's map pin.</summary>
    public static readonly TimeSpan MaxAhead = TimeSpan.FromMinutes(15);

    public static bool IsPlausible(DateTimeOffset reportedAt, DateTimeOffset now) => reportedAt <= now + MaxAhead;
}
