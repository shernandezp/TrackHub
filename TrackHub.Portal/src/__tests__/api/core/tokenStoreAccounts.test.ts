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

import { tokenStore, ACCOUNT_SESSION_UNAVAILABLE } from 'api/core/tokenStore';
import { exchangeForAccount } from 'services/auth';

vi.mock('services/auth', () => ({ exchangeForAccount: vi.fn() }));

const ACCOUNT_A = '11111111-1111-1111-1111-111111111111';
const ACCOUNT_B = '22222222-2222-2222-2222-222222222222';
const ACCOUNT_C = '33333333-3333-3333-3333-333333333333';
const HOUR = 3600;

const encode = (value: object) => btoa(JSON.stringify(value)).replace(/=+$/, '');

// Not signed: the store only reads the expiry and the account out of the payload.
const token = (accountId: string, expiresInSeconds = HOUR, label = 'token') =>
  `${encode({ alg: 'none' })}.${encode({ exp: Math.floor(Date.now() / 1000) + expiresInSeconds, account_id: accountId, label })}.x`;

describe('tokenStore sessions for other accounts', () => {
  const primary = token(ACCOUNT_A);

  beforeEach(() => {
    vi.clearAllMocks();
    tokenStore.reset();
    tokenStore.setAccessToken(primary);
  });

  test('a request with no account, or for the account signed in to, uses the primary token', async () => {
    expect(await tokenStore.acquireValidAccessTokenFor()).toBe(primary);
    expect(await tokenStore.acquireValidAccessTokenFor(ACCOUNT_A.toUpperCase())).toBe(primary);
    expect(exchangeForAccount).not.toHaveBeenCalled();
  });

  test('another account gets an exchanged token, obtained once and then held', async () => {
    const exchanged = token(ACCOUNT_B);
    vi.mocked(exchangeForAccount).mockResolvedValue(exchanged);

    const [first, second] = await Promise.all([
      tokenStore.acquireValidAccessTokenFor(ACCOUNT_B),
      tokenStore.acquireValidAccessTokenFor(ACCOUNT_B),
    ]);
    const third = await tokenStore.acquireValidAccessTokenFor(ACCOUNT_B);

    expect([first, second, third]).toEqual([exchanged, exchanged, exchanged]);
    expect(exchangeForAccount).toHaveBeenCalledTimes(1);
    expect(exchangeForAccount).toHaveBeenCalledWith(ACCOUNT_B, primary);
    expect(tokenStore.heldAccountTokens()).toEqual([exchanged]);
  });

  test('each account has its own token and its own exchange', async () => {
    vi.mocked(exchangeForAccount).mockImplementation(async (accountId) => token(accountId));

    const [forB, forC] = await Promise.all([
      tokenStore.acquireValidAccessTokenFor(ACCOUNT_B),
      tokenStore.acquireValidAccessTokenFor(ACCOUNT_C),
    ]);

    expect(forB).not.toBe(forC);
    expect(exchangeForAccount).toHaveBeenCalledTimes(2);
  });

  test('a held token inside the expiry buffer is renewed by a new exchange', async () => {
    const expiring = token(ACCOUNT_B, 30, 'expiring');
    const renewed = token(ACCOUNT_B, HOUR, 'renewed');
    vi.mocked(exchangeForAccount).mockResolvedValueOnce(expiring).mockResolvedValueOnce(renewed);

    expect(await tokenStore.acquireValidAccessTokenFor(ACCOUNT_B)).toBe(expiring);
    expect(await tokenStore.acquireValidAccessTokenFor(ACCOUNT_B)).toBe(renewed);
  });

  test('a 401 on a request to another account throws its token away and exchanges again', async () => {
    const rejected = token(ACCOUNT_B, HOUR, 'rejected');
    const fresh = token(ACCOUNT_B, HOUR, 'fresh');
    vi.mocked(exchangeForAccount).mockResolvedValueOnce(rejected).mockResolvedValueOnce(fresh);
    await tokenStore.acquireValidAccessTokenFor(ACCOUNT_B);

    expect(await tokenStore.forceRefreshAccessTokenFor(ACCOUNT_B)).toBe(fresh);
    expect(tokenStore.heldAccountTokens()).toEqual([fresh]);
  });

  test('a refused exchange is one coded failure, and the next request tries again', async () => {
    const exchanged = token(ACCOUNT_B);
    vi.mocked(exchangeForAccount).mockRejectedValueOnce(new Error('invalid_grant')).mockResolvedValueOnce(exchanged);

    await expect(tokenStore.acquireValidAccessTokenFor(ACCOUNT_B)).rejects.toMatchObject({ code: ACCOUNT_SESSION_UNAVAILABLE });
    expect(await tokenStore.acquireValidAccessTokenFor(ACCOUNT_B)).toBe(exchanged);
  });

  test('clearing the account tokens leaves the primary session alone', async () => {
    vi.mocked(exchangeForAccount).mockResolvedValue(token(ACCOUNT_B));
    await tokenStore.acquireValidAccessTokenFor(ACCOUNT_B);

    tokenStore.clearAccountTokens();

    expect(tokenStore.heldAccountTokens()).toEqual([]);
    expect(await tokenStore.acquireValidAccessTokenFor()).toBe(primary);
  });
});
