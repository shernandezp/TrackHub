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
import type {
  GetTripRoutingCapabilitiesQuery,
  SuggestTripStopOrderQuery,
  ImportTollStationsFromMapMutation,
} from './generated/graphql';
import {
  GetTripRoutingCapabilitiesDocument,
  SuggestTripStopOrderDocument,
  ImportTollStationsFromMapDocument,
} from './routingOperations';

export type RoutingCapabilities = GetTripRoutingCapabilitiesQuery['tripRoutingCapabilities'];
export type StopOrderSuggestion = SuggestTripStopOrderQuery['suggestTripStopOrder'];
export type TollMapImportResult = ImportTollStationsFromMapMutation['importTollStationsFromMap'];

export async function getTripRoutingCapabilities(options?: RequestOptions): Promise<RoutingCapabilities> {
  const data = await executeGraphQL('tripManagement', GetTripRoutingCapabilitiesDocument, undefined, options);
  return data.tripRoutingCapabilities;
}

export async function suggestTripStopOrder(
  tripId: string,
  keepLastStop: boolean,
  options?: RequestOptions
): Promise<StopOrderSuggestion> {
  const data = await executeGraphQL('tripManagement', SuggestTripStopOrderDocument, { tripId, keepLastStop }, options);
  return data.suggestTripStopOrder;
}

export async function importTollStationsFromMap(): Promise<TollMapImportResult> {
  const data = await executeGraphQL('tripManagement', ImportTollStationsFromMapDocument);
  return data.importTollStationsFromMap;
}
