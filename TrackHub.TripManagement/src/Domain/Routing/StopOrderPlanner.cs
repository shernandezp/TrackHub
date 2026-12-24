// Copyright (c) 2026 Sergio Hernandez. All rights reserved.
//
//  Licensed under the Apache License, Version 2.0 (the "License").
//  You may not use this file except in compliance with the License.
//  You may obtain a copy of the License at
//
//      http://www.apache.org/licenses/LICENSE-2.0
//
//  Unless required by applicable law or agreed to in writing, software
//  distributed under the License is distributed on an "AS IS" BASIS,
//  WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
//  See the License for the specific language governing permissions and
//  limitations under the License.
//

namespace TrackHub.TripManagement.Domain.Routing;

public static class StopOrderPlanner
{
    private const double Tolerance = 1e-9;

    /// <summary>
    /// The visiting order of the points of a travel-time matrix: point 0 stays first and, when
    /// <paramref name="keepLast"/>, the last point stays last. The given order comes back when no shorter one is found.
    /// </summary>
    public static int[] Plan(double[,] seconds, bool keepLast)
    {
        var count = seconds.GetLength(0);
        var given = Enumerable.Range(0, count).ToArray();
        var end = keepLast ? count - 1 : count;
        if (end < 3)
        {
            return given;
        }

        var best = NearestNeighbour(seconds, count, end);
        var bestTotal = TotalSeconds(seconds, best);

        var improved = true;
        while (improved)
        {
            improved = false;
            for (var first = 1; first < end - 1; first++)
            {
                for (var last = first + 1; last < end; last++)
                {
                    var candidate = (int[])best.Clone();
                    Array.Reverse(candidate, first, last - first + 1);
                    var total = TotalSeconds(seconds, candidate);
                    if (total < bestTotal - Tolerance)
                    {
                        best = candidate;
                        bestTotal = total;
                        improved = true;
                    }
                }
            }
        }

        return bestTotal < TotalSeconds(seconds, given) - Tolerance ? best : given;
    }

    public static double TotalSeconds(double[,] seconds, IReadOnlyList<int> order)
    {
        var total = 0d;
        for (var i = 1; i < order.Count; i++)
        {
            total += seconds[order[i - 1], order[i]];
        }
        return total;
    }

    private static int[] NearestNeighbour(double[,] seconds, int count, int end)
    {
        var order = new List<int>(count) { 0 };
        var remaining = Enumerable.Range(1, end - 1).ToList();
        while (remaining.Count > 0)
        {
            var from = order[^1];
            var next = remaining.MinBy(candidate => seconds[from, candidate]);
            order.Add(next);
            remaining.Remove(next);
        }

        if (end < count)
        {
            order.Add(count - 1);
        }
        return [.. order];
    }
}
