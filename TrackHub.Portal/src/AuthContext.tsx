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

import React, { createContext, useContext, useState, useRef, useEffect } from 'react';
import { generateCodeVerifier, generateCodeChallenge } from 'utils/authutils';
import { refreshAccessToken, revokeAccessToken, logout } from 'services/auth';
import { tokenStore } from 'api/core/tokenStore';
import { OAUTH_ENDPOINTS } from 'api/core/endpoints';
import { rememberReturnPath } from 'utils/returnPath';
import { clearAccountChoice, readAccountChoice, rememberAccountChoice } from 'utils/accountChoice';

export interface AuthContextValue {
  isAuthenticated: boolean;
  isLoggingIn: boolean;
  authError: boolean;
  setIsAuthenticated: (value: boolean) => void;
  setIsLoggingIn: (value: boolean) => void;
  login: () => void;
  /** Signs the same person in to another account they belong to. */
  switchAccount: (accountId: string) => void;
  logoff: () => Promise<void>;
  accessToken: string | null;
  setAccessToken: (token: string | null) => void;
  setRefreshToken: (token: string | null) => void;
  handleRefreshToken: () => Promise<string | undefined>;
  resetAuthError: () => void;
}

const PUBLIC_STATUS_ROUTE = '/status';

const AuthContext = createContext<AuthContextValue | undefined>(undefined);

export const useAuth = (): AuthContextValue => {
  const context = useContext(AuthContext);
  if (!context) {
    throw new Error('useAuth must be used within an AuthProvider');
  }
  return context;
};

interface AuthProviderProps {
  children: React.ReactNode;
  navigate: (to: string) => void;
}

interface LoginAttempts {
  count: number;
  lastAttempt: number | null;
}

// Every attempt leaves the page for the identity provider, so the count must outlive the page.
export const LOGIN_ATTEMPTS_KEY = 'login_attempts';
const MAX_LOGIN_ATTEMPTS = 3;
const COOLDOWN_PERIOD = 30000;

const readLoginAttempts = (): LoginAttempts => {
  const stored = sessionStorage.getItem(LOGIN_ATTEMPTS_KEY);
  return stored ? (JSON.parse(stored) as LoginAttempts) : { count: 0, lastAttempt: null };
};

export const AuthProvider = ({ children, navigate }: AuthProviderProps) => {
  const [accessToken, setAccessTokenState] = useState<string | null>(null);
  const [refreshToken, setRefreshToken] = useState<string | null>(null);
  const [isAuthenticated, setIsAuthenticated] = useState(false);
  const [isLoggingIn, setIsLoggingIn] = useState(false);
  const [authError, setAuthError] = useState(false);
  const codeVerifierRef = useRef<string | undefined>(undefined);

  // Mirror the access token into the framework-agnostic token store so the
  // api layer (plain functions, not hooks) can authenticate requests.
  const setAccessToken = (token: string | null): void => {
    tokenStore.setAccessToken(token);
    setAccessTokenState(token);
  };

  const login = (): void => {
    const now = Date.now();
    const attempts = readLoginAttempts();
    const coolingDown = attempts.lastAttempt !== null && now - attempts.lastAttempt < COOLDOWN_PERIOD;
    if (attempts.count >= MAX_LOGIN_ATTEMPTS && coolingDown) {
      sessionStorage.setItem('auth_error', 'too_many_attempts');
      navigate('/error');
      return;
    }

    if (!isLoggingIn && !authError) {
      setIsLoggingIn(true);
      sessionStorage.setItem(LOGIN_ATTEMPTS_KEY, JSON.stringify({
        count: coolingDown ? attempts.count + 1 : 1,
        lastAttempt: now,
      }));

      const { pathname, search, hash } = window.location;
      rememberReturnPath(`${pathname}${search}${hash}`);

      codeVerifierRef.current = generateCodeVerifier();
      sessionStorage.setItem('code_verifier', codeVerifierRef.current);
      const codeChallenge = generateCodeChallenge(codeVerifierRef.current);
      const responseType = 'code';
      const scope = 'web_scope offline_access';
      // CSRF protection: random state, verified by the callback page.
      const state = crypto.randomUUID();
      sessionStorage.setItem('oauth_state', state);

      const queryParams = new URLSearchParams({
        client_id: OAUTH_ENDPOINTS.clientId,
        redirect_uri: OAUTH_ENDPOINTS.callback,
        response_type: responseType,
        scope: scope,
        state: state,
        code_challenge: codeChallenge,
        code_challenge_method: 'S256',
      });
      const chosenAccount = readAccountChoice();
      if (chosenAccount) {
        queryParams.set('account_id', chosenAccount);
      }
      const authorizationUrl = `${OAUTH_ENDPOINTS.authorization}?${queryParams.toString()}`;
      window.location.assign(authorizationUrl);
    }
  };

  // A reload, not a refresh: the tokens live in memory, so the page comes back signed out and the
  // sign-in that follows asks for the chosen account. The session cookie makes it silent.
  const switchAccount = (accountId: string): void => {
    rememberAccountChoice(accountId);
    window.location.assign('/');
  };

  const logoff = async (): Promise<void> => {
    await Promise.all([accessToken, ...tokenStore.heldAccountTokens()].map(revokeAccessToken));

    tokenStore.clearAccountTokens();
    clearAccountChoice();
    setAccessToken('');
    setRefreshToken('');

    logout();
  };

  const handleRefreshToken = async (): Promise<string | undefined> => {
    try {
      const data = await refreshAccessToken(refreshToken);
      setAccessToken(data.access_token);
      setRefreshToken(data.refresh_token);
      return data.access_token;
    } catch (refreshError) {
      if (process.env.NODE_ENV !== 'production') {
        console.error('Token refresh failed:', refreshError);
      }
      setAuthError(true);
      // ...except on the public status page. A failing refresh is often caused by the very outage
      // the visitor came to check (AuthorityServer down), and bouncing them into the login flow
      // would defeat the one screen that is supposed to survive it. The page simply degrades to its
      // anonymous tier.
      if (window.location.pathname !== PUBLIC_STATUS_ROUTE) {
        login();
      }
      return undefined;
    }
  };

  // The refresh routine closes over the current refresh token; re-register on change.
  const handleRefreshTokenRef = useRef(handleRefreshToken);
  handleRefreshTokenRef.current = handleRefreshToken;
  useEffect(() => {
    tokenStore.registerRefreshHandler(() => handleRefreshTokenRef.current());
    return () => tokenStore.registerRefreshHandler(null);
  }, []);

  const resetAuthError = (): void => {
    setAuthError(false);
  };

  return (
    <AuthContext.Provider
      value={{
        isAuthenticated,
        isLoggingIn,
        authError,
        setIsAuthenticated,
        setIsLoggingIn,
        login,
        switchAccount,
        logoff,
        accessToken,
        setAccessToken,
        setRefreshToken,
        handleRefreshToken,
        resetAuthError,
      }}
    >
      {children}
    </AuthContext.Provider>
  );
};
