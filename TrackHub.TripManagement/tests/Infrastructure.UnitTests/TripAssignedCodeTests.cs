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

using Common.Application.Interfaces;
using Common.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Moq;
using TrackHub.TripManagement.Domain.Records;
using TrackHub.TripManagement.Infrastructure.TripDB.Writers;

namespace Infrastructure.UnitTests;

[TestFixture]
public class TripAssignedCodeTests
{
    private const string Head = "VJ-261222-";

    private static IUser User()
    {
        var user = new Mock<IUser>();
        user.SetupGet(u => u.PrincipalType).Returns(PrincipalType.User);
        user.SetupGet(u => u.UserId).Returns(Guid.Parse("99999999-9999-9999-9999-999999999999"));
        return user.Object;
    }

    private static TripDto Unnumbered() => new(
        string.Empty, Guid.NewGuid(), null, null, null, "Cliente", "Planta", 4.6, -74.1, null, 150,
        DateTimeOffset.UtcNow.AddHours(2), null, null, null);

    [Test]
    public async Task TheFirstTripOfTheDayIsNumberOne()
    {
        using var context = WriterTestContext.Create();

        var created = await new TripWriter(context, User())
            .CreateTripWithAssignedCodeAsync(Unnumbered(), WriterTestData.AccountId, Head, CancellationToken.None);

        Assert.That(created.Code, Is.EqualTo("VJ-261222-001"));
    }

    [Test]
    public async Task TheNumberFollowsTheDaysHighest_AndIgnoresOtherDaysOtherAccountsAndTypedCodes()
    {
        using var context = WriterTestContext.Create();
        context.Trips.Add(WriterTestData.Trip(Guid.NewGuid(), "VJ-261222-001"));
        context.Trips.Add(WriterTestData.Trip(Guid.NewGuid(), "VJ-261222-007"));
        context.Trips.Add(WriterTestData.Trip(Guid.NewGuid(), "VJ-261221-050"));
        context.Trips.Add(WriterTestData.Trip(Guid.NewGuid(), "VJ-261222-VN10-38"));
        var foreign = WriterTestData.Trip(Guid.NewGuid(), "VJ-261222-090");
        foreign.AccountId = Guid.NewGuid();
        context.Trips.Add(foreign);
        await context.SaveChangesAsync(CancellationToken.None);
        context.ChangeTracker.Clear();

        var created = await new TripWriter(context, User())
            .CreateTripWithAssignedCodeAsync(Unnumbered(), WriterTestData.AccountId, Head, CancellationToken.None);

        var stored = await context.Trips.AsNoTracking().SingleAsync(t => t.TripId == created.TripId, CancellationToken.None);
        Assert.That(stored.Code, Is.EqualTo("VJ-261222-008"));
    }
}
