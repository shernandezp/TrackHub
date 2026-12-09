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

import { useEffect, useMemo, useContext } from 'react';
import { useOperatorLookup } from 'queries/operators';
import { useAllGeofences } from 'queries/geofences';
import type { SelectListItem } from 'controls/Dialogs/CustomSelect';
import type { SearchOptionsHook } from 'edition/SearchSelect';
import { useAccountDeviceOptions, useUserTransporterOptions } from 'edition/pickerOptions';
import { ACCOUNT_STATUS_NAME, ACCOUNT_STATUS_I18N } from 'data/accountStatuses';
import { LoadingContext } from 'LoadingContext';
import { useTranslation } from 'react-i18next';
import { useAuth } from 'AuthContext';

/**
 * The filter form is catalog-driven: each catalog row carries its filter definitions as JSON, so
 * adding a report or a filter is a backend-only change. A filter is optional unless its definition
 * says `required`: an empty optional value means "no filter" server-side.
 */
export type FilterDataType = 'text' | 'guid' | 'datetime' | 'number';
export type FilterPickerSource = 'transporters' | 'operators' | 'geofences' | 'accountStatus' | 'devices';

export interface ReportFilterDefinition {
  name: string;
  type: FilterDataType;
  labelKey: string;
  source?: FilterPickerSource;
  required?: boolean;
}

const DATA_TYPES: readonly FilterDataType[] = ['text', 'guid', 'datetime', 'number'];
const PICKER_SOURCES: readonly FilterPickerSource[] = [
  'transporters',
  'operators',
  'geofences',
  'accountStatus',
  'devices',
];

/**
 * Parses defensively: a malformed document yields no filters, a malformed entry is dropped, and an
 * unknown datatype or picker source falls back to free input, so a newer backend never breaks the form.
 */
export function parseFilterDefinitions(json: string | null | undefined): ReportFilterDefinition[] {
  if (!json) return [];

  let parsed: unknown;
  try {
    parsed = JSON.parse(json);
  } catch {
    return [];
  }
  if (!Array.isArray(parsed)) return [];

  const definitions: ReportFilterDefinition[] = [];
  for (const entry of parsed) {
    if (typeof entry !== 'object' || entry === null) continue;
    const { name, type, labelKey, source, required } = entry as Record<string, unknown>;
    if (typeof name !== 'string' || name === '' || typeof labelKey !== 'string' || labelKey === '') {
      continue;
    }
    definitions.push({
      name,
      type: DATA_TYPES.includes(type as FilterDataType) ? (type as FilterDataType) : 'text',
      labelKey,
      source: PICKER_SOURCES.includes(source as FilterPickerSource)
        ? (source as FilterPickerSource)
        : undefined,
      ...(required === true ? { required: true } : {}),
    });
  }
  return definitions;
}

export const SEARCH_PICKER_SOURCES = {
  transporters: useUserTransporterOptions,
  devices: useAccountDeviceOptions,
} as const satisfies Partial<Record<FilterPickerSource, SearchOptionsHook>>;

export type SearchPickerSource = keyof typeof SEARCH_PICKER_SOURCES;
export type ListPickerSource = Exclude<FilterPickerSource, SearchPickerSource>;

export function isSearchPickerSource(source: FilterPickerSource): source is SearchPickerSource {
  return source in SEARCH_PICKER_SOURCES;
}

export interface ReportFiltersModel {
  definitions: ReportFilterDefinition[];
  optionsBySource: Record<ListPickerSource, SelectListItem[]>;
}

function useFiltersData(filtersJson: string | null | undefined): ReportFiltersModel {
  const { t } = useTranslation();
  const { isAuthenticated } = useAuth();
  const { setLoading } = useContext(LoadingContext);

  const definitions = useMemo(() => parseFilterDefinitions(filtersJson), [filtersJson]);
  const needs = (source: FilterPickerSource) => definitions.some((d) => d.source === source);

  const operatorsQuery = useOperatorLookup({ enabled: isAuthenticated && needs('operators') });
  const geofencesQuery = useAllGeofences({}, {
    enabled: isAuthenticated && needs('geofences'),
  });

  useEffect(() => {
    setLoading(operatorsQuery.isFetching || geofencesQuery.isFetching);
  }, [
    operatorsQuery.isFetching,
    geofencesQuery.isFetching,
    setLoading,
  ]);

  const optionsBySource = useMemo<Record<ListPickerSource, SelectListItem[]>>(
    () => ({
      operators: (operatorsQuery.data ?? []).map((operator) => ({
        value: operator.operatorId,
        label: operator.name,
      })),
      // Deactivated geofences stay listed: recorded visit history keeps referencing them.
      geofences: (geofencesQuery.data ?? [])
        .map((geofence) => ({ value: geofence.geofenceId as string, label: geofence.name }))
        .sort((a, b) => a.label.localeCompare(b.label)),
      accountStatus: Object.values(ACCOUNT_STATUS_NAME).map((name) => ({
        value: name,
        label: t(ACCOUNT_STATUS_I18N[name]),
      })),
    }),
    [operatorsQuery.data, geofencesQuery.data, t]
  );

  return { definitions, optionsBySource };
}

export default useFiltersData;
