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
using Common.Domain.Regional;
using Moq;
using TrackHub.Manager.Domain.Records;
using TrackHub.Manager.Infrastructure;
using TrackHub.Manager.Infrastructure.Interfaces;
using TrackHub.Manager.Infrastructure.ManagerDB.Readers;
using TrackHub.Manager.Infrastructure.ManagerDB.Writers;

namespace Infrastructure.UnitTests;

[TestFixture]
public class AccountRegionTests
{
    private static ApplicationDbContext NewContext(string name)
        => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(name).UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking).Options);

    private static ICurrentPrincipal Principal(Guid? accountId = null)
    {
        var principal = new Mock<ICurrentPrincipal>();
        principal.SetupGet(p => p.AccountId).Returns(accountId);
        principal.SetupGet(p => p.PrincipalType).Returns(PrincipalType.User);
        return principal.Object;
    }

    private static AccountDto NewAccount(AccountRegion? region = null)
        => new("Transportes Andinos", null, 1, true, "p", "owner@example.com", "Ana", "Ruiz", null, region);

    [Test]
    public async Task AnAccountSavedWithoutARegion_StoresAndReadsTheDefault()
    {
        await using var context = NewContext(nameof(AnAccountSavedWithoutARegion_StoresAndReadsTheDefault));
        var created = await new AccountWriter(context, Principal()).CreateAccountAsync(NewAccount(), CancellationToken.None);
        var reader = new AccountReader(context, Principal(created.AccountId));

        Assert.Multiple(async () =>
        {
            Assert.That(created.Region, Is.EqualTo(AccountRegion.Default));
            Assert.That(await context.AccountRegions.CountAsync(r => r.AccountId == created.AccountId), Is.EqualTo(1));
            Assert.That(await reader.GetRegionAsync(created.AccountId, CancellationToken.None), Is.EqualTo(AccountRegion.Default));
            Assert.That((await reader.GetAccountAsync(created.AccountId, CancellationToken.None)).Region, Is.EqualTo(AccountRegion.Default));
        });
    }

    [Test]
    public async Task ARegion_IsStoredInUpperCase_ReadBack_AndKeptByAnUpdateThatDoesNotNameIt()
    {
        await using var context = NewContext(nameof(ARegion_IsStoredInUpperCase_ReadBack_AndKeptByAnUpdateThatDoesNotNameIt));
        var writer = new AccountWriter(context, Principal());
        var created = await writer.CreateAccountAsync(NewAccount(new AccountRegion("co", "cop", AccountRegion.Liters)), CancellationToken.None);
        var reader = new AccountReader(context, Principal(created.AccountId));
        var mexico = new AccountRegion("MX", "MXN", AccountRegion.Liters);

        await writer.UpdateAccountAsync(new UpdateAccountDto(created.AccountId, "Transportes Andinos", null, 1, true, Region: new AccountRegion("mx", "mxn", AccountRegion.Liters)), CancellationToken.None);
        var afterChange = await reader.GetRegionAsync(created.AccountId, CancellationToken.None);
        await writer.UpdateAccountAsync(new UpdateAccountDto(created.AccountId, "Transportes Andinos S.A.S.", null, 1, true), CancellationToken.None);

        Assert.Multiple(async () =>
        {
            Assert.That(created.Region, Is.EqualTo(new AccountRegion("CO", "COP", AccountRegion.Liters)));
            Assert.That(afterChange, Is.EqualTo(mexico));
            Assert.That((await reader.GetAccountAsync(created.AccountId, CancellationToken.None)).Region, Is.EqualTo(mexico));
        });
    }

    [TestCase("CO", "COP", "Gallons", true)]
    [TestCase("co", "cop", "Liters", true)]
    [TestCase("COL", "COP", "Gallons", false)]
    [TestCase("CO", "PESO", "Gallons", false)]
    [TestCase("CO", "COP", "Barrels", false)]
    [TestCase("C1", "COP", "Liters", false)]
    public void OnlyATwoLetterCountry_AThreeLetterCurrency_AndAKnownUnit_AreAccepted(string country, string currency, string unit, bool valid)
        => Assert.That(AccountRegion.IsValid(new AccountRegion(country, currency, unit)), Is.EqualTo(valid));

    [Test]
    public void ARegionWithNothingInIt_IsRefused()
        => Assert.That(AccountRegion.IsValid(default), Is.False);
}
