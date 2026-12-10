// Copyright (c) 2026 Sergio Hernandez. All rights reserved.

using FluentValidation.TestHelper;
using Microsoft.Extensions.Configuration;
using TrackHub.Manager.Application.Credentials.Command.Create;
using TrackHub.Manager.Domain.Records;

namespace Application.UnitTests.Credentials.Command.Create;

[TestFixture]
public class CreateCredentialTests
{
    private Mock<IConfiguration> _mockConfiguration;
    private CreateCredentialValidator _validator;

    [SetUp]
    public void Setup()
    {
        _mockConfiguration = new Mock<IConfiguration>();
        _validator = new CreateCredentialValidator(_mockConfiguration.Object);
    }

    [Test]
    public void Should_Have_Error_When_Operator_Is_Empty()
    {
        var command = new CreateCredentialCommand
        {
            Credential = new CredentialDto("https://example.com/", "user", "pass", null, null, Guid.Empty)
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(v => v.Credential.OperatorId);
    }

    [Test]
    public void Should_Have_Error_When_Uri_Is_Empty()
    {
        var command = new CreateCredentialCommand
        {
            Credential = new CredentialDto(string.Empty, "user", "pass", null, null, Guid.NewGuid())
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(v => v.Credential.Uri);
    }
}
