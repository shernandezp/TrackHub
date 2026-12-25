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

import { ApiError } from 'api/core/errors';

const NOT_FOUND = 'NOT_FOUND';
const REPLICA_WAIT_MS = 10_000;
const RETRY_EVERY_MS = 500;

interface ReplicaWait {
  timeoutMs?: number;
  intervalMs?: number;
  pause?: (milliseconds: number) => Promise<void>;
}

const sleep = (milliseconds: number) => new Promise<void>((resolve) => setTimeout(resolve, milliseconds));

// A record just created in one service reaches the others a moment later. An action that needs it
// there is repeated while the answer is "not found", for a short while; any other failure is final.
export async function whenReplicated<T>(
  action: () => Promise<T>,
  { timeoutMs = REPLICA_WAIT_MS, intervalMs = RETRY_EVERY_MS, pause = sleep }: ReplicaWait = {}
): Promise<T> {
  for (let waited = 0; ; waited += intervalMs) {
    try {
      return await action();
    } catch (error) {
      const notThereYet = error instanceof ApiError && error.code === NOT_FOUND;
      if (!notThereYet || waited + intervalMs > timeoutMs) throw error;
      await pause(intervalMs);
    }
  }
}