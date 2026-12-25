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
using Microsoft.EntityFrameworkCore;
using TrackHub.Security.Infrastructure;
using TrackHub.Security.Infrastructure.Entities;

namespace Infrastructure.UnitTests;

// One store, a context per use, as each request has: an entity that another context saved is never
// already tracked, so a writer that forgets to track what it changes fails here.
internal abstract class SecurityStoreTests
{
    protected const int ManagerRoleId = 2;
    protected const int UserRoleId = 3;
    protected const int AuditRoleId = 4;

    private readonly List<ApplicationDbContext> _contexts = [];
    private string _database = null!;

    [SetUp]
    public void CreateStore() => _database = Guid.NewGuid().ToString();

    [TearDown]
    public void DisposeContexts()
    {
        _contexts.ForEach(context => context.Dispose());
        _contexts.Clear();
    }

    protected ApplicationDbContext NewContext()
    {
        var context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(_database)
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
            .Options);
        _contexts.Add(context);
        return context;
    }

    protected async Task SeedAsync(params object[] entities)
    {
        var context = NewContext();
        context.AddRange(entities);
        await context.SaveChangesAsync(CancellationToken.None);
    }

    protected Task SeedRolesAsync()
        => SeedAsync(
            new Role { RoleId = 1, Name = Roles.Administrator, Description = Roles.Administrator },
            new Role { RoleId = ManagerRoleId, Name = Roles.Manager, Description = Roles.Manager, ParentRoleId = 1 },
            new Role { RoleId = UserRoleId, Name = Roles.User, Description = Roles.User, ParentRoleId = ManagerRoleId },
            new Role { RoleId = AuditRoleId, Name = Roles.Audit, Description = Roles.Audit });

    protected async Task<User> UserAsync(Guid userId)
        => await NewContext().Users.Include(u => u.Login).Include(u => u.Roles).SingleAsync(u => u.UserId == userId);

    protected async Task<Login> LoginAsync(Guid loginId)
        => await NewContext().Logins.Include(l => l.Memberships).SingleAsync(l => l.LoginId == loginId);

    protected static User Membership(Login login, Guid accountId, string username = "ana.lopez", bool active = true)
        => new(username, "Ana", null, "Lopez", null, null, active, accountId) { Login = login };

    internal static User NewUser(Guid accountId, string username)
        => Membership(new Login($"{username}@mail.com", "pw", resetRequired: false), accountId, username);

    protected static ICurrentPrincipal ManagerOf(Guid accountId, Guid? userId = null)
    {
        var principal = new Mock<ICurrentPrincipal>();
        principal.SetupGet(p => p.PrincipalType).Returns(PrincipalType.User);
        principal.SetupGet(p => p.AccountId).Returns(accountId);
        principal.SetupGet(p => p.Role).Returns(Roles.Manager);
        principal.SetupGet(p => p.UserId).Returns(userId ?? Guid.NewGuid());
        return principal.Object;
    }

    // Account-transparent: the account guard is pinned by AccountScopeGuardTests.
    protected static ICurrentPrincipal GlobalService()
    {
        var principal = new Mock<ICurrentPrincipal>();
        principal.SetupGet(p => p.PrincipalType).Returns(PrincipalType.ServiceClient);
        principal.SetupGet(p => p.AccountId).Returns((Guid?)null);
        return principal.Object;
    }
}
