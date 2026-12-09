/**
 * Copyright (c) 2025 Sergio Hernandez. All rights reserved.
 *
 *  Licensed under the Apache License, Version 2.0 (the "License").
 *  You may not use this file except in compliance with the License.
 *  You may obtain a copy of the License at
 *
 *      http://www.apache.org/licenses/LICENSE-2.0
 *
 *  Unless required by applicable law or agreed to in writing, software
 *  distributed under the License is distributed on an "AS IS" BASIS,
 *  WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 *  See the License for the specific language governing permissions and
 *  limitations under the License.
 */

using TrackHub.Reporting.Domain.Exceptions;
using TrackHub.Reporting.Domain.Records;
using Common.Application.Interfaces;
using Common.Domain.Time;

namespace TrackHub.Reporting.Application.Report.Factory;

/// <summary>
/// The calendar a report is read in: the caller's account zone. Report filters arrive as instants
/// and the module producers store DATES, so the window is converted in the customer's calendar,
/// not the server's.
/// </summary>
public static class ReportCalendar
{
    public const int MaxWindowDays = 400;

    public static Task<AccountTimeZone> ForCallerAsync(IUser user, IAccountTimeZoneResolver zones, CancellationToken cancellationToken)
        => zones.ResolveAsync(user.AccountId ?? throw new UnauthorizedAccessException(), cancellationToken);

    /// <summary>
    /// A report period from the From/To filters: the calendar days of the instants in the account
    /// zone, defaulting to the last month up to today.
    /// </summary>
    public static (DateOnly From, DateOnly To) Period(FilterDto filters, AccountTimeZone? calendar)
    {
        calendar ??= AccountTimeZone.Utc;
        var to = filters.GetDate(FilterNames.To) is { } t ? calendar.DateOf(t) : calendar.Today();
        var from = filters.GetDate(FilterNames.From) is { } f ? calendar.DateOf(f) : to.AddMonths(-1);
        EnsureWithinLimit(to < from, to.DayNumber - from.DayNumber + 1);
        return (from, to);
    }

    /// <summary>
    /// A report window as instants: the From/To filters, defaulting to the last month up to now.
    /// </summary>
    public static (DateTimeOffset From, DateTimeOffset To) Window(FilterDto filters)
    {
        var to = filters.GetDate(FilterNames.To) ?? DateTimeOffset.UtcNow;
        var from = filters.GetDate(FilterNames.From) ?? to.AddMonths(-1);
        EnsureWithinLimit(to < from, (int)Math.Ceiling((to - from).TotalDays));
        return (from, to);
    }

    // A mandatory window for a producer whose cap is tighter than the platform's.
    public static (DateTimeOffset From, DateTimeOffset To) RequiredWindow(FilterDto filters, int maxDays)
    {
        var from = filters.RequireDate(FilterNames.From);
        var to = filters.RequireDate(FilterNames.To);
        EnsureWithinLimit(to <= from, (int)Math.Ceiling((to - from).TotalDays), maxDays);
        return (from, to);
    }

    // The cap counts calendar days inclusively, the same way the producers' validators do.
    private static void EnsureWithinLimit(bool reversed, int days, int maxDays = MaxWindowDays)
    {
        if (reversed)
        {
            throw new ReportWindowInvalidException("The report window must end after it starts.", maxDays);
        }

        if (days > maxDays)
        {
            throw new ReportWindowInvalidException($"The report window is limited to {maxDays} days.", maxDays);
        }
    }
}
