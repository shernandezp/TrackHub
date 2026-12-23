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

import { act, fireEvent, render, renderHook, screen } from '@testing-library/react';
import { useColumnChoice } from 'controls/Tables/useColumnChoice';
import { useServerSort } from 'controls/Tables/useServerSort';
import Table from 'controls/Tables/Table';
import { TestWrapper } from '../components/testHelpers';

describe('useServerSort', () => {
  it('goes ascending, then descending, then back to the list order', () => {
    const onChange = vi.fn();
    const { result } = renderHook(() => useServerSort(onChange));

    act(() => result.current.onChange('amount'));
    expect(result.current).toMatchObject({ by: 'amount', descending: false });
    act(() => result.current.onChange('amount'));
    expect(result.current).toMatchObject({ by: 'amount', descending: true });
    act(() => result.current.onChange('amount'));
    expect(result.current).toMatchObject({ by: null, descending: false });
    expect(onChange).toHaveBeenCalledTimes(3);
  });

  it('starts ascending on another column', () => {
    const { result } = renderHook(() => useServerSort());

    act(() => result.current.onChange('amount'));
    act(() => result.current.onChange('amount'));
    act(() => result.current.onChange('date'));
    expect(result.current).toMatchObject({ by: 'date', descending: false });
  });
});

const COLUMNS = [
  { name: 'select', title: '' },
  { name: 'code', title: 'Code' },
  { name: 'customer', title: 'Customer' },
  { name: 'id' },
];

function Probe() {
  const { columns, chooser } = useColumnChoice('test-list', COLUMNS);
  return (
    <>
      {chooser}
      <output data-testid="visible">{columns.map((column) => column.name).join(',')}</output>
    </>
  );
}

describe('useColumnChoice', () => {
  beforeEach(() => window.localStorage.clear());

  it('hides a column, remembers it, and never offers the untitled ones', () => {
    const { unmount } = render(<Probe />, { wrapper: TestWrapper });
    fireEvent.click(screen.getByTestId('columns-test-list'));

    expect(screen.getAllByRole('menuitem')).toHaveLength(2);
    fireEvent.click(screen.getByRole('menuitem', { name: 'Customer' }));
    expect(screen.getByTestId('visible').textContent).toBe('select,code,id');

    unmount();
    render(<Probe />, { wrapper: TestWrapper });
    expect(screen.getByTestId('visible').textContent).toBe('select,code,id');
  });

  it('keeps the last titled column visible', () => {
    render(<Probe />, { wrapper: TestWrapper });
    fireEvent.click(screen.getByTestId('columns-test-list'));
    fireEvent.click(screen.getByRole('menuitem', { name: 'Customer' }));

    expect(screen.getByRole('menuitem', { name: 'Code' }).getAttribute('aria-disabled')).toBe('true');
  });
});

function SortedList() {
  const sort = useServerSort();
  return (
    <Table
      serverPaged
      serverSort={sort}
      columns={[{ name: 'code', title: 'Code', sortKey: 'code' }, { name: 'notes', title: 'Notes' }, { name: 'id' }]}
      rows={[{ code: 'A-1', notes: 'n', id: '1' }]}
    />
  );
}

describe('a server-sorted header', () => {
  it('sorts from the keyboard with Enter or Space, says so, and leaves the other columns alone', () => {
    render(<TestWrapper><SortedList /></TestWrapper>);
    const code = screen.getByRole('columnheader', { name: /Code/ });
    const notes = screen.getByRole('columnheader', { name: /Notes/ });

    fireEvent.keyDown(code, { key: 'Enter' });
    expect(code).toHaveAttribute('aria-sort', 'ascending');
    fireEvent.keyDown(code, { key: ' ' });
    expect(code).toHaveAttribute('aria-sort', 'descending');

    expect(code).toHaveAttribute('tabindex', '0');
    expect(notes).not.toHaveAttribute('tabindex');
    fireEvent.click(notes);
    expect(code).toHaveAttribute('aria-sort', 'descending');
  });
});
