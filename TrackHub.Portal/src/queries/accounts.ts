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

/**
 * `useAccountByUser` is the shared "current account id" source for create flows; account identity
 * rarely changes, so it is cached indefinitely and refetched only on invalidation.
 */

import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import * as api from 'api/manager/accounts';
import { useFeatures } from 'context/features';
import type { AccountDtoInput, UpdateAccountDtoInput, AccountStatus } from 'api/manager/accounts';
import type { ListParams } from 'api/core/paging';

export const accountKeys = {
  all: ['accounts'] as const,
  list: (params: ListParams = {}) => [...accountKeys.all, 'list', params] as const,
  byUser: () => [...accountKeys.all, 'byUser'] as const,
  detail: (id: string) => [...accountKeys.all, 'detail', id] as const,
};

export function useAccountByUser(options: { enabled?: boolean } = {}) {
  return useQuery({
    queryKey: accountKeys.byUser(),
    queryFn: ({ signal }) => api.getAccountByUser({ signal }),
    enabled: options.enabled ?? true,
    staleTime: Infinity,
  });
}

export function useAccounts(params: ListParams = {}, options: { enabled?: boolean } = {}) {
  return useQuery({
    queryKey: accountKeys.list(params),
    queryFn: ({ signal }) => api.getAccounts(params, { signal }),
    enabled: options.enabled ?? true,
    // A page change swaps the query key; without a placeholder the list reads as EMPTY
    // (totalCount 0) while the next page loads, and the page clamp snaps it back to page one.
    placeholderData: keepPreviousData,
  });
}

/** Every account, for resolving account ids to names. */
export function useAllAccounts(options: { enabled?: boolean } = {}) {
  return useQuery({
    queryKey: [...accountKeys.all, 'all'] as const,
    queryFn: ({ signal }) => api.getAllAccounts({ signal }),
    enabled: options.enabled ?? true,
  });
}

export function useCreateAccount() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (account: AccountDtoInput) => api.createAccount(account),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: accountKeys.all }),
  });
}

export function useUpdateAccount() {
  const queryClient = useQueryClient();
  const { reload } = useFeatures();
  return useMutation({
    mutationFn: ({
      accountId,
      ...account
    }: Omit<UpdateAccountDtoInput, 'accountId'> & { accountId: string }) =>
      api.updateAccount(accountId, account),
    // The bootstrap context carries the account zone; a zone change must not wait for a page reload.
    onSuccess: () => Promise.all([queryClient.invalidateQueries({ queryKey: accountKeys.all }), reload()]),
  });
}

/** Administrator-only; `useUpdateAccount` is the own-account hook. */
export function useUpdateAccountMaster() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({
      accountId,
      ...account
    }: Omit<UpdateAccountDtoInput, 'accountId'> & { accountId: string }) =>
      api.updateAccountMaster(accountId, account),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: accountKeys.all }),
  });
}

export function useChangeAccountStatus() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({
      accountId,
      targetStatus,
      reason,
    }: {
      accountId: string;
      targetStatus: AccountStatus;
      reason?: string | null;
    }) => api.changeAccountStatus(accountId, targetStatus, reason ?? null),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: accountKeys.all }),
  });
}
