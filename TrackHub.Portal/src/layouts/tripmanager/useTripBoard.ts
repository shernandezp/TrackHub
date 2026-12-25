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

import { useCallback, useEffect, useMemo, useState } from 'react';
import type { SearchOption } from 'edition/SearchSelect';
import type { TripListFilters } from 'api/tripManagement/trips';
import { useAccountCalendar } from 'context/account';
import { usePageSize } from 'controls/Tables/pageSize';
import { useServerSort } from 'controls/Tables/useServerSort';
import { useTrips } from 'queries/trips';
import { useDebouncedValue } from 'utils/useDebouncedValue';
import { useInitialView } from 'utils/useInitialView';
import { TRIP_EXCEPTIONS } from './tripWriteForms';

export const PAGE_SIZE = 10;
export const ALL = 'all';

interface BoardFilters {
  status: string;
  exception: string;
  transporter: SearchOption | null;
  staff: SearchOption | null;
  from: string;
  to: string;
}

/** The dispatch board's filters, page and sort, and the server page they ask for. */
export function useTripBoard() {
  const pageSize = usePageSize(PAGE_SIZE);
  const [page, setPage] = useState(0);
  const initialException = useInitialView(TRIP_EXCEPTIONS) ?? ALL; // a link can open on one exception
  const [filters, setFilters] = useState<BoardFilters>({
    status: ALL,
    exception: initialException,
    transporter: null,
    staff: null,
    from: '',
    to: '',
  });
  const changeFilters = (change: Partial<BoardFilters>) => {
    setPage(0);
    setFilters((previous) => ({ ...previous, ...change }));
  };

  // The query waits for typing to stop; wired straight through, each keystroke issued a full-page read.
  const [searchDraft, setSearchDraft] = useState('');
  const search = useDebouncedValue(searchDraft);

  // A narrower search can leave the current page past the end of the new result set.
  useEffect(() => {
    setPage(0);
  }, [search]);

  const calendar = useAccountCalendar();
  const resetToFirstPage = useCallback(() => setPage(0), []);
  const sort = useServerSort(resetToFirstPage);
  const query = useMemo<TripListFilters>(
    () => ({
      statuses: filters.status === ALL ? null : [filters.status],
      from: calendar.dayStartIso(filters.from),
      to: calendar.dayEndIso(filters.to),
      transporterId: filters.transporter?.value ?? null,
      staffId: filters.staff?.value ?? null,
      search: search.trim() || null,
      exception: filters.exception === ALL ? null : filters.exception,
      skip: page * pageSize,
      take: pageSize,
      sortBy: sort.by,
      sortDescending: sort.descending,
    }),
    [calendar, filters, search, page, pageSize, sort.by, sort.descending]
  );

  const tripsQuery = useTrips(query);
  const trips = useMemo(() => tripsQuery.data?.items ?? [], [tripsQuery.data]);
  const totalCount = tripsQuery.data?.totalCount ?? 0;

  // Deleting the last row of a page shrinks the total below the page start.
  useEffect(() => {
    if (page > 0 && page * pageSize >= totalCount) {
      setPage(Math.max(0, Math.ceil(totalCount / pageSize) - 1));
    }
  }, [totalCount, page, pageSize]);

  return { filters, changeFilters, searchDraft, setSearchDraft, page, setPage, sort, trips, totalCount };
}

export type TripBoardState = ReturnType<typeof useTripBoard>;
