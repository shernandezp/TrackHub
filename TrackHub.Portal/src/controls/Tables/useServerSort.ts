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

import { useCallback, useMemo, useState } from 'react';

export interface ServerSort {
  /** The `sortKey` of the column the server orders by; null keeps the list's own order. */
  by: string | null;
  descending: boolean;
  onChange: (sortKey: string) => void;
}

/** Column sort for a server-paged list: the same column again flips the direction, a third time clears it. */
export function useServerSort(onChange?: () => void): ServerSort {
  const [state, setState] = useState<{ by: string | null; descending: boolean }>({ by: null, descending: false });

  const change = useCallback(
    (sortKey: string) => {
      setState((current) => {
        if (current.by !== sortKey) return { by: sortKey, descending: false };
        return current.descending ? { by: null, descending: false } : { by: sortKey, descending: true };
      });
      onChange?.();
    },
    [onChange]
  );

  return useMemo(() => ({ ...state, onChange: change }), [state, change]);
}
