// Copyright (c) 2026 Sergio Hernandez. All rights reserved.

using System.Reflection;
using Common.Application.Attributes;
using TrackHub.Manager.Application.AccountFeatures.Commands;
using TrackHub.Manager.Application.AccountFeatures.Queries.GetMaster;

namespace Application.UnitTests.AccountFeatures;

// The platform keeps a suspended or archived account's modules right, so its return to service
// needs no repair.
[TestFixture]
public class AccountFeatureMasterSurfaceTests
{
    [TestCase(typeof(GetAccountFeaturesMasterQuery))]
    [TestCase(typeof(SetAccountFeatureMasterCommand))]
    public void TheMasterSurface_ReachesANonOperationalAccount(Type request)
        => Assert.That(request.GetCustomAttribute<AllowSuspendedAccountAttribute>(), Is.Not.Null);
}
