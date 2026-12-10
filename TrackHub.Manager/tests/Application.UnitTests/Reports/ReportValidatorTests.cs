// Copyright (c) 2026 Sergio Hernandez. All rights reserved.

using Common.Domain.Enums;
using TrackHub.Manager.Application.Reports.Commands.Update;
using TrackHub.Manager.Application.Reports.Queries.GetByCode;
using TrackHub.Manager.Domain.Records;

namespace Application.UnitTests.Reports;

[TestFixture]
public class ReportValidatorTests
{
    [Test]
    public void UpdateReportValidator_EmptyCategory_Fails()
    {
        var validator = new UpdateReportValidator();
        var dto = new UpdateReportDto(Guid.NewGuid(), "desc", (short)ReportType.Basic, true, "", null, false, false, 0);

        var result = validator.Validate(new UpdateReportCommand(dto));

        Assert.That(result.IsValid, Is.False);
    }

    [Test]
    public void GetReportByCodeValidator_EmptyCode_Fails()
    {
        var validator = new GetReportByCodeValidator();

        var result = validator.Validate(new GetReportByCodeQuery(string.Empty));

        Assert.That(result.IsValid, Is.False);
    }
}
