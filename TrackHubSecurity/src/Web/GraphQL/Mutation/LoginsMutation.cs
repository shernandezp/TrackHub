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

using TrackHub.Security.Application.Logins.Commands;
using TrackHub.Security.Domain.Models;

namespace TrackHub.Security.Web.GraphQL.Mutation;

public partial class Mutation
{
    public async Task<AddedUserVm> AddUser([Service] ISender sender, AddUserCommand command, CancellationToken cancellationToken)
        => await sender.Send(command, cancellationToken);

    public async Task<string> IssueAccessCode([Service] ISender sender, Guid id, CancellationToken cancellationToken)
        => await sender.Send(new IssueAccessCodeCommand(id), cancellationToken);

    public async Task<bool> RedeemAccessCode([Service] ISender sender, string code, CancellationToken cancellationToken)
        => await sender.Send(new RedeemAccessCodeCommand(code), cancellationToken);
}
