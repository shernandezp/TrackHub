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

using FluentValidation.TestHelper;
using TrackHub.Manager.Application.TransporterType.Commands.Update;
using TrackHub.Manager.Domain.Records;

namespace Application.UnitTests.TransporterTypes;

[TestFixture]
public class UpdateTransporterTypeValidatorTests
{
    private readonly UpdateTransporterTypeValidator _validator = new();

    private static UpdateTransporterTypeCommand Command(int onlineMinutes, int ignitionOnOnlineMinutes)
        => new(new TransporterTypeDto(5, true, 10, 10, 120, onlineMinutes, ignitionOnOnlineMinutes));

    [Test]
    public void OnlineWindows_WithinRange_AreValid()
        => _validator.TestValidate(Command(75, 5)).ShouldNotHaveAnyValidationErrors();

    [TestCase(0)]
    [TestCase(UpdateTransporterTypeValidator.MaxOnlineMinutes + 1)]
    public void OnlineMinutes_OutOfRange_IsRejected(int minutes)
        => _validator.TestValidate(Command(minutes, 5)).ShouldHaveValidationErrorFor(v => v.TransporterType.OnlineMinutes);

    [TestCase(0)]
    [TestCase(UpdateTransporterTypeValidator.MaxOnlineMinutes + 1)]
    public void IgnitionOnOnlineMinutes_OutOfRange_IsRejected(int minutes)
        => _validator.TestValidate(Command(75, minutes)).ShouldHaveValidationErrorFor(v => v.TransporterType.IgnitionOnOnlineMinutes);
}
