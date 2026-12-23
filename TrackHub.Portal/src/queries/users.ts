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

import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import * as api from 'api/security/users';
import type {
  CreateUserDtoInput,
  UpdateUserDtoInput,
  UpdateCurrentUserDtoInput,
} from 'api/security/users';
import type { ListParams } from 'api/core/paging';
import { ApiError } from 'api/core/errors';
import { createUserRole } from 'api/security/roles';
import { createUserGroup } from 'api/manager/groups';

export const userKeys = {
  all: ['users'] as const,
  current: () => [...userKeys.all, 'current'] as const,
  byAccount: (params: ListParams = {}) => [...userKeys.all, 'byAccount', params] as const,
  integration: () => [...userKeys.all, 'integration'] as const,
  lookup: () => [...userKeys.all, 'lookup'] as const,
};

export function useCurrentUser(options: { enabled?: boolean } = {}) {
  return useQuery({
    queryKey: userKeys.current(),
    queryFn: ({ signal }) => api.getCurrentUser({ signal }),
    enabled: options.enabled ?? true,
  });
}

/** `usersByAccount` carries the unpaged total and a server-side `search`. */
export function useUsersByAccount(params: ListParams = {}, options: { enabled?: boolean } = {}) {
  return useQuery({
    queryKey: userKeys.byAccount(params),
    queryFn: ({ signal }) => api.getUsersByAccount(params, { signal }),
    enabled: options.enabled ?? true,
    // A page change swaps the query key; without a placeholder the list reads as EMPTY
    // (totalCount 0) while the next page loads, and the page clamp snaps it back to page one.
    placeholderData: keepPreviousData,
  });
}

export function useIntegrationUsers(options: { enabled?: boolean } = {}) {
  return useQuery({
    queryKey: userKeys.integration(),
    queryFn: ({ signal }) => api.getUsers({ signal }),
    enabled: options.enabled ?? true,
  });
}

export function useUserLookup(options: { enabled?: boolean } = {}) {
  return useQuery({
    queryKey: userKeys.lookup(),
    queryFn: ({ signal }) => api.getUserLookupByAccount({ signal }),
    enabled: options.enabled ?? true,
    staleTime: 5 * 60_000,
  });
}

export function useCreateUser() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (user: CreateUserDtoInput) => api.createUser(user),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: userKeys.all }),
  });
}

export function useCreateManager() {
  return useMutation({
    mutationFn: ({ user, accountId }: { user: CreateUserDtoInput; accountId: string }) =>
      api.createManager(user, accountId),
  });
}

export function useUpdateUser() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({
      userId,
      ...user
    }: Omit<UpdateUserDtoInput, 'userId'> & { userId: string }) => api.updateUser(userId, user),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: userKeys.all }),
  });
}

export function useUpdateCurrentUser() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (user: UpdateCurrentUserDtoInput) => api.updateCurrentUser(user),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: userKeys.current() }),
  });
}

export function useUpdatePassword() {
  return useMutation({
    mutationFn: ({ userId, password, currentPassword }: { userId: string; password: string; currentPassword?: string }) =>
      api.updatePassword(userId, password, currentPassword),
  });
}

export function useDeleteUser() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (userId: string) => api.deleteUser(userId),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: userKeys.all }),
  });
}

export function useUnlockUser() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (userId: string) => api.unlockUser(userId),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: userKeys.all }),
  });
}

// A user is created with its role and groups. Manager learns of a new user a moment
// after Security creates it, so the group step waits for that instead of failing.
const REPLICA_WAIT_MS = 500;
const REPLICA_WAIT_TRIES = 30;

async function addToGroupOnceKnown(userId: string, groupId: number): Promise<void> {
  for (let attempt = 0; ; attempt += 1) {
    try {
      await createUserGroup(userId, groupId);
      return;
    } catch (error) {
      if (!(error instanceof ApiError) || error.code !== 'NOT_FOUND' || attempt >= REPLICA_WAIT_TRIES) throw error;
      await new Promise((resolve) => setTimeout(resolve, REPLICA_WAIT_MS));
    }
  }
}

export function useCreateUserWithAccess() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async ({ user, roleId, groupIds }: { user: CreateUserDtoInput; roleId: number | null; groupIds: number[] }) => {
      const created = await api.createUser(user);
      if (roleId) await createUserRole(created.userId, roleId);
      for (const groupId of groupIds) await addToGroupOnceKnown(created.userId, groupId);
      return created;
    },
    onSettled: () => {
      queryClient.invalidateQueries({ queryKey: userKeys.all });
      queryClient.invalidateQueries({ queryKey: ['roles'] });
      queryClient.invalidateQueries({ queryKey: ['groups'] });
    },
  });
}
