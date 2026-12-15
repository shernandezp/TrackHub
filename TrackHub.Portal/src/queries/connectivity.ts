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

import { useCallback, useMemo } from 'react';
import { useQuery } from '@tanstack/react-query';
import { getTransporterConnectivity } from 'api/telemetry/connectivity';
import { useNow } from 'utils/useNow';

export const connectivityKeys = {
  all: ['transporterConnectivity'] as const,
};

/**
 * - `notRefreshed`: the account has no background sync, so its last positions are only read while
 *   someone has the live map open; an expired window says nothing about the device.
 * - `unavailable`: no answer for the unit (still loading, Telemetry unreachable, or not visible).
 */
export type ConnectivityStatus = 'online' | 'offline' | 'notRefreshed' | 'unavailable';

export interface UnitConnectivity {
  status: ConnectivityStatus;
  /** Whether the last position is inside the unit's online window; undefined without an answer. */
  online?: boolean;
  lastPositionAt?: string | null;
}

export function useTransporterConnectivity() {
  const query = useQuery({
    queryKey: connectivityKeys.all,
    queryFn: ({ signal }) => getTransporterConnectivity({ signal }),
    staleTime: 30_000,
    refetchInterval: 60_000,
    refetchIntervalInBackground: false,
    // A failure already shows every unit as unavailable; a toast every minute would add nothing.
    meta: { silent: true },
  });
  const now = useNow();
  const byTransporter = useMemo(
    () => new Map((query.data ?? []).map((row) => [row.transporterId, row])),
    [query.data]
  );

  const of = useCallback(
    (transporterId: string): UnitConnectivity => {
      const row = byTransporter.get(transporterId);
      if (!row) return { status: 'unavailable' };
      const online = !!row.onlineUntil && now < new Date(row.onlineUntil).getTime();
      const status = online ? 'online' : row.backgroundSync ? 'offline' : 'notRefreshed';
      return { status, online, lastPositionAt: row.lastPositionAt };
    },
    [byTransporter, now]
  );

  return { of, loaded: query.data !== undefined };
}
