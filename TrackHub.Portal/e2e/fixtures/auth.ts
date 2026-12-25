/**
 * The portal keeps its tokens in memory, so a saved storage state restores no
 * session by itself. It does restore the AuthorityServer cookie, which lets the
 * `/authorize` round trip complete without a login form; the suite signs in
 * with credentials once per role and reuses the cookie afterwards.
 */

import fs from 'node:fs';
import path from 'node:path';
import { expect } from '@playwright/test';
import type { APIRequestContext, Page } from '@playwright/test';
import { AUTH_DIR, config, storageStatePath, tokenPath } from './env';
import type { RoleName } from './env';
import type { CapturedTokens } from './api';

export interface Credentials {
  email: string;
  password: string;
}

/** Starts recording the OAuth token exchange; resolve after the sign-in completes. */
export function captureTokens(page: Page): () => CapturedTokens | null {
  let captured: CapturedTokens | null = null;
  page.on('response', (response) => {
    if (!config.tokenEndpoint || response.url() !== config.tokenEndpoint) return;
    if (!response.ok()) {
      console.log(`[auth] token endpoint answered ${response.status()}`);
      return;
    }
    void response
      .json()
      .then((body: Record<string, unknown>) => {
        if (typeof body.access_token === 'string') {
          captured = {
            access_token: body.access_token,
            refresh_token: typeof body.refresh_token === 'string' ? body.refresh_token : undefined,
            expires_in: typeof body.expires_in === 'number' ? body.expires_in : undefined,
            obtained_at: Date.now(),
          };
        } else {
          console.log(`[auth] token response carried no access_token: ${Object.keys(body).join(', ')}`);
        }
      })
      .catch((error: Error) => {
        // A body that cannot be read is not a capture — but say so, because the
        // silent version of this turns into an unexplained empty token file.
        console.log(`[auth] could not read the token response body: ${error.message}`);
      });
  });
  return () => captured;
}

export const loginForm = (page: Page) => ({
  email: page.locator('#email'),
  password: page.locator('#password'),
  submit: page.locator('form button[type="submit"]'),
  error: page.locator('.alert-danger'),
});

export interface SignInResult {
  ok: boolean;
  error?: string;
}

/**
 * Reports the AuthorityServer's rejection rather than timing out on it: "wrong
 * password" and "account not verified" are different answers.
 */
export async function signIn(page: Page, credentials: Credentials): Promise<SignInResult> {
  const form = loginForm(page);
  const signedIn = page.getByTestId('nav-dashboard');

  // The rendered shell is NOT proof of a session: `App` mounts the Sidenav for
  // any non-chromeless route and only THEN runs the effect that redirects an
  // unauthenticated visitor, so the sidenav flashes on the way to the login
  // page. The token exchange is the only unambiguous signal.
  const exchanged = tokenExchange(page);
  await page.goto('/dashboard');

  const first = await Promise.race([
    form.email.waitFor({ state: 'visible', timeout: 60_000 }).then(() => 'form' as const),
    exchanged.then(() => 'token' as const),
  ]).catch(() => 'nothing' as const);

  if (first === 'token') {
    await expect(signedIn).toBeVisible({ timeout: 60_000 });
    return { ok: true };
  }
  if (first === 'nothing') {
    return { ok: false, error: 'neither the login form nor a token exchange appeared' };
  }

  await form.email.fill(credentials.email);
  await form.password.fill(credentials.password);
  const retry = tokenExchange(page);
  await form.submit.click();

  const outcome = await Promise.race([
    retry.then(() => 'token' as const),
    form.error.waitFor({ state: 'visible', timeout: 60_000 }).then(() => 'refused' as const),
  ]).catch(() => 'nothing' as const);

  if (outcome === 'token') {
    await expect(signedIn).toBeVisible({ timeout: 60_000 });
    return { ok: true };
  }
  if (outcome === 'refused') {
    return { ok: false, error: (await form.error.innerText()).trim() };
  }
  return { ok: false, error: 'the sign-in neither completed nor reported an error' };
}

const FIRST_PASSWORD = 'E2eFirstPass9';

/**
 * A password an administrator sets is temporary: the person replaces it before the first sign-in.
 * Every path that signs in as a user the suite has just created goes through here.
 */
export async function chooseFirstPassword(
  request: APIRequestContext,
  email: string,
  temporaryPassword: string
): Promise<Credentials> {
  const response = await request.post(`${config.rest.securityBase}/login/password`, {
    data: { emailAddress: email, currentPassword: temporaryPassword, newPassword: FIRST_PASSWORD },
    ignoreHTTPSErrors: true,
  });
  expect(response.ok(), `the first password of ${email} was refused: ${response.status()}`).toBe(true);
  return { email, password: FIRST_PASSWORD };
}

export function tokenExchange(page: Page, timeout = 60_000): Promise<unknown> {
  return page.waitForResponse(
    (response) => response.url() === config.tokenEndpoint && response.ok(),
    { timeout }
  );
}

export function principalLoaded(page: Page, timeout = 60_000): Promise<unknown> {
  return page
    .waitForResponse(
      (response) => (response.request().postData() ?? '').includes('GetCurrentPrincipal'),
      { timeout }
    )
    .catch(() => null);
}

export function persistRole(role: RoleName, tokens: CapturedTokens | null): void {
  fs.mkdirSync(AUTH_DIR, { recursive: true });
  if (tokens) {
    fs.writeFileSync(tokenPath(role), JSON.stringify(tokens, null, 2));
  }
}

export const authFiles = {
  dir: AUTH_DIR,
  hasRole: (role: RoleName): boolean => fs.existsSync(storageStatePath(role)),
  createdFile: path.join(AUTH_DIR, 'created.json'),
  refusalsFile: path.join(AUTH_DIR, 'refusals.json'),
};

export type Refusals = Partial<Record<RoleName, string>>;

export function readRefusals(): Refusals {
  if (!fs.existsSync(authFiles.refusalsFile)) return {};
  return JSON.parse(fs.readFileSync(authFiles.refusalsFile, 'utf8')) as Refusals;
}

export function writeRefusals(refusals: Refusals): void {
  fs.mkdirSync(AUTH_DIR, { recursive: true });
  fs.writeFileSync(authFiles.refusalsFile, JSON.stringify(refusals, null, 2));
}

export interface CreatedPrincipal {
  role: RoleName;
  userId: string;
  email: string;
  username: string;
  password: string;
}

export function readCreated(): CreatedPrincipal[] {
  if (!fs.existsSync(authFiles.createdFile)) return [];
  return JSON.parse(fs.readFileSync(authFiles.createdFile, 'utf8')) as CreatedPrincipal[];
}

export function writeCreated(entries: CreatedPrincipal[]): void {
  fs.mkdirSync(AUTH_DIR, { recursive: true });
  fs.writeFileSync(authFiles.createdFile, JSON.stringify(entries, null, 2));
}
