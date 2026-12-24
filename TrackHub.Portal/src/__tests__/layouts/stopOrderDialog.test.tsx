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
import { TestWrapper } from '../components/testHelpers';
import StopOrderDialog from 'layouts/tripmanager/components/StopOrderDialog';
import TollMapImportButton from 'layouts/systemadmin/components/tollCatalog/TollMapImportButton';
import type { TripStop } from 'api/tripManagement/trips';

vi.mock('react-i18next', () => ({
  useTranslation: () => ({ t: (key: string) => key }),
}));

const suggestionQuery = vi.fn();
const importFromMap = vi.fn();

vi.mock('queries/routing', () => ({
  useStopOrderSuggestion: (tripId: string, keepLastStop: boolean, options: { enabled?: boolean }) =>
    suggestionQuery(tripId, keepLastStop, options),
  useImportTollStationsFromMap: () => ({ mutateAsync: importFromMap }),
}));

const stop = (tripStopId: string, sequence: number, name: string) => ({ tripStopId, sequence, name }) as TripStop;
const stops = [stop('a', 1, 'Warehouse'), stop('b', 2, 'Port'), stop('c', 3, 'Depot')];

const suggestion = (overrides: Record<string, unknown> = {}) => ({
  isFetching: false,
  data: {
    orderedStopIds: ['b', 'a', 'c'],
    currentDurationSeconds: 7200,
    suggestedDurationSeconds: 5400,
    improved: true,
    windowsIgnored: false,
    ...overrides,
  },
});

function renderDialog(onApply = vi.fn().mockResolvedValue(undefined), setOpen = vi.fn()) {
  render(
    <TestWrapper>
      <StopOrderDialog open setOpen={setOpen} tripId="trip-1" stops={stops} onApply={onApply} />
    </TestWrapper>
  );
  return { onApply, setOpen };
}

describe('StopOrderDialog', () => {
  beforeEach(() => {
    suggestionQuery.mockReset();
    importFromMap.mockReset();
  });

  test('shows both driving times and marks the stops that move', () => {
    suggestionQuery.mockReturnValue(suggestion());
    renderDialog();

    expect(screen.getByText(/tripStops\.suggest\.current/)).toBeInTheDocument();
    expect(screen.getByText(/tripStops\.suggest\.suggested/)).toBeInTheDocument();
    expect(screen.getByTestId('suggested-stop-1')).toHaveTextContent('Port');
    expect(screen.getByTestId('suggested-stop-1')).toHaveTextContent('tripStops.suggest.moved');
    expect(screen.getByTestId('suggested-stop-3')).toHaveTextContent('Depot');
    expect(screen.getByTestId('suggested-stop-3')).not.toHaveTextContent('tripStops.suggest.moved');
  });

  test('applies the suggested order and closes', async () => {
    suggestionQuery.mockReturnValue(suggestion());
    const { onApply, setOpen } = renderDialog();

    fireEvent.click(screen.getByText('tripStops.suggest.apply'));

    await waitFor(() => expect(setOpen).toHaveBeenCalledWith(false));
    expect(onApply).toHaveBeenCalledWith(['b', 'a', 'c']);
  });

  test('offers only Close when the current order is already the shortest', () => {
    suggestionQuery.mockReturnValue(suggestion({ improved: false, orderedStopIds: ['a', 'b', 'c'] }));
    renderDialog();

    expect(screen.getByText('tripStops.suggest.alreadyBest')).toBeInTheDocument();
    expect(screen.queryByText('tripStops.suggest.apply')).not.toBeInTheDocument();
    expect(screen.getByText('generic.close')).toBeInTheDocument();
  });

  test('says when planned arrival windows were not considered', () => {
    suggestionQuery.mockReturnValue(suggestion({ windowsIgnored: true }));
    renderDialog();

    expect(screen.getByText('tripStops.suggest.windowsIgnored')).toBeInTheDocument();
  });

  test('asks again when the last stop may move', () => {
    suggestionQuery.mockReturnValue(suggestion());
    renderDialog();

    fireEvent.click(screen.getByRole('switch'));

    expect(suggestionQuery).toHaveBeenLastCalledWith('trip-1', false, { enabled: true });
  });
});

describe('TollMapImportButton', () => {
  beforeEach(() => importFromMap.mockReset());

  const confirm = async () => {
    fireEvent.click(screen.getByText('tolls.catalog.loadFromMap'));
    expect(screen.getByText('tolls.catalog.loadFromMapMessage')).toBeInTheDocument();
    fireEvent.click(screen.getByText('generic.confirm'));
  };

  test('loads the stations after a confirmation and reports how many were added', async () => {
    importFromMap.mockResolvedValue({ rowsRead: 3, stationsCreated: 3, errors: [] });
    render(<TestWrapper><TollMapImportButton /></TestWrapper>);

    await confirm();

    await waitFor(() => expect(screen.getByText(/tolls\.catalog\.loadFromMapCreated/)).toBeInTheDocument());
    expect(importFromMap).toHaveBeenCalledTimes(1);
  });

  test('says so when the road data holds no new plaza', async () => {
    importFromMap.mockResolvedValue({ rowsRead: 0, stationsCreated: 0, errors: [] });
    render(<TestWrapper><TollMapImportButton /></TestWrapper>);

    await confirm();

    await waitFor(() => expect(screen.getByText('tolls.catalog.loadFromMapNone')).toBeInTheDocument());
  });
});
