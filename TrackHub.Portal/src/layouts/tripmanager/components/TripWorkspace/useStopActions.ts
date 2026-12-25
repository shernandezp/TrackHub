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

import { useRef, useState } from 'react';
import { useStopProgress } from 'queries/trips';
import { isTransportFailure } from 'api/core/errors';
import { newClientEventId } from '../../tripWriteForms';

/** Records that a unit arrived at, left or skipped a stop. */
export function useStopActions(selectedTripId: string | null) {
  const stopProgress = useStopProgress();
  const [skipStopId, setSkipStopId] = useState<string | null>(null);
  const [skipReason, setSkipReason] = useState('');
  const [skipEventId, setSkipEventId] = useState('');
  // Arrive and depart reuse one clientEventId until the attempt succeeds, so a retry stays idempotent.
  const stopAttempt = useRef<{ key: string; clientEventId: string; occurredAt: string } | null>(null);

  const handleStopAction = (action: 'arrive' | 'depart' | 'skip', tripStopId: string) => {
    if (!selectedTripId) return;
    if (action === 'skip') {
      setSkipStopId(tripStopId);
      setSkipReason('');
      setSkipEventId(newClientEventId());
      return;
    }
    if (stopProgress.isPending) return;
    const key = `${action}:${tripStopId}`;
    if (stopAttempt.current?.key !== key) {
      stopAttempt.current = { key, clientEventId: newClientEventId(), occurredAt: new Date().toISOString() };
    }
    const { clientEventId, occurredAt } = stopAttempt.current;
    stopProgress.mutate(
      { action, tripId: selectedTripId, tripStopId, occurredAt, clientEventId },
      {
        // Only a lost request is retried with the same id and time; an answered one starts afresh.
        onSettled: (_data, error) => {
          if (!error || !isTransportFailure(error)) stopAttempt.current = null;
        },
      }
    );
  };

  const saveSkip = async () => {
    if (!selectedTripId || !skipStopId || !skipReason.trim()) return;
    try {
      await stopProgress.mutateAsync({
        action: 'skip',
        tripId: selectedTripId,
        tripStopId: skipStopId,
        occurredAt: new Date().toISOString(),
        clientEventId: skipEventId,
        reason: skipReason,
      });
      setSkipStopId(null);
    } catch {
      // Surfaced by the global toast; the same clientEventId is reused on retry.
    }
  };

  return {
    handleStopAction,
    pending: stopProgress.isPending,
    skipProps: {
      open: !!skipStopId,
      setOpen: () => setSkipStopId(null),
      handleSave: saveSkip,
      reason: skipReason,
      onReasonChange: setSkipReason,
    },
  };
}
