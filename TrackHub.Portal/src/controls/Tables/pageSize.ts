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

import { useSyncExternalStore } from 'react';

export const PAGE_SIZE_OPTIONS = [10, 25, 50, 100];

const STORAGE_KEY = 'trackhub.rowsPerPage';
const listeners = new Set<() => void>();

function readPreference(): number | null {
  const stored = Number(window.localStorage.getItem(STORAGE_KEY));
  return PAGE_SIZE_OPTIONS.includes(stored) ? stored : null;
}

function subscribe(listener: () => void): () => void {
  listeners.add(listener);
  return () => listeners.delete(listener);
}

export function setPageSizePreference(size: number): void {
  window.localStorage.setItem(STORAGE_KEY, String(size));
  listeners.forEach((listener) => listener());
}

/** The rows-per-page the user chose on any list, or the list's own default until they choose. */
export function usePageSize(defaultSize: number): number {
  return useSyncExternalStore(subscribe, readPreference, () => null) ?? defaultSize;
}
