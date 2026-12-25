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

import { executeGraphQL } from 'api/core/graphqlClient';
import type { RequestOptions } from 'api/core/errors';
import type { ListParams, Page } from 'api/core/paging';
import { fetchAllPages } from 'api/core/paging';
import type {
  AccountItemFragment as AccountItemType,
  AccountDtoInput,
  UpdateAccountDtoInput,
  AccountStatus,
  GetAccountContextQuery,
} from './generated/graphql';
import {
  GetAccountByUserDocument,
  GetAccountsDocument,
  CreateAccountDocument,
  UpdateAccountDocument,
  UpdateAccountMasterDocument,
  ChangeAccountStatusDocument,
  GetAccountContextDocument,
} from './accountOperations';

export type Account = AccountItemType;
export type AccountsPage = Page<Account>;
export type AccountContext = GetAccountContextQuery['accountContext'];
export type { AccountDtoInput, UpdateAccountDtoInput, AccountStatus };

export async function getAccountByUser(options?: RequestOptions): Promise<Account> {
  const data = await executeGraphQL('manager', GetAccountByUserDocument, undefined, options);
  return data.accountByUser;
}

export async function getAccounts(params: ListParams = {}, options?: RequestOptions): Promise<AccountsPage> {
  const data = await executeGraphQL('manager', GetAccountsDocument, {
    skip: params.skip ?? null,
    take: params.take ?? null,
    search: params.search ?? null,
  }, options);
  return data.accounts;
}

export async function getAllAccounts(options?: RequestOptions): Promise<AccountsPage['items']> {
  return fetchAllPages(async (skip, take) => (await getAccounts({ skip, take }, options)).items);
}

export async function createAccount(account: AccountDtoInput): Promise<Account> {
  const data = await executeGraphQL('manager', CreateAccountDocument, {
    account: {
      name: account.name,
      description: account.description,
      typeId: account.typeId,
      active: account.active,
      timeZoneId: account.timeZoneId ?? null,
      region: account.region ?? null,
      password: account.password,
      emailAddress: account.emailAddress,
      firstName: account.firstName,
      lastName: account.lastName,
    },
  });
  return data.createAccount;
}

export async function updateAccount(
  accountId: string,
  account: Omit<UpdateAccountDtoInput, 'accountId'>
): Promise<boolean> {
  const data = await executeGraphQL('manager', UpdateAccountDocument, {
    id: accountId,
    account: {
      accountId,
      name: account.name,
      description: account.description,
      typeId: account.typeId,
      active: account.active,
      timeZoneId: account.timeZoneId ?? null,
      region: account.region ?? null,
      expectedVersion: account.expectedVersion ?? null,
    },
  });
  return data.updateAccount;
}

export async function updateAccountMaster(
  accountId: string,
  account: Omit<UpdateAccountDtoInput, 'accountId'>
): Promise<boolean> {
  const data = await executeGraphQL('manager', UpdateAccountMasterDocument, {
    id: accountId,
    account: {
      accountId,
      name: account.name,
      description: account.description,
      typeId: account.typeId,
      active: account.active,
      timeZoneId: account.timeZoneId ?? null,
      region: account.region ?? null,
      expectedVersion: account.expectedVersion ?? null,
    },
  });
  return data.updateAccountMaster;
}

export async function changeAccountStatus(
  accountId: string,
  targetStatus: AccountStatus,
  reason: string | null = null
): Promise<Account> {
  const data = await executeGraphQL('manager', ChangeAccountStatusDocument, {
    accountId,
    targetStatus,
    reason,
  });
  return data.changeAccountStatus;
}

/** Allowed on non-operational accounts so the shell can render a suspension state. */
export async function getAccountContext(options?: RequestOptions): Promise<AccountContext> {
  const data = await executeGraphQL('manager', GetAccountContextDocument, undefined, options);
  return data.accountContext;
}
