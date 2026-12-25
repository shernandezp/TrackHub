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

// Omitting `principalTypes` DEFAULTS to [User] rather than meaning "public", which redirected a
// Staff or public-link principal to the User-only /dashboard, looping forever, and hid the Sidenav
// link. The `public` flag is what makes /status reachable by everyone.

import { describe, it, expect } from 'vitest';
import routes from 'routes';
import type { RouteDefinition } from 'routes';
import PrincipalTypes from 'constants/principalTypes';
import type { PrincipalType } from 'constants/principalTypes';

const flatten = (list: RouteDefinition[]): RouteDefinition[] =>
  list.flatMap((route) => (route.collapse ? [route, ...flatten(route.collapse)] : [route]));

const allRoutes = flatten(routes);
const statusRoute = allRoutes.find((route) => route.key === 'platformStatus');

/** Mirrors App.tsx `routeAllowed` and Sidenav's filter for the principal-type gate. */
const principalAllowed = (route: RouteDefinition, principalType: PrincipalType | null): boolean => {
  if (route.public) return true;
  if (!principalType) return true;
  return (route.principalTypes || [PrincipalTypes.User]).includes(principalType);
};

describe('platformStatus route definition', () => {
  it('exists, is a normal (sidenav-visible) route at /status', () => {
    expect(statusRoute).toBeDefined();
    expect(statusRoute?.type).toBe('route');
    expect(statusRoute?.route).toBe('/status');
  });

  it('is reachable by EVERY principal type, and by a signed-out visitor', () => {
    const principals: (PrincipalType | null)[] = [
      null,
      PrincipalTypes.User,
      PrincipalTypes.Staff,
      PrincipalTypes.ServiceClient,
      PrincipalTypes.PublicLink,
      PrincipalTypes.Unknown,
    ];

    for (const principal of principals) {
      expect(principalAllowed(statusRoute as RouteDefinition, principal)).toBe(true);
    }
  });

  it('carries no featureKey, so no account feature flag can hide it', () => {
    expect(statusRoute?.featureKey).toBeUndefined();
  });

  // Three screens are public: the status page, the anonymous customer trip tracking page whose
  // visitors have no account to sign in with, and the page that replaces a temporary password.
  it('shares the public flag with no route beyond the known anonymous screens', () => {
    expect(allRoutes.filter((route) => route.public).map((route) => route.key).sort()).toEqual(
      ['firstPassword', 'platformStatus', 'tripTracking']
    );
  });
});
