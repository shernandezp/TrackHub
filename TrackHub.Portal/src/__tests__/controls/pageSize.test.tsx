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

import { act, render, screen } from '@testing-library/react';
import { setPageSizePreference, usePageSize } from 'controls/Tables/pageSize';

function Probe({ id, defaultSize }: { id: string; defaultSize: number }) {
  return <span data-testid={id}>{usePageSize(defaultSize)}</span>;
}

describe('rows-per-page preference', () => {
  beforeEach(() => window.localStorage.clear());

  it('each list keeps its own default until the user chooses', () => {
    render(<><Probe id="a" defaultSize={10} /><Probe id="b" defaultSize={25} /></>);
    expect(screen.getByTestId('a')).toHaveTextContent('10');
    expect(screen.getByTestId('b')).toHaveTextContent('25');
  });

  it('a choice applies to every mounted list at once and survives a remount', () => {
    const { unmount } = render(<><Probe id="a" defaultSize={10} /><Probe id="b" defaultSize={25} /></>);
    act(() => setPageSizePreference(50));
    expect(screen.getByTestId('a')).toHaveTextContent('50');
    expect(screen.getByTestId('b')).toHaveTextContent('50');
    unmount();
    render(<Probe id="c" defaultSize={10} />);
    expect(screen.getByTestId('c')).toHaveTextContent('50');
  });

  it('a stored value outside the offered sizes is ignored', () => {
    window.localStorage.setItem('trackhub.rowsPerPage', '7');
    render(<Probe id="a" defaultSize={10} />);
    expect(screen.getByTestId('a')).toHaveTextContent('10');
  });
});
