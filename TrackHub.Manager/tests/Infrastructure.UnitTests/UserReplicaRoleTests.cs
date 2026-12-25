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
using Common.Domain.Constants;
using Moq;
using TrackHub.Manager.Domain.Records;
using TrackHub.Manager.Infrastructure;
using TrackHub.Manager.Infrastructure.Interfaces;
using TrackHub.Manager.Infrastructure.ManagerDB.Writers;

namespace Infrastructure.UnitTests;

[TestFixture]
public class UserReplicaRoleTests
{
    private static ApplicationDbContext NewContext(string name)
        => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(name).UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking).Options);

    private static ICurrentPrincipal Service()
    {
        var principal = new Mock<ICurrentPrincipal>();
        principal.SetupGet(p => p.PrincipalType).Returns(PrincipalType.ServiceClient);
        principal.SetupGet(p => p.AccountId).Returns((Guid?)null);
        return principal.Object;
    }

    [Test]
    public async Task TheReplicaCarriesTheRoleSecurityMirrors()
    {
        await using var context = NewContext(nameof(TheReplicaCarriesTheRoleSecurityMirrors));
        var accountId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var writer = new UserWriter(context as IApplicationDbContext, Service());

        await writer.CreateUserAsync(new UserDto(userId, "alice", true, accountId, Roles.User), CancellationToken.None);
        Assert.That((await context.Users.AsNoTracking().SingleAsync()).Role, Is.EqualTo(Roles.User));

        await writer.UpdateUserAsync(new UpdateUserDto(userId, "alice", true, Roles.Manager), CancellationToken.None);
        Assert.That((await context.Users.AsNoTracking().SingleAsync()).Role, Is.EqualTo(Roles.Manager));
    }

    [Test]
    public async Task AnUpdateForAUserWithNoReplica_CreatesItWhenItNamesTheAccount()
    {
        await using var context = NewContext(nameof(AnUpdateForAUserWithNoReplica_CreatesItWhenItNamesTheAccount));
        var accountId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var writer = new UserWriter(context as IApplicationDbContext, Service());

        await writer.UpdateUserAsync(new UpdateUserDto(userId, "legacy", true, Roles.Manager, accountId), CancellationToken.None);

        var replica = await context.Users.AsNoTracking().SingleAsync();
        Assert.Multiple(() =>
        {
            Assert.That(replica.AccountId, Is.EqualTo(accountId));
            Assert.That(replica.Role, Is.EqualTo(Roles.Manager));
        });
    }

    [Test]
    public async Task AnUpdateForAUserWithNoReplica_AndNoAccount_IsNotFound()
    {
        await using var context = NewContext(nameof(AnUpdateForAUserWithNoReplica_AndNoAccount_IsNotFound));
        var writer = new UserWriter(context as IApplicationDbContext, Service());

        await Assert.ThrowsAsync<NotFoundException>(() => writer.UpdateUserAsync(new UpdateUserDto(Guid.NewGuid(), "ghost", true), CancellationToken.None));
    }

    [Test]
    public async Task ARepeatedCreate_AndARepeatedDelete_LeaveTheSameRows()
    {
        await using var context = NewContext(nameof(ARepeatedCreate_AndARepeatedDelete_LeaveTheSameRows));
        var writer = new UserWriter(context, Service());
        var user = new UserDto(Guid.NewGuid(), "ana", true, Guid.NewGuid(), "Manager");

        await writer.CreateUserAsync(user, CancellationToken.None);
        await writer.CreateUserAsync(user with { Username = "ana.r" }, CancellationToken.None);

        Assert.That(context.Users.Single().Username, Is.EqualTo("ana.r"));
        Assert.That(context.UserSettings.Single().UserId, Is.EqualTo(user.UserId));

        await writer.DeleteUserAsync(user.UserId, CancellationToken.None);
        await writer.DeleteUserAsync(user.UserId, CancellationToken.None);

        Assert.That(context.Users.Any() || context.UserSettings.Any(), Is.False);
    }
}
