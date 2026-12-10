// Copyright (c) 2026 Sergio Hernandez. All rights reserved.

using FluentValidation.TestHelper;
using TrackHub.Manager.Application.Accounts.Queries.GetMaster;

namespace Application.UnitTests.Accounts;

[TestFixture]
public class GetAccountSettingsMasterQueryTests
{
    [Test]
    public void Validator_Should_Have_Error_When_Filter_Is_Null()
    {
        var validator = new GetAccountSettingsMasterValidator();
        var query = new GetAccountSettingsMasterQuery(null!);
        var result = validator.TestValidate(query);
        result.ShouldHaveValidationErrorFor(x => x.Filter);
    }
}
