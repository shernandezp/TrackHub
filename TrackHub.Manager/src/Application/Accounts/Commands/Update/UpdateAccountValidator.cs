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

using Common.Domain.Time;
namespace TrackHub.Manager.Application.Accounts.Commands.Update;

public sealed class UpdateAccountValidator : AbstractValidator<UpdateAccountCommand>
{
    public UpdateAccountValidator()
    {
        RuleFor(v => v.Account)
            .NotEmpty();

        RuleFor(v => v.Account.AccountId)
            .NotEmpty();

        RuleFor(v => v.Account.Name)
            .NotEmpty();

        RuleFor(v => v.Account.TypeId)
            .NotEmpty();

        RuleFor(v => v.Account.TimeZoneId)
            .Must(AccountTimeZone.IsValid)
            .When(v => !string.IsNullOrWhiteSpace(v.Account.TimeZoneId))
            .WithMessage("Unknown time zone; use an IANA name such as America/Bogota.");

        RuleFor(v => v.Account.Region)
            .Must(region => Common.Domain.Regional.AccountRegion.IsValid(region!.Value))
            .When(v => v.Account.Region is not null)
            .WithMessage("The region needs a two-letter country, a three-letter currency and Liters or Gallons.");
    }
}
