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

import type { ReactNode } from 'react';
import { renderHook } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { useAddUser, useRedeemAccessCode } from 'queries/memberships';
import { getMyMemberships, redeemAccessCode } from 'api/security/logins';
import { getAccountContext } from 'api/manager/accounts';
import { roleKeys } from 'queries/roles';
import { userKeys } from 'queries/users';

vi.mock('api/security/logins', () => ({
  addUser: vi.fn().mockResolvedValue({ userId: 'u1', temporaryPassword: 'secret', accessCode: null }),
  getMyMemberships: vi.fn(),
  redeemAccessCode: vi.fn(),
}));
vi.mock('api/manager/accounts', () => ({ getAccountContext: vi.fn() }));

const CUSTOMER_ROLE = 4;
const OTHER_ROLE = 2;

describe('adding a person', () => {
  test('refreshes the account users and the users of the role the person was given', async () => {
    const client = new QueryClient();
    const wrapper = ({ children }: { children: ReactNode }) => <QueryClientProvider client={client}>{children}</QueryClientProvider>;
    const keys = [userKeys.all, roleKeys.users(CUSTOMER_ROLE), roleKeys.users(OTHER_ROLE)];
    keys.forEach((key) => client.setQueryData(key, []));
    const { result } = renderHook(() => useAddUser(), { wrapper });

    await result.current.mutateAsync({ emailAddress: 'ana@client.test', firstName: 'Ana', lastName: 'Diaz', roleId: CUSTOMER_ROLE });

    expect(keys.map((key) => client.getQueryState(key)?.isInvalidated)).toEqual([true, true, false]);
  });
});

describe('redeeming an access code', () => {
  const own = { accountId: 'own', userId: 'u1', role: 'Customer' };
  const added = { accountId: 'new', userId: 'u2', role: 'Customer' };

  const redeem = async () => {
    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    const wrapper = ({ children }: { children: ReactNode }) => <QueryClientProvider client={client}>{children}</QueryClientProvider>;
    vi.mocked(getMyMemberships).mockResolvedValueOnce([own] as never).mockResolvedValue([own, added] as never);
    vi.mocked(redeemAccessCode).mockResolvedValue(true);
    const { result } = renderHook(() => useRedeemAccessCode(), { wrapper });
    return result.current.mutateAsync('12345678');
  };

  beforeEach(() => vi.clearAllMocks());

  test('names the account that was not there before, read with that account\'s own session', async () => {
    vi.mocked(getAccountContext).mockResolvedValue({ branding: { displayName: 'Beta Rentals' } } as never);

    expect(await redeem()).toEqual({ accountName: 'Beta Rentals' });
    expect(getAccountContext).toHaveBeenCalledWith(expect.objectContaining({ accountId: 'new' }));
  });

  test('a name that cannot be read does not undo a code that was accepted', async () => {
    vi.mocked(getAccountContext).mockRejectedValue(new Error('unavailable'));

    expect(await redeem()).toEqual({});
    expect(redeemAccessCode).toHaveBeenCalledWith('12345678');
  });
});
