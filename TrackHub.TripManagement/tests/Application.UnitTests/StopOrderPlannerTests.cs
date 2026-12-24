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

using TrackHub.TripManagement.Domain.Routing;

namespace TrackHub.TripManagement.Application.UnitTests;

[TestFixture]
public class StopOrderPlannerTests
{
    [Test]
    public void Two_points_have_one_order()
        => Assert.That(StopOrderPlanner.Plan(new double[,] { { 0, 5 }, { 5, 0 } }, keepLast: false), Is.EqualTo(new[] { 0, 1 }));

    [Test]
    public void Three_points_are_reordered_only_when_the_last_may_move()
    {
        var seconds = new double[,] { { 0, 10, 1 }, { 10, 0, 10 }, { 1, 1, 0 } };

        Assert.Multiple(() =>
        {
            Assert.That(StopOrderPlanner.Plan(seconds, keepLast: false), Is.EqualTo(new[] { 0, 2, 1 }));
            Assert.That(StopOrderPlanner.Plan(seconds, keepLast: true), Is.EqualTo(new[] { 0, 1, 2 }));
        });
    }

    [Test]
    public void Six_points_on_a_line_are_visited_in_line_order()
    {
        var seconds = OnALine(0, 5, 1, 4, 2, 3);

        var free = StopOrderPlanner.Plan(seconds, keepLast: false);
        var lastKept = StopOrderPlanner.Plan(seconds, keepLast: true);

        Assert.Multiple(() =>
        {
            Assert.That(free, Is.EqualTo(new[] { 0, 2, 4, 5, 3, 1 }));
            Assert.That(StopOrderPlanner.TotalSeconds(seconds, free), Is.EqualTo(5));
            Assert.That(lastKept[^1], Is.EqualTo(5));
            Assert.That(StopOrderPlanner.TotalSeconds(seconds, lastKept), Is.EqualTo(7));
        });
    }

    [Test]
    public void A_one_way_matrix_is_followed_in_its_cheap_direction()
    {
        var seconds = new double[,]
        {
            { 0, 10, 1, 10 },
            { 10, 0, 10, 1 },
            { 10, 1, 0, 10 },
            { 10, 10, 10, 0 },
        };

        Assert.That(StopOrderPlanner.Plan(seconds, keepLast: true), Is.EqualTo(new[] { 0, 2, 1, 3 }));
    }

    [Test]
    public void The_given_order_comes_back_when_it_is_already_the_shortest()
        => Assert.That(StopOrderPlanner.Plan(OnALine(0, 1, 2, 3, 4), keepLast: false), Is.EqualTo(new[] { 0, 1, 2, 3, 4 }));

    [Test]
    public void A_plan_is_never_longer_than_the_given_order_and_keeps_its_fixed_ends([Values(true, false)] bool keepLast)
    {
        var random = new Random(20261223);
        for (var round = 0; round < 200; round++)
        {
            var count = random.Next(2, 12);
            var seconds = new double[count, count];
            for (var from = 0; from < count; from++)
            {
                for (var to = 0; to < count; to++)
                {
                    seconds[from, to] = from == to ? 0 : random.Next(1, 1000);
                }
            }

            var plan = StopOrderPlanner.Plan(seconds, keepLast);

            Assert.Multiple(() =>
            {
                Assert.That(plan.Order(), Is.EqualTo(Enumerable.Range(0, count)));
                Assert.That(plan[0], Is.Zero);
                Assert.That(!keepLast || plan[^1] == count - 1, Is.True);
                Assert.That(
                    StopOrderPlanner.TotalSeconds(seconds, plan),
                    Is.LessThanOrEqualTo(StopOrderPlanner.TotalSeconds(seconds, [.. Enumerable.Range(0, count)])));
            });
            Assert.That(StopOrderPlanner.Plan(seconds, keepLast), Is.EqualTo(plan));
        }
    }

    private static double[,] OnALine(params double[] positions)
    {
        var seconds = new double[positions.Length, positions.Length];
        for (var from = 0; from < positions.Length; from++)
        {
            for (var to = 0; to < positions.Length; to++)
            {
                seconds[from, to] = Math.Abs(positions[from] - positions[to]);
            }
        }
        return seconds;
    }
}
