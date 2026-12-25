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
import AccessCodeCard from 'layouts/profile/components/AccessCodeCard';
import { TestWrapper } from '../components/testHelpers';

const redeem = vi.fn();

vi.mock('react-i18next', () => ({
  useTranslation: () => ({
    t: (key: string, params?: Record<string, unknown>) => (params ? `${key} ${Object.values(params).join(' ')}` : key),
  }),
}));
vi.mock('queries/memberships', () => ({ useRedeemAccessCode: () => ({ mutateAsync: redeem, isPending: false }) }));

const submit = (code: string) => {
  fireEvent.change(document.getElementById('accessCode') as HTMLInputElement, { target: { value: code } });
  fireEvent.click(screen.getByRole('button', { name: 'accessCode.redeem' }));
};

describe('access code card', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    render(
      <TestWrapper>
        <AccessCodeCard />
      </TestWrapper>
    );
  });

  test('nothing is sent without a code', () => {
    expect(screen.getByRole('button', { name: 'accessCode.redeem' })).toBeDisabled();
  });

  test('a redeemed code names the account that was added', async () => {
    redeem.mockResolvedValue({ accountName: 'Beta Rentals' });

    submit(' 12345678 ');

    await waitFor(() => expect(screen.getByTestId('access-code-added')).toHaveTextContent('accessCode.added Beta Rentals'));
    expect(redeem).toHaveBeenCalledWith('12345678');
    expect(document.getElementById('accessCode')).toHaveValue('');
  });

  test('an account whose name could not be read is still confirmed', async () => {
    redeem.mockResolvedValue({});

    submit('12345678');

    await waitFor(() => expect(screen.getByTestId('access-code-added')).toHaveTextContent('accessCode.addedUnnamed'));
  });

  test('a refused code leaves the field as typed and confirms nothing', async () => {
    redeem.mockRejectedValue(new Error('ACCESS_CODE_INVALID'));

    submit('00000000');

    await waitFor(() => expect(redeem).toHaveBeenCalled());
    expect(screen.queryByTestId('access-code-added')).not.toBeInTheDocument();
    expect(document.getElementById('accessCode')).toHaveValue('00000000');
  });
});
