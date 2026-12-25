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

import { useTranslation } from 'react-i18next';
import type { Trip } from 'api/tripManagement/trips';
import { formatDateTime } from 'utils/dateUtils';

export const statusColor = (value: string) =>
  value === 'InProgress'
    ? 'info'
    : value === 'Completed'
      ? 'success'
      : value === 'Paused'
        ? 'warning'
        : value === 'Created'
          ? 'primary'
          : 'secondary';

export const phaseColor = (phase: string) =>
  phase === 'Overdue'
    ? 'error'
    : phase === 'InTransit'
      ? 'info'
      : phase === 'AtOrigin' || phase === 'AtStop'
        ? 'warning'
        : phase === 'Completed'
          ? 'success'
          : 'secondary';

/**
 * The backend hands over the phase plus the stop it concerns; the sentence ("Loading at
 * Plant 3", "In transit → Client X (ETA 11:05)") is built here because it is a UI reading of
 * those facts, not a stored string.
 */
export function usePhaseLabel() {
  const { t } = useTranslation();
  return (trip: Trip): string => {
    const phase = t(`trips.phases.${trip.phase}` as 'trips.phases.Scheduled');
    if (!trip.phaseStopName) return phase;
    const eta = trip.phaseEtaAt ? ` (${t('trips.eta')} ${formatDateTime(trip.phaseEtaAt)})` : '';
    return `${phase} · ${trip.phaseStopName}${eta}`;
  };
}
