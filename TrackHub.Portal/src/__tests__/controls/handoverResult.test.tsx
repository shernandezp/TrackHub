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

import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import '@testing-library/jest-dom';
import HandoverResult from 'controls/Dialogs/HandoverResult';
import { firstPasswordLink, handoverKind } from 'utils/userHandover';
import { TestWrapper } from '../components/testHelpers';

vi.mock('react-i18next', () => ({
  useTranslation: () => ({
    t: (key: string, params?: Record<string, unknown>) => (params ? `${key} ${Object.values(params).join(' ')}` : key),
  }),
}));

const EMAIL = 'ana+site@example.com';

const show = (added: { temporaryPassword?: string | null; accessCode?: string | null }) =>
  render(
    <TestWrapper>
      <HandoverResult added={added} emailAddress={EMAIL} />
    </TestWrapper>
  );

describe('the result step of add person', () => {
  test('the three server answers are three kinds of handover', () => {
    expect(handoverKind({ temporaryPassword: 'Temp-Passw0rd', accessCode: null })).toBe('temporaryPassword');
    expect(handoverKind({ temporaryPassword: null, accessCode: '12345678' })).toBe('accessCode');
    expect(handoverKind({ temporaryPassword: null, accessCode: null })).toBe('alreadyMember');
  });

  test('a new person gets the first-password link, the address and the temporary password', () => {
    show({ temporaryPassword: 'Temp-Passw0rd' });

    const message = screen.getByTestId('handover-message');
    expect(message).toHaveTextContent('userHandover.newPerson');
    expect(message).toHaveTextContent(firstPasswordLink(window.location.origin, EMAIL));
    expect(message).toHaveTextContent('Temp-Passw0rd');
    expect(firstPasswordLink('https://portal.test', EMAIL)).toBe('https://portal.test/account/password?email=ana%2Bsite%40example.com');
  });

  test('a known sign-in gets the portal address and the access code, and no password', () => {
    show({ accessCode: '12345678' });

    const message = screen.getByTestId('handover-message');
    expect(message).toHaveTextContent('userHandover.knownSignIn');
    expect(message).toHaveTextContent(window.location.origin);
    expect(message).toHaveTextContent('12345678');
    expect(message).not.toHaveTextContent('/account/password');
  });

  test('an existing member gets a plain confirmation with nothing to copy', () => {
    show({});

    expect(screen.getByTestId('handover-result')).toHaveAttribute('data-handover-kind', 'alreadyMember');
    expect(screen.getByTestId('handover-message')).toHaveTextContent(`userHandover.alreadyMember ${EMAIL}`);
    expect(screen.queryByTestId('handover-copy')).not.toBeInTheDocument();
  });

  test('copy puts the whole message on the clipboard', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined);
    Object.assign(navigator, { clipboard: { writeText } });
    show({ accessCode: '12345678' });

    fireEvent.click(screen.getByTestId('handover-copy'));

    await waitFor(() => expect(screen.getByTestId('handover-copy')).toHaveTextContent('userHandover.copied'));
    expect(writeText).toHaveBeenCalledWith(screen.getByTestId('handover-message').textContent);
  });
});
