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

import { render, renderHook, screen, waitFor } from '@testing-library/react';
import type { ReactNode } from 'react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { describe, expect, it, vi } from 'vitest';
import { useTransporterConnectivity } from 'queries/connectivity';
import UnitOnlineDot, { unitOptionLabel } from 'controls/UnitOnlineDot';
import { TestWrapper } from '../components/testHelpers';

const minutesFromNow = (minutes: number) => new Date(Date.now() + minutes * 60_000).toISOString();

vi.mock('api/telemetry/connectivity', () => ({
  getTransporterConnectivity: vi.fn(async () => [
    { transporterId: 'fresh', lastPositionAt: minutesFromNow(-2), onlineUntil: minutesFromNow(3), backgroundSync: true },
    { transporterId: 'stale', lastPositionAt: minutesFromNow(-90), onlineUntil: minutesFromNow(-15), backgroundSync: true },
    { transporterId: 'silent', lastPositionAt: null, onlineUntil: null, backgroundSync: true },
    { transporterId: 'unread', lastPositionAt: minutesFromNow(-90), onlineUntil: minutesFromNow(-15), backgroundSync: false },
  ]),
}));

const createWrapper = () => {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return ({ children }: { children: ReactNode }) => (
    <QueryClientProvider client={client}>
      <TestWrapper>{children}</TestWrapper>
    </QueryClientProvider>
  );
};

describe('useTransporterConnectivity', () => {
  it('tells online, offline, not refreshed and unavailable apart', async () => {
    const wrapper = createWrapper();
    const { result } = renderHook(() => useTransporterConnectivity(), { wrapper });

    expect(result.current.loaded).toBe(false);
    expect(result.current.of('fresh')).toEqual({ status: 'unavailable' });

    await waitFor(() => expect(result.current.loaded).toBe(true));
    expect(result.current.of('fresh')).toMatchObject({ status: 'online', online: true });
    expect(result.current.of('stale')).toMatchObject({ status: 'offline', online: false });
    expect(result.current.of('silent')).toEqual({ status: 'offline', online: false, lastPositionAt: null });
    expect(result.current.of('unread')).toMatchObject({ status: 'notRefreshed', online: false });
    expect(result.current.of('not-visible')).toEqual({ status: 'unavailable' });
  });
});

describe('UnitOnlineDot', () => {
  it('names a picker option by the unit alone and keeps the status on standalone dots', () => {
    render(
      <>
        <li role="option" aria-selected={false}>{unitOptionLabel({ value: 'fresh', label: 'AAA000' })}</li>
        <UnitOnlineDot transporterId="stale">AAB000</UnitOnlineDot>
      </>,
      { wrapper: createWrapper() },
    );

    expect(screen.getByRole('option', { name: 'AAA000' })).toBeTruthy();
    expect(screen.getAllByRole('img')).toHaveLength(1);
  });
});
