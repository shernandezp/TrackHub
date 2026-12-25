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

import { render, renderHook, screen } from '@testing-library/react';
import '@testing-library/jest-dom';
import useUserTableData from 'layouts/manageadmin/data/usersTableData';
import { TestWrapper } from '../components/testHelpers';

const LOCKED_UNTIL = '2999-01-01T00:00:00Z';
const users = vi.hoisted(() => ({ items: [] as Record<string, unknown>[] }));

vi.mock('react-i18next', () => ({ useTranslation: () => ({ t: (key: string) => key }) }));
vi.mock('queries/users', () => {
  const idle = () => ({ mutateAsync: vi.fn(), isPending: false });
  return {
    useUsersByAccount: () => ({ data: { items: users.items, totalCount: users.items.length }, isFetching: false }),
    useCurrentUser: () => ({ data: { userId: 'me' } }),
    useUpdateUser: idle,
    useCreateUserWithAccess: idle,
    useDeleteUser: idle,
    useUpdatePassword: idle,
    useUnlockUser: idle,
  };
});
vi.mock('queries/memberships', () => ({ useIssueAccessCode: () => ({ mutateAsync: vi.fn() }) }));
vi.mock('AuthContext', () => ({ useAuth: () => ({ isAuthenticated: true }) }));

function showRowOf(user: { linkPending: boolean; lockedUntil: string | null }) {
  users.items = [{ userId: 'u1', username: 'ana', emailAddress: 'ana@mail.com', firstName: 'Ana', lastName: 'Lopez', ...user }];
  const { result } = renderHook(() =>
    useUserTableData(true, vi.fn(), vi.fn(), vi.fn(), { skip: 0, take: 10 }, { onHandover: vi.fn(), onEmailInUse: vi.fn() }));
  const [row] = result.current.data.rows;
  render(<TestWrapper>{row.status}{row.password}</TestWrapper>);
}

test('a person who has not entered the access code can be given a new code and nothing else', () => {
  showRowOf({ linkPending: true, lockedUntil: LOCKED_UNTIL });

  expect(screen.getByTestId('access-code-pending')).toBeInTheDocument();
  expect(screen.getByText(/user\.newCode/)).toBeInTheDocument();
  expect(screen.queryByText(/user\.unlock/)).toBeNull();
  expect(screen.queryByText('user.password')).toBeNull();
});

test('a locked person who already has access can be unlocked and have the password reset', () => {
  showRowOf({ linkPending: false, lockedUntil: LOCKED_UNTIL });

  expect(screen.getByText(/user\.unlock/)).toBeInTheDocument();
  expect(screen.getByText('user.password')).toBeInTheDocument();
  expect(screen.queryByTestId('access-code-pending')).toBeNull();
});

test('a person with access who is not locked shows as active', () => {
  showRowOf({ linkPending: false, lockedUntil: null });

  expect(screen.getByText('generic.active')).toBeInTheDocument();
  expect(screen.queryByText(/user\.unlock/)).toBeNull();
});