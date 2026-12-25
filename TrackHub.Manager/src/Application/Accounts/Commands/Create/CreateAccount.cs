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

using TrackHub.Manager.Application.Accounts.Events;

namespace TrackHub.Manager.Application.Accounts.Commands.Create;

[Authorize(Resource = Resources.Administrative, Action = Actions.Write)]
public readonly record struct CreateAccountCommand(AccountDto Account) : IRequest<AccountVm>;

public class CreateAccountCommandHandler(
    IAccountWriter writer, IAccountReader reader, ISecurityWriter securityWriter, IAtomicWrite atomicWrite, IPublisher publisher) : IRequestHandler<CreateAccountCommand, AccountVm>
{
    public async Task<AccountVm> Handle(CreateAccountCommand request, CancellationToken cancellationToken)
    { 
        var account = await writer.FindWithoutUsersAsync(request.Account.Name, cancellationToken) is { } unfinished
            ? await ResumeAsync(unfinished, request.Account, cancellationToken)
            : await atomicWrite.RunAsync(() => CreateAsync(request.Account, cancellationToken), cancellationToken);
        await securityWriter.CreateUserAsync(new CreateUserDto
        (
            account.AccountId,
            // The account form has no username field; anything constant would collide on Security's
            // unique username index from the second account onwards.
            request.Account.EmailAddress,
            request.Account.Password,
            request.Account.EmailAddress,
            request.Account.FirstName,
            request.Account.LastName,
            request.Account.Active
        ), cancellationToken);

        return account;
    }

    private async Task<AccountVm> CreateAsync(AccountDto dto, CancellationToken cancellationToken)
    {
        var account = await writer.CreateAccountAsync(dto, cancellationToken);
        await publisher.Publish(new AccountCreated.Notification(account.AccountId), cancellationToken);
        return account;
    }

    private async Task<AccountVm> ResumeAsync(Guid accountId, AccountDto dto, CancellationToken cancellationToken)
    {
        await writer.UpdateAccountAsync(new UpdateAccountDto(accountId, dto.Name, dto.Description, dto.TypeId, dto.Active, dto.TimeZoneId, Region: dto.Region), cancellationToken);
        return await reader.GetAccountAsync(accountId, cancellationToken);
    }
}
