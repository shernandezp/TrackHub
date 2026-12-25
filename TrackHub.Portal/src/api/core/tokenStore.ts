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

import { jwtDecode } from 'jwt-decode';
import { exchangeForAccount } from 'services/auth';
import { ApiError } from './errors';

/**
 * AuthContext is the writer and registers its refresh routine; the api layer
 * reads, so services stay plain async functions. Tokens live in memory only.
 */

type RefreshHandler = () => Promise<string | undefined>;

let accessToken: string | null = null;
let refreshHandler: RefreshHandler | null = null;
/** Module-level mutex so concurrent requests trigger a single refresh. */
let refreshPromise: Promise<string> | null = null;
/** Tokens for the other accounts of the same sign-in, and the exchange in flight for each. */
const accountTokens = new Map<string, string>();
const accountExchanges = new Map<string, Promise<string>>();

export const ACCOUNT_SESSION_UNAVAILABLE = 'ACCOUNT_SESSION_UNAVAILABLE';

/**
 * Treated as already expired this many seconds before it actually is. Without the buffer a token
 * that the browser clock still calls valid is regularly rejected by the server — clock skew, or a
 * request issued in the last moments of its life.
 */
const EXPIRY_SKEW_SECONDS = 45;

function isTokenValid(token: string): boolean {
  try {
    const { exp } = jwtDecode(token);
    return exp !== undefined && exp - EXPIRY_SKEW_SECONDS >= Date.now() / 1000;
  } catch {
    return false;
  }
}

const accountKey = (accountId: string): string => accountId.toLowerCase();

function accountOf(token: string): string | undefined {
  try {
    return jwtDecode<{ account_id?: string }>(token).account_id?.toLowerCase();
  } catch {
    return undefined;
  }
}

function exchangeOnce(key: string, subjectToken: string): Promise<string> {
  const inFlight = accountExchanges.get(key);
  if (inFlight) {
    return inFlight;
  }
  const exchange = exchangeForAccount(key, subjectToken)
    .then((token) => {
      accountTokens.set(key, token);
      return token;
    })
    .catch((error: unknown) => {
      throw new ApiError('An account of this sign-in could not be reached.', {
        code: ACCOUNT_SESSION_UNAVAILABLE,
        i18nKey: 'errors.accountSessionUnavailable',
        cause: error,
      });
    })
    .finally(() => {
      accountExchanges.delete(key);
    });
  accountExchanges.set(key, exchange);
  return exchange;
}

export const tokenStore = {
  setAccessToken(token: string | null): void {
    accessToken = token;
  },

  getAccessToken(): string | null {
    return accessToken;
  },

  registerRefreshHandler(handler: RefreshHandler | null): void {
    refreshHandler = handler;
  },

  async acquireValidAccessToken(): Promise<string> {
    if (accessToken && isTokenValid(accessToken)) {
      return accessToken;
    }
    if (refreshPromise) {
      return refreshPromise;
    }
    if (!refreshHandler) {
      throw new ApiError('Not authenticated: no token and no refresh handler registered.', {
        code: 'NOT_AUTHENTICATED',
      });
    }
    refreshPromise = refreshHandler()
      .then((token) => {
        if (!token) {
          throw new ApiError('Token refresh did not produce an access token.', {
            code: 'NOT_AUTHENTICATED',
          });
        }
        return token;
      })
      .finally(() => {
        refreshPromise = null;
      });
    return refreshPromise;
  },

  /**
   * Forces a refresh: the held token was rejected by the server even though it looked valid here
   * (a revoked grant, an authority restart, skew beyond the buffer). Shares the same single-flight
   * promise, so concurrent 401s still refresh once.
   */
  async forceRefreshAccessToken(): Promise<string> {
    accessToken = null;
    return this.acquireValidAccessToken();
  },

  /** The primary token when `accountId` is its account (or absent), otherwise an exchanged one. */
  async acquireValidAccessTokenFor(accountId?: string): Promise<string> {
    const primary = await this.acquireValidAccessToken();
    if (!accountId || accountOf(primary) === accountKey(accountId)) {
      return primary;
    }
    const held = accountTokens.get(accountKey(accountId));
    return held && isTokenValid(held) ? held : exchangeOnce(accountKey(accountId), primary);
  },

  /** The 401 path of a request addressed to `accountId`: the token it carried is thrown away. */
  async forceRefreshAccessTokenFor(accountId?: string): Promise<string> {
    if (!accountId || (accessToken && accountOf(accessToken) === accountKey(accountId))) {
      return this.forceRefreshAccessToken();
    }
    accountTokens.delete(accountKey(accountId));
    return this.acquireValidAccessTokenFor(accountId);
  },

  heldAccountTokens(): string[] {
    return [...accountTokens.values()];
  },

  clearAccountTokens(): void {
    accountTokens.clear();
    accountExchanges.clear();
  },

  reset(): void {
    accessToken = null;
    refreshHandler = null;
    refreshPromise = null;
    this.clearAccountTokens();
  },
};
