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

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import * as api from 'api/tripManagement/routing';
import { tripKeys } from 'queries/trips';

export const routingKeys = {
  capabilities: () => [...tripKeys.all, 'routingCapabilities'] as const,
  stopOrder: (tripId: string, keepLastStop: boolean) => [...tripKeys.detail(tripId), 'stopOrder', keepLastStop] as const,
};

/** What the deployment's routing provider offers; it only changes with a deployment. */
export function useTripRoutingCapabilities(options: { enabled?: boolean } = {}) {
  return useQuery({
    queryKey: routingKeys.capabilities(),
    queryFn: ({ signal }) => api.getTripRoutingCapabilities({ signal }),
    enabled: options.enabled ?? true,
    staleTime: Infinity,
  });
}

/** Keyed under the trip's detail, so any change to the trip or its stops drops a stale suggestion. */
export function useStopOrderSuggestion(tripId: string, keepLastStop: boolean, options: { enabled?: boolean } = {}) {
  return useQuery({
    queryKey: routingKeys.stopOrder(tripId, keepLastStop),
    queryFn: ({ signal }) => api.suggestTripStopOrder(tripId, keepLastStop, { signal }),
    enabled: (options.enabled ?? true) && !!tripId,
    gcTime: 0,
  });
}

export function useImportTollStationsFromMap() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: () => api.importTollStationsFromMap(),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: tripKeys.tolls }),
  });
}
