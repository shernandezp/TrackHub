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

using TrackHub.Security.Application.Logins;
using TrackHub.Security.Domain.Interfaces;
using TrackHub.Security.Domain.Records;
using TrackHub.Security.Infrastructure;
using TrackHub.Security.Infrastructure.Readers;
using TrackHub.Security.Infrastructure.Writers;

namespace Infrastructure.UnitTests;

// An administrator who knows a password must never be able to use it in another account.
[TestFixture]
internal class LoginTakeoverTests : SecurityStoreTests
{
    private const string EmailAddress = "victim@mail.com";
    private const string Temporary = "Temp-Passw0rd";
    private const string ChosenByTheAttacker = "Attacker-Passw0rd1";

    private static readonly Guid AccountA = Guid.NewGuid();
    private static readonly Guid AccountB = Guid.NewGuid();

    [SetUp]
    public Task SeedRoles() => SeedRolesAsync();

    private MembershipWriter Memberships(Guid accountId) => new(NewContext(), ManagerOf(accountId));

    private MembershipReader Reader() => new(NewContext());

    private static NewMembershipDto Membership(Guid accountId) => new(accountId, EmailAddress, "victim", "Vic", "Tim", AuditRoleId);

    private static AccessCodeDto ANewCode() => AccessCodes.New(DateTimeOffset.UtcNow).Stored;

    private async Task<Guid> AddToBAsync()
        => await Memberships(AccountB).CreatePendingAsync(
            Membership(AccountB),
            (await Reader().FindAsync(AccountA, EmailAddress, CancellationToken.None)).LoginId!.Value,
            ANewCode(),
            CancellationToken.None);

    private async Task<IEnumerable<Guid>> UsableAccountsAsync(Guid userId)
        => (await Reader().GetUsableOfSameLoginAsync(userId, CancellationToken.None)).Select(m => m.AccountId);

    [Test]
    public async Task TheAccountThatCreatedTheLogin_CannotOpenTheAccountThatAddedItLater()
    {
        var inA = await Memberships(AccountA).CreateWithLoginAsync(Membership(AccountA), Temporary, CancellationToken.None);
        await AddToBAsync();

        var replaced = await new LoginPasswordService(new LoginPasswordStore(NewContext(), Mock.Of<IOutboxSignal>()))
            .ReplaceTemporaryPasswordAsync(EmailAddress, Temporary, ChosenByTheAttacker, CancellationToken.None);

        Assert.Multiple(async () =>
        {
            Assert.That(replaced, Is.True, "A's administrator knows the temporary password and can finish the first sign-in");
            Assert.That(await UsableAccountsAsync(inA), Is.EqualTo(new[] { AccountA }), "B's membership still waits for the code only B's administrator holds");
        });
    }

    [Test]
    public async Task AResetByOneAccount_PausesTheOtherUntilItHandsOverANewCode()
    {
        var inA = await Memberships(AccountA).CreateWithLoginAsync(Membership(AccountA), Temporary, CancellationToken.None);
        var inB = await AddToBAsync();
        await Memberships(AccountA).RedeemAccessCodeAsync(inA, inB, CancellationToken.None);
        Assert.That(await UsableAccountsAsync(inA), Is.EquivalentTo(new[] { AccountA, AccountB }));

        await new UserWriter(NewContext(), ManagerOf(AccountA)).ResetPasswordAsync(new UserPasswordDto(inA, ChosenByTheAttacker), CancellationToken.None);

        Assert.Multiple(async () =>
        {
            Assert.That(await UsableAccountsAsync(inA), Is.EqualTo(new[] { AccountA }));
            Assert.That(await Reader().GetPendingAccessCodesAsync(inA, CancellationToken.None), Is.Empty, "the old code died with the reset");
        });

        await Memberships(AccountB).IssueAccessCodeAsync(inB, ANewCode(), CancellationToken.None);
        await Memberships(AccountA).RedeemAccessCodeAsync(inA, inB, CancellationToken.None);
        Assert.That(await UsableAccountsAsync(inA), Is.EquivalentTo(new[] { AccountA, AccountB }));
    }
}
