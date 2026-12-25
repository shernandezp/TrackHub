/**
* Copyright (c) 2026 Sergio Hernandez. All rights reserved.
*
*  Licensed under the Apache License, Version 2.0 (the "License").
*  You may not use this file except in compliance with the License.
*  You may obtain a copy of the License at
*
*      http://www.apache.org/licenses/LICENSE-2.0
*
*  Unless required by applicable law or agreed to in writing, software
*  distributed under the License is distributed on an "AS IS" BASIS,
*  WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
*  See the License for the specific language governing permissions and
*  limitations under the License.
*/

import { graphql } from './generated';

export const GetMyMembershipsDocument = graphql(`
  query GetMyMemberships {
    myMemberships {
      accountId
      userId
      role
    }
  }
`);

export const AddUserDocument = graphql(`
  mutation AddUser($command: AddUserCommandInput!) {
    addUser(command: $command) {
      userId
      temporaryPassword
      accessCode
    }
  }
`);

export const IssueAccessCodeDocument = graphql(`
  mutation IssueAccessCode($id: UUID!) {
    issueAccessCode(id: $id)
  }
`);

export const RedeemAccessCodeDocument = graphql(`
  mutation RedeemAccessCode($code: String!) {
    redeemAccessCode(code: $code)
  }
`);
