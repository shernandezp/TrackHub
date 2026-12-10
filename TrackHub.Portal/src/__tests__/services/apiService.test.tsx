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

import { renderHook, act } from '@testing-library/react';
import type { ReactNode } from 'react';
import { AuthProvider, useAuth } from 'AuthContext';
import { refreshAccessToken } from 'services/auth';

vi.mock('services/auth', () => ({
  refreshAccessToken: vi.fn(),
  revokeAccessToken: vi.fn().mockResolvedValue(undefined),
  logout: vi.fn().mockResolvedValue(undefined),
}));

vi.mock('utils/authutils', () => ({
  generateCodeVerifier: vi.fn(() => 'mock-verifier'),
  generateCodeChallenge: vi.fn(() => 'mock-challenge'),
}));

const mockNavigate = vi.fn();

const wrapper = ({ children }: { children: ReactNode }) => (
  <AuthProvider navigate={mockNavigate}>{children}</AuthProvider>
);

describe('AuthContext', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    // process.env fields are typed readonly (src/types/env.d.ts); assign via
    // Object.assign so the runtime override AuthContext reads still works.
    Object.assign(process.env, {
      REACT_APP_CLIENT_ID: 'test-client',
      REACT_APP_CALLBACK_ENDPOINT: 'https://app/callback',
      REACT_APP_AUTHORIZATION_ENDPOINT: 'https://auth/authorize',
    });
    sessionStorage.clear();
  });

  test('initial state is not authenticated', () => {
    const { result } = renderHook(() => useAuth(), { wrapper });
    expect(result.current.isAuthenticated).toBe(false);
    expect(result.current.accessToken).toBeNull();
  });

  test('login assigns the authorization endpoint directly', () => {
    const assign = vi.fn();
    const originalLocation = window.location;
    Object.defineProperty(window, 'location', {
      configurable: true,
      value: { ...originalLocation, assign },
    });

    try {
      const { result } = renderHook(() => useAuth(), { wrapper });

      act(() => {
        result.current.login();
      });

      expect(assign).toHaveBeenCalledTimes(1);
      const target: string = assign.mock.calls[0][0];
      expect(target.startsWith(process.env.REACT_APP_AUTHORIZATION_ENDPOINT as string)).toBe(true);
      expect(mockNavigate).not.toHaveBeenCalled();
    } finally {
      Object.defineProperty(window, 'location', { configurable: true, value: originalLocation });
    }
  });

  test('a second login while the first redirect is in flight does not redirect again', () => {
    const assign = vi.fn();
    const originalLocation = window.location;
    Object.defineProperty(window, 'location', {
      configurable: true,
      value: { ...originalLocation, assign },
    });

    try {
      const { result } = renderHook(() => useAuth(), { wrapper });

      act(() => {
        result.current.login();
      });
      act(() => {
        result.current.login();
      });

      expect(assign).toHaveBeenCalledTimes(1);
    } finally {
      Object.defineProperty(window, 'location', { configurable: true, value: originalLocation });
    }
  });

  test('login stores code_verifier in sessionStorage', () => {
    const { result } = renderHook(() => useAuth(), { wrapper });

    act(() => {
      result.current.login();
    });

    // The code_verifier should be stored regardless of the mock value
    expect(sessionStorage.getItem('code_verifier')).toBeTruthy();
  });

  test('handleRefreshToken calls refreshAccessToken and updates tokens', async () => {
    vi.mocked(refreshAccessToken).mockResolvedValue({
      access_token: 'refreshed-access',
      refresh_token: 'refreshed-refresh',
    });

    const { result } = renderHook(() => useAuth(), { wrapper });

    let newToken: string | undefined;
    await act(async () => {
      newToken = await result.current.handleRefreshToken();
    });

    expect(newToken).toBe('refreshed-access');
    expect(result.current.accessToken).toBe('refreshed-access');
  });

  test('handleRefreshToken triggers login on failure', async () => {
    vi.mocked(refreshAccessToken).mockRejectedValue(new Error('Token expired'));
    vi.spyOn(console, 'error').mockImplementation(() => {});

    const { result } = renderHook(() => useAuth(), { wrapper });

    await act(async () => {
      await result.current.handleRefreshToken();
    });

    expect(result.current.authError).toBe(true);
  });

  describe('sign-in attempt limit', () => {
    const originalLocation = window.location;
    let assign: ReturnType<typeof vi.fn>;
    let now: number;

    beforeEach(() => {
      assign = vi.fn();
      now = 1_000_000;
      vi.spyOn(Date, 'now').mockImplementation(() => now);
      Object.defineProperty(window, 'location', {
        configurable: true,
        value: { ...originalLocation, assign },
      });
    });

    afterEach(() => {
      vi.restoreAllMocks();
      Object.defineProperty(window, 'location', { configurable: true, value: originalLocation });
    });

    // Each attempt is a fresh page: the redirect to the identity provider unloads the app.
    const attemptOnAFreshPage = () => {
      const { result, unmount } = renderHook(() => useAuth(), { wrapper });
      act(() => {
        result.current.resetAuthError();
        result.current.login();
      });
      unmount();
    };

    test('a fourth attempt inside the cooldown is refused and shown on the error page', () => {
      attemptOnAFreshPage();
      now += 5_000;
      attemptOnAFreshPage();
      now += 5_000;
      attemptOnAFreshPage();
      now += 5_000;
      attemptOnAFreshPage();

      expect(assign).toHaveBeenCalledTimes(3);
      expect(mockNavigate).toHaveBeenCalledWith('/error');
      expect(sessionStorage.getItem('auth_error')).toBe('too_many_attempts');
    });

    test('once the cooldown has passed, signing in is allowed again', () => {
      attemptOnAFreshPage();
      attemptOnAFreshPage();
      attemptOnAFreshPage();
      now += 30_000;
      attemptOnAFreshPage();

      expect(assign).toHaveBeenCalledTimes(4);
      expect(mockNavigate).not.toHaveBeenCalled();
    });
  });
});
