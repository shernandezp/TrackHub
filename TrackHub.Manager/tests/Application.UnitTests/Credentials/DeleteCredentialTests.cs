// Copyright (c) 2026 Sergio Hernandez. All rights reserved.

using FluentValidation.TestHelper;
using TrackHub.Manager.Application.Credentials.Command.Delete;

namespace Application.UnitTests.Credentials.Command.Delete;

[TestFixture]
public class DeleteCredentialTests
{
    private DeleteCredentialValidator _validator;

    [SetUp]
    public void Setup()
    {
        _validator = new DeleteCredentialValidator();
    }

    [Test]
    public void Validator_Should_Have_Error_When_Id_Is_Empty()
    {
        var cmd = new DeleteCredentialCommand(Guid.Empty);
        var result = _validator.TestValidate(cmd);
        result.ShouldHaveValidationErrorFor(x => x.Id);
    }
}
