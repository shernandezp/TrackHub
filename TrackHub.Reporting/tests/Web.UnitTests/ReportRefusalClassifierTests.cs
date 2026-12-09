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

using Common.Application.Exceptions;
using HotChocolate;
using TrackHub.Reporting.Domain.Exceptions;
using TrackHub.Reporting.Web.Endpoints;

namespace Web.UnitTests;

[TestFixture]
public sealed class ReportRefusalClassifierTests
{
    private static GraphQLException Upstream(string code) => new(ErrorBuilder.New().SetMessage("x").SetCode(code).Build());

    [Test]
    public void CodedRefusals_AreExpected()
    {
        var classifier = new ReportRefusalClassifier();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(classifier.IsExpected(new ReportFilterRequiredException("transporterId")), Is.True);
            Assert.That(classifier.IsExpected(new ReportWindowInvalidException("too long", 31)), Is.True);
            Assert.That(classifier.IsExpected(Upstream(PlatformErrorCodes.Forbidden)), Is.True);
        }
    }

    [Test]
    public void FaultsAndUpstreamOutages_AreNotExpected()
    {
        var classifier = new ReportRefusalClassifier();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(classifier.IsExpected(new InvalidOperationException()), Is.False);
            Assert.That(classifier.IsExpected(Upstream(ExceptionConverter.UpstreamErrorCode)), Is.False);
        }
    }
}
