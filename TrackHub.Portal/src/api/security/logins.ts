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

import type { AxiosError } from 'axios';
import { executeGraphQL, REQUEST_TIMEOUT_MS } from 'api/core/graphqlClient';
import { restAnonymous } from 'api/core/restClient';
import { REST_ENDPOINTS } from 'api/core/endpoints';
import { ApiError, type RequestOptions } from 'api/core/errors';
import type { AddUserCommandInput, AddUserMutation, GetMyMembershipsQuery } from './generated/graphql';
import {
  AddUserDocument,
  GetMyMembershipsDocument,
  IssueAccessCodeDocument,
  RedeemAccessCodeDocument,
} from './loginsOperations';

export type Membership = GetMyMembershipsQuery['myMemberships'][number];
export type AddedUser = AddUserMutation['addUser'];
export type { AddUserCommandInput };

export type PasswordReplacement =
  | { outcome: 'replaced' }
  | { outcome: 'refused' }
  | { outcome: 'invalid' };

export async function getMyMemberships(options?: RequestOptions): Promise<Membership[]> {
  const data = await executeGraphQL('security', GetMyMembershipsDocument, undefined, options);
  return data.myMemberships;
}

export async function addUser(command: AddUserCommandInput): Promise<AddedUser> {
  const data = await executeGraphQL('security', AddUserDocument, { command });
  return data.addUser;
}

export async function issueAccessCode(userId: string): Promise<string> {
  const data = await executeGraphQL('security', IssueAccessCodeDocument, { id: userId });
  return data.issueAccessCode;
}

export async function redeemAccessCode(code: string): Promise<boolean> {
  const data = await executeGraphQL('security', RedeemAccessCodeDocument, { code });
  return data.redeemAccessCode;
}

const namesFieldFailures = (error: ApiError): boolean =>
  (error.cause as AxiosError<{ errors?: Record<string, string[]> }> | undefined)?.response?.data?.errors !== undefined;

// The person holds a temporary password and no token, so this is the one call that goes out unsigned.
export async function replaceTemporaryPassword(
  emailAddress: string,
  currentPassword: string,
  newPassword: string
): Promise<PasswordReplacement> {
  try {
    await restAnonymous<void>({
      method: 'POST',
      url: REST_ENDPOINTS.securityLoginPassword,
      data: { emailAddress, currentPassword, newPassword },
      timeout: REQUEST_TIMEOUT_MS,
    });
    return { outcome: 'replaced' };
  } catch (error) {
    if (!(error instanceof ApiError)) throw error;
    if (error.status === 401) return { outcome: 'refused' };
    if (error.status !== 400 || !namesFieldFailures(error)) throw error;
    return { outcome: 'invalid' };
  }
}
