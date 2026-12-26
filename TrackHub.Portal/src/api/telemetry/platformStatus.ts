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

import { executeGraphQL } from 'api/core/graphqlClient';
import type { RequestOptions } from 'api/core/errors';
import { GetPlatformSyncActivityDocument } from './platformStatusOperations';

export async function getPlatformSyncActivity(lookbackMinutes = 60, options?: RequestOptions) {
  const data = await executeGraphQL('telemetry', GetPlatformSyncActivityDocument, { lookbackMinutes }, options);
  return data.platformSyncActivity;
}

export type PlatformSyncActivity = Awaited<ReturnType<typeof getPlatformSyncActivity>>;

// Liveness is the worker's heartbeat (every 5 minutes), not the sync records, which an
// unchanged operator writes once an hour. Three missed beats count as a stopped worker.
export const SYNC_WORKER_FRESH_MS = 15 * 60 * 1000;

export function deriveSyncWorkerState(
  activity: Pick<PlatformSyncActivity, 'lastWorkerHeartbeatAt' | 'hasEnabledGpsIntegration'> | undefined,
  now: number = Date.now()
): 'up' | 'down' | 'unknown' {
  // No enabled GPS integration anywhere ⇒ nothing to sync. Never render that as a failure.
  if (!activity?.hasEnabledGpsIntegration) return 'unknown';

  const heartbeat = activity.lastWorkerHeartbeatAt ? new Date(activity.lastWorkerHeartbeatAt).getTime() : Number.NaN;
  return now - heartbeat <= SYNC_WORKER_FRESH_MS ? 'up' : 'down';
}
