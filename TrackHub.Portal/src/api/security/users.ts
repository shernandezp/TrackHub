/**
* Copyright (c) 2025 Sergio Hernandez. All rights reserved.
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

/** `isAdmin` / `isManager` are silent: their callers default to `false` on failure. */

import { executeGraphQL } from 'api/core/graphqlClient';
import { ApiError, type RequestOptions } from 'api/core/errors';
import type { ListParams, Page } from 'api/core/paging';
import type {
  UserDetailFragment as UserDetailType,
  GetCurrentUserQuery,
  GetUsersByAccountQuery,
  GetIntegrationUsersQuery,
  GetUserLookupByAccountQuery,
  CreateUserDtoInput,
  UpdateUserDtoInput,
  UpdateCurrentUserDtoInput,
} from './generated/graphql';
import {
  GetCurrentUserDocument,
  GetIntegrationUsersDocument,
  GetUsersByAccountDocument,
  GetUserLookupByAccountDocument,
  CreateUserDocument,
  CreateManagerDocument,
  UpdateUserDocument,
  UpdateCurrentUserDocument,
  UpdatePasswordDocument,
  DeleteUserDocument,
  UnlockUserDocument,
  UserIsAdminDocument,
  UserIsManagerDocument,
} from './usersOperations';

export type User = UserDetailType;
export type CurrentUser = GetCurrentUserQuery['currentUser'];
export type AccountUser = GetUsersByAccountQuery['usersByAccount']['items'][number];
export type AccountUsersPage = Page<AccountUser>;
export type IntegrationUser = GetIntegrationUsersQuery['users'][number];
export type UserLookup = GetUserLookupByAccountQuery['userLookupByAccount'][number];
export type { CreateUserDtoInput, UpdateUserDtoInput, UpdateCurrentUserDtoInput };

export async function getCurrentUser(options?: RequestOptions): Promise<CurrentUser> {
  const data = await executeGraphQL('security', GetCurrentUserDocument, undefined, options);
  return data.currentUser;
}

export async function getUsers(options?: RequestOptions): Promise<IntegrationUser[]> {
  const data = await executeGraphQL('security', GetIntegrationUsersDocument, undefined, options);
  return data.users;
}

export async function getUsersByAccount(params: ListParams = {}, options?: RequestOptions): Promise<AccountUsersPage> {
  const data = await executeGraphQL('security', GetUsersByAccountDocument, {
    skip: params.skip ?? null,
    take: params.take ?? null,
    search: params.search ?? null,
  }, options);
  return data.usersByAccount;
}

export async function getUserLookupByAccount(options?: RequestOptions): Promise<UserLookup[]> {
  const data = await executeGraphQL('security', GetUserLookupByAccountDocument, undefined, options);
  return data.userLookupByAccount;
}

export async function createUser(user: CreateUserDtoInput): Promise<User> {
  const input: CreateUserDtoInput = {
    username: user.username,
    password: user.password,
    emailAddress: user.emailAddress,
    firstName: user.firstName,
    secondName: user.secondName ?? null,
    lastName: user.lastName,
    secondSurname: user.secondSurname ?? null,
    dob: user.dob ?? null,
    active: user.active ?? true,
    integrationUser: user.integrationUser ?? false,
  };
  const data = await executeGraphQL('security', CreateUserDocument, { user: input });
  return data.createUser;
}

/** `integrationUser` is schema-required (Boolean!). */
export async function createManager(
  user: CreateUserDtoInput,
  accountId: string
): Promise<{ userId: string }> {
  const input: CreateUserDtoInput = {
    username: user.username,
    password: user.password,
    emailAddress: user.emailAddress,
    firstName: user.firstName,
    secondName: user.secondName ?? null,
    lastName: user.lastName,
    secondSurname: user.secondSurname ?? null,
    dob: user.dob ?? null,
    active: user.active ?? true,
    integrationUser: user.integrationUser ?? false,
  };
  const data = await executeGraphQL('security', CreateManagerDocument, { user: input, accountId });
  return data.createManager;
}

export async function updateUser(
  userId: string,
  user: Omit<UpdateUserDtoInput, 'userId'>
): Promise<boolean> {
  const input: UpdateUserDtoInput = {
    userId,
    username: user.username,
    emailAddress: user.emailAddress,
    firstName: user.firstName,
    secondName: user.secondName ?? null,
    lastName: user.lastName,
    secondSurname: user.secondSurname ?? null,
    dob: user.dob ?? null,
    active: user.active,
    integrationUser: user.integrationUser,
  };
  const data = await executeGraphQL('security', UpdateUserDocument, { id: userId, user: input });
  return data.updateUser;
}

export async function updateCurrentUser(user: UpdateCurrentUserDtoInput): Promise<boolean> {
  const input: UpdateCurrentUserDtoInput = {
    firstName: user.firstName,
    secondName: user.secondName ?? null,
    lastName: user.lastName,
    secondSurname: user.secondSurname ?? null,
    dob: user.dob ?? null,
  };
  const data = await executeGraphQL('security', UpdateCurrentUserDocument, { user: input });
  return data.updateCurrentUser;
}

export async function updatePassword(userId: string, password: string, currentPassword?: string): Promise<boolean> {
  const data = await executeGraphQL('security', UpdatePasswordDocument, {
    id: userId,
    user: { userId, password, currentPassword },
  });
  return data.updatePassword;
}

// The create form's address already has a sign-in somewhere on the platform. The server says so in
// this message; a malformed or over-long address fails on the same field with another one.
const EMAIL_IN_USE = 'Email address already in use';

export const isEmailInUseError = (error: unknown): boolean =>
  error instanceof ApiError &&
  error.graphQLErrors.some((entry) =>
    Object.values((entry.extensions?.errors ?? {}) as Record<string, string[]>).flat().includes(EMAIL_IN_USE));

export async function deleteUser(userId: string): Promise<string> {
  const data = await executeGraphQL('security', DeleteUserDocument, { id: userId });
  return data.deleteUser;
}

export async function unlockUser(userId: string): Promise<boolean> {
  const data = await executeGraphQL('security', UnlockUserDocument, { id: userId });
  return data.unlockUser;
}

/** Silent op: the caller defaults to `false` on failure (no toast). */
export async function isAdmin(options?: RequestOptions): Promise<boolean> {
  const data = await executeGraphQL('security', UserIsAdminDocument, undefined, options);
  return data.userIsAdmin;
}

/** Silent op: the caller defaults to `false` on failure (no toast). */
export async function isManager(options?: RequestOptions): Promise<boolean> {
  const data = await executeGraphQL('security', UserIsManagerDocument, undefined, options);
  return data.userIsManager;
}
