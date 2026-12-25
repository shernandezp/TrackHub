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

import { useMutation, useQueries, useQuery, useQueryClient } from '@tanstack/react-query';
import * as api from 'api/security/logins';
import type { AddUserCommandInput } from 'api/security/logins';
import { getAccountContext } from 'api/manager/accounts';
import { getUsersByAccount } from 'api/security/users';
import { fetchAllPages } from 'api/core/paging';
import { roleKeys } from 'queries/roles';
import { userKeys } from 'queries/users';

const FIVE_MINUTES = 5 * 60_000;

export const membershipKeys = {
  all: ['memberships'] as const,
  mine: () => [...membershipKeys.all, 'mine'] as const,
  accountContext: (accountId: string) => [...membershipKeys.all, 'accountContext', accountId] as const,
};

const myMembershipsQuery = {
  queryKey: membershipKeys.mine(),
  queryFn: ({ signal }: { signal?: AbortSignal }) => api.getMyMemberships({ signal }),
  staleTime: FIVE_MINUTES,
};

// The accounts the signed-in person belongs to; the one signed in to comes first.
export function useMemberships(options: { enabled?: boolean } = {}) {
  return useQuery({ ...myMembershipsQuery, enabled: options.enabled ?? true });
}

export const accountContextQuery = (accountId: string) => ({
  queryKey: membershipKeys.accountContext(accountId),
  queryFn: ({ signal }: { signal?: AbortSignal }) => getAccountContext({ signal, accountId }),
  staleTime: FIVE_MINUTES,
});

// One read per account, each under that account's own session; a failed one never fails the rest.
export function useAccountContexts(accountIds: string[]) {
  return useQueries({
    queries: accountIds.map((accountId) => ({ ...accountContextQuery(accountId), retry: false, meta: { silent: true } })),
  });
}

export function useAddUser() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (command: AddUserCommandInput) => api.addUser(command),
    onSuccess: (_added, command) =>
      Promise.all([
        queryClient.invalidateQueries({ queryKey: userKeys.all }),
        queryClient.invalidateQueries({ queryKey: roleKeys.users(command.roleId) }),
      ]),
  });
}

// The users of the account whose access code has not been used yet, with the address to send a new one to.
export function usePendingLinks(enabled = true) {
  return useQuery({
    queryKey: [...userKeys.all, 'pendingLinks'],
    queryFn: async ({ signal }) => {
      const users = await fetchAllPages(async (skip, take) => (await getUsersByAccount({ skip, take }, { signal })).items);
      return new Map(users.filter((user) => user.linkPending).map((user) => [user.userId, user.emailAddress]));
    },
    enabled,
    meta: { silent: true },
  });
}

export function useIssueAccessCode() {
  return useMutation({ mutationFn: (userId: string) => api.issueAccessCode(userId) });
}

// Answers the name of the account the code attached: the membership that was not there before. The
// name is a courtesy, so a read that fails after the code was accepted leaves it out.
export function useRedeemAccessCode() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (code: string): Promise<{ accountName?: string }> => {
      const known = await queryClient.ensureQueryData(myMembershipsQuery)
        .then((memberships) => new Set(memberships.map((membership) => membership.accountId)))
        .catch(() => null);
      await api.redeemAccessCode(code);
      if (!known) return {};
      try {
        const added = (await api.getMyMemberships()).find((membership) => !known.has(membership.accountId));
        return { accountName: added && (await queryClient.fetchQuery(accountContextQuery(added.accountId))).branding?.displayName };
      } catch {
        return {};
      }
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: membershipKeys.all }),
  });
}
