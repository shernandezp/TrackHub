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

export interface SwitcherMembership {
  accountId: string;
}

export interface SwitcherEntry {
  accountId: string;
  name?: string;
  current: boolean;
}

const byName = (names: Record<string, string | undefined>) => (a: SwitcherMembership, b: SwitcherMembership): number =>
  (names[a.accountId] ?? '').localeCompare(names[b.accountId] ?? '') || a.accountId.localeCompare(b.accountId);

// The first membership is the one signed in to. A person with one account has nothing to switch between.
export function accountSwitcherEntries(
  memberships: SwitcherMembership[],
  names: Record<string, string | undefined>
): SwitcherEntry[] {
  if (memberships.length <= 1) {
    return [];
  }

  const current = memberships[0];
  return [...memberships].sort(byName(names)).map((membership) => ({
    accountId: membership.accountId,
    name: names[membership.accountId],
    current: membership.accountId === current.accountId,
  }));
}