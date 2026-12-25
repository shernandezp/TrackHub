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

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TrackHub.Security.Domain.Interfaces;
using TrackHub.Security.Web.Endpoints;

namespace Web.UnitTests;

[TestFixture]
public class LoginPasswordEndpointTests
{
    private const string EmailAddress = "ana@mail.com";
    private const string Temporary = "Temp-Passw0rd";
    private const string Chosen = "Chosen-Passw0rd";

    private Mock<ILoginPasswordService> _service = null!;

    [SetUp]
    public void SetUp() => _service = new Mock<ILoginPasswordService>();

    private Task<IResult> ReplaceAsync(string? emailAddress = EmailAddress, string? current = Temporary, string? chosen = Chosen)
        => LoginPassword.Replace(
            new LoginPassword.LoginPasswordRequest(emailAddress, current, chosen),
            _service.Object,
            NullLogger<LoginPassword>.Instance,
            CancellationToken.None);

    private void ServiceAnswers(bool replaced)
        => _service.Setup(s => s.ReplaceTemporaryPasswordAsync(EmailAddress, Temporary, Chosen, It.IsAny<CancellationToken>())).ReturnsAsync(replaced);

    [Test]
    public async Task AReplacedPassword_AnswersNoContent()
    {
        ServiceAnswers(true);

        Assert.That(await ReplaceAsync(), Is.TypeOf<NoContent>());
    }

    [Test]
    public async Task ARefusal_AnswersOneUnauthorized()
    {
        ServiceAnswers(false);

        Assert.That(((ProblemHttpResult)await ReplaceAsync()).StatusCode, Is.EqualTo(StatusCodes.Status401Unauthorized));
    }

    [TestCase("short1A")]
    [TestCase("nouppercase1")]
    [TestCase(null)]
    public async Task APasswordOutsideThePolicy_NamesTheFailuresOnItsField_WithoutCheckingTheCredential(string? chosen)
    {
        var problem = (ProblemHttpResult)await ReplaceAsync(chosen: chosen);
        var errors = ((HttpValidationProblemDetails)problem.ProblemDetails).Errors;

        Assert.Multiple(() =>
        {
            Assert.That(problem.StatusCode, Is.EqualTo(StatusCodes.Status400BadRequest));
            Assert.That(errors["newPassword"], Is.Not.Empty);
        });
        _service.VerifyNoOtherCalls();
    }

    [Test]
    public async Task TheTemporaryPasswordAgain_IsNotAccepted()
    {
        var problem = (ProblemHttpResult)await ReplaceAsync(chosen: Temporary);

        Assert.That(problem.StatusCode, Is.EqualTo(StatusCodes.Status400BadRequest));
        _service.VerifyNoOtherCalls();
    }

    [TestCase(null, Temporary)]
    [TestCase(" ", Temporary)]
    [TestCase(EmailAddress, null)]
    public async Task ARequestThatNamesNoCredential_AnswersLikeAWrongPassword(string? emailAddress, string? current)
    {
        Assert.That(((ProblemHttpResult)await ReplaceAsync(emailAddress, current)).StatusCode, Is.EqualTo(StatusCodes.Status401Unauthorized));
        _service.VerifyNoOtherCalls();
    }
}
