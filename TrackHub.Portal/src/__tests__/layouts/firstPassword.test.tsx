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
import { MemoryRouter } from 'react-router';
import '@testing-library/jest-dom';
import FirstPasswordPage from 'layouts/authentication/password';
import { firstPasswordErrors } from 'layouts/authentication/password/validation';
import { replaceTemporaryPassword } from 'api/security/logins';
import { TestWrapper } from '../components/testHelpers';

vi.mock('react-i18next', () => ({ useTranslation: () => ({ t: (key: string) => key }) }));
vi.mock('api/security/logins', () => ({ replaceTemporaryPassword: vi.fn() }));

const t = ((key: string) => key) as never;
const TEMPORARY = 'Temp-Passw0rd';
const CHOSEN = 'Chosen-Passw0rd1';

const open = (query = '?email=ana%40example.com') =>
  render(
    <TestWrapper>
      <MemoryRouter initialEntries={[`/account/password${query}`]}>
        <FirstPasswordPage />
      </MemoryRouter>
    </TestWrapper>
  );

const type = (id: string, value: string) =>
  fireEvent.change(document.getElementById(id) as HTMLInputElement, { target: { name: id, value } });

const fillAndSubmit = (chosen = CHOSEN, confirm = chosen) => {
  type('temporaryPassword', TEMPORARY);
  type('newPassword', chosen);
  type('confirmPassword', confirm);
  fireEvent.click(screen.getByRole('button', { name: 'firstPassword.submit' }));
};

describe('first password rules', () => {
  const values = { emailAddress: 'ana@example.com', temporaryPassword: TEMPORARY, newPassword: CHOSEN, confirmPassword: CHOSEN };

  test('a complete form has no errors', () => {
    expect(firstPasswordErrors(values, t)).toEqual({});
  });

  test('each rule names its own field', () => {
    expect(firstPasswordErrors({ ...values, emailAddress: 'not-an-address' }, t)).toEqual({ emailAddress: 'validation.invalidEmail' });
    expect(firstPasswordErrors({ ...values, temporaryPassword: '' }, t)).toEqual({ temporaryPassword: 'validation.requiredField' });
    expect(firstPasswordErrors({ ...values, newPassword: 'weak', confirmPassword: 'weak' }, t)).toEqual({ newPassword: 'validation.passwordComplexity' });
    expect(firstPasswordErrors({ ...values, newPassword: TEMPORARY, confirmPassword: TEMPORARY }, t)).toEqual({ newPassword: 'firstPassword.samePassword' });
    expect(firstPasswordErrors({ ...values, confirmPassword: 'Other-Passw0rd1' }, t)).toEqual({ confirmPassword: 'validation.fieldsMustMatch' });
  });
});

describe('first password page', () => {
  beforeEach(() => vi.clearAllMocks());

  test('the address comes prefilled from the link', () => {
    open();

    expect(document.getElementById('emailAddress')).toHaveValue('ana@example.com');
  });

  test('a form with errors sends nothing', () => {
    open();

    fillAndSubmit(CHOSEN, 'Different-Passw0rd1');

    expect(replaceTemporaryPassword).not.toHaveBeenCalled();
    expect(screen.getByText('validation.fieldsMustMatch')).toBeInTheDocument();
  });

  test('success offers the sign-in and hides the form', async () => {
    vi.mocked(replaceTemporaryPassword).mockResolvedValue({ outcome: 'replaced' });
    open();

    fillAndSubmit();

    await waitFor(() => expect(screen.getByTestId('first-password-done')).toBeInTheDocument());
    expect(replaceTemporaryPassword).toHaveBeenCalledWith('ana@example.com', TEMPORARY, CHOSEN);
    expect(screen.getByRole('button', { name: 'firstPassword.signIn' })).toBeInTheDocument();
    expect(document.getElementById('newPassword')).not.toBeInTheDocument();
  });

  test('every refusal is the same single message', async () => {
    vi.mocked(replaceTemporaryPassword).mockResolvedValue({ outcome: 'refused' });
    open();

    fillAndSubmit();

    await waitFor(() => expect(screen.getByTestId('first-password-error')).toHaveTextContent('firstPassword.refused'));
  });

  test('a password the server finds outside the policy marks the new-password field', async () => {
    vi.mocked(replaceTemporaryPassword).mockResolvedValue({ outcome: 'invalid' });
    open();

    fillAndSubmit();

    await waitFor(() => expect(document.getElementById('newPassword-helper-text')).toHaveTextContent('firstPassword.policy'));
    expect(screen.queryByTestId('first-password-error')).not.toBeInTheDocument();
  });

  test('a failed request is reported as unexpected, not as a wrong password', async () => {
    vi.mocked(replaceTemporaryPassword).mockRejectedValue(new Error('network'));
    open();

    fillAndSubmit();

    await waitFor(() => expect(screen.getByTestId('first-password-error')).toHaveTextContent('errors.unexpected'));
  });
});
