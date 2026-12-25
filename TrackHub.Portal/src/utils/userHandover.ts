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

import type { TFunction } from 'i18next';

// What the administrator hands to the person outside the platform. The server returns each secret
// once and stores only its hash, so this text cannot be rebuilt later.
export type HandoverKind = 'temporaryPassword' | 'accessCode' | 'alreadyMember';

export interface AddedSecrets {
  temporaryPassword?: string | null;
  accessCode?: string | null;
}

export const FIRST_PASSWORD_ROUTE = '/account/password';

export const handoverKind = (added: AddedSecrets): HandoverKind => {
  if (added.temporaryPassword) return 'temporaryPassword';
  return added.accessCode ? 'accessCode' : 'alreadyMember';
};

export const firstPasswordLink = (portalOrigin: string, emailAddress: string): string =>
  `${portalOrigin}${FIRST_PASSWORD_ROUTE}?email=${encodeURIComponent(emailAddress)}`;

export function handoverMessage(t: TFunction, added: AddedSecrets, emailAddress: string, portalOrigin: string): string {
  switch (handoverKind(added)) {
    case 'temporaryPassword':
      return t('userHandover.newPerson', {
        link: firstPasswordLink(portalOrigin, emailAddress),
        email: emailAddress,
        password: added.temporaryPassword,
      });
    case 'accessCode':
      return t('userHandover.knownSignIn', { portal: portalOrigin, code: added.accessCode });
    default:
      return t('userHandover.alreadyMember', { email: emailAddress });
  }
}
