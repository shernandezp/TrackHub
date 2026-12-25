// Copyright (c) 2026 Sergio Hernandez. All rights reserved.

namespace TrackHub.Reporting.Domain.Helpers;

public static class UniqueNames
{
    /// <summary>Numbers a repeated name, as in "Type", "Type (2)": a sheet refuses two columns with one header.</summary>
    public static IReadOnlyList<string> Of(IEnumerable<string> names)
    {
        var taken = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
        var unique = new List<string>();
        foreach (var name in names)
        {
            var candidate = name;
            for (var copy = 2; !taken.Add(candidate); copy++)
            {
                candidate = $"{name} ({copy})";
            }

            unique.Add(candidate);
        }

        return unique;
    }
}
