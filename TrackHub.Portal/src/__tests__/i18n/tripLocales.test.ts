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

import { ERROR_CODE_I18N } from 'api/core/errors';
import en from 'locales/en.json';
import es from 'locales/es.json';

const resolveKey = (bundle: unknown, key: string): unknown =>
  key.split('.').reduce<unknown>(
    (acc, part) =>
      acc && typeof acc === 'object' ? (acc as Record<string, unknown>)[part] : undefined,
    bundle
  );

const flatten = (obj: Record<string, unknown>, prefix = ''): string[] =>
  Object.entries(obj).flatMap(([key, value]) =>
    value && typeof value === 'object'
      ? flatten(value as Record<string, unknown>, `${prefix}${key}.`)
      : [`${prefix}${key}`]
  );

/** Each namespace must keep exact EN/ES key parity. */
const TRIP_NAMESPACES = ['trips', 'tripStops', 'tripShare', 'pod', 'tolls', 'tripTracking'];

/** Route labels — a missing one leaves an untranslated Sidenav entry. */
const SCREEN_KEYS = ['screen.tripManager', 'screen.tripTracking'];

/**
 * Cast at the key expression, so only this test can catch a missing member. The literals mirror
 * TripManagement's Domain/Constants/TripConstants.cs.
 */
const TRIP_STATUSES = ['Created', 'InProgress', 'Paused', 'Completed', 'Cancelled', 'Aborted'];
const STOP_STATUSES = ['Pending', 'Arrived', 'Departed', 'Skipped'];
/** Form-only trip shapes (tripWriteForms TRIP_TYPES) — labels are built as `trips.type.${type}`. */
const TRIP_FORM_TYPES = ['single', 'round', 'multi'];
// 'Route' is the built-in router's source
const ETA_SOURCES = ['Ors', 'Planned', 'Unavailable', 'Route'];
const TOLL_STATUSES = ['Computed', 'PartialNoTariff', 'NoStations', 'NotComputed'];
const POD_KINDS = ['Signature', 'Photo', 'Manifest', 'BillOfLading', 'Receipt', 'Other'];
const DELIVERY_STATUSES = ['Pending', 'Delivered', 'PartiallyDelivered', 'Rejected'];
/** Manager `ScanStatus` values a POD attachment can report while it is queued. */
const SCAN_STATUSES = ['Pending', 'Clean', 'Infected', 'Failed', 'Quarantined'];
/** The two keys `setTransporterTollClass` accepts. */
const TOLL_CLASS_TARGETS = ['transporterType', 'transporter'];

/**
 * DERIVED from the real map, never re-typed: a hand-copied list silently stops covering a code the
 * moment one is added. An unmapped code falls back to raw server text.
 */
const TRIP_ERROR_KEYS = Object.values(ERROR_CODE_I18N);

/**
 * Mirrors TrackHub.TripManagement Domain/Constants/TripConstants.cs → TripErrorCodes, so a code the
 * backend adds and the portal forgets fails loudly.
 */
const BACKEND_TRIP_ERROR_CODES = [
  'TRIP_NOT_ACTIVE',
  'TRIP_ALREADY_TERMINAL',
  'TRIP_INVALID_TRANSITION',
  'STOP_ALREADY_DEPARTED',
  'STOP_NOT_ARRIVED',
  'STOP_ALREADY_SKIPPED',
  'TRIP_STOPS_NOT_COMPLETE',
  'POD_DOCUMENT_NOT_CLEAN',
  'TRIP_DUPLICATE_CODE',
  'TRIP_DUPLICATE_EXTERNAL_REFERENCE',
  'TRIP_HAS_HISTORY',
  'TRIP_STAFF_NOT_ASSIGNABLE',
  'TRIP_TRANSPORTER_BUSY',
  'TRIP_ARMED',
  'TRIP_START_EVIDENCE_REQUIRED',
  'ROUTING_NOT_CONFIGURED',
  'ROUTING_UNAVAILABLE',
  'ROUTING_INVALID_GEOMETRY',
  'STOP_ORDER_UNAVAILABLE',
  'TOLL_OVERLAPPING_TARIFF',
  'TOLL_DUPLICATE_STATION',
  'TOLL_DUPLICATE_VEHICLE_CLASS',
  'UNKNOWN_VEHICLE_CLASS',
  'TRIP_SHARE_REVOKED',
];

/** Reports owned by the reporting workstream: verified, not duplicated. */
const TRIP_REPORT_CODES = [
  'tripSummary',
  'tripDetail',
  'tripOnTimePerformance',
  'tripStopDwell',
  'tripTollCost',
  'tripPodExport',
];

const DYNAMIC_KEYS = [
  ...SCREEN_KEYS,
  ...TRIP_ERROR_KEYS,
  ...TRIP_STATUSES.map((status) => `trips.statuses.${status}`),
  ...TRIP_FORM_TYPES.map((type) => `trips.type.${type}`),
  ...STOP_STATUSES.map((status) => `tripStops.statuses.${status}`),
  ...ETA_SOURCES.map((source) => `tripStops.etaSources.${source}`),
  ...TOLL_STATUSES.map((status) => `tolls.statuses.${status}`),
  ...POD_KINDS.map((kind) => `pod.kinds.${kind}`),
  ...DELIVERY_STATUSES.map((status) => `trips.deliveries.statuses.${status}`),
  ...SCAN_STATUSES.map((status) => `pod.scanStatuses.${status}`),
  ...TOLL_CLASS_TARGETS.map((target) => `tolls.transporterClass.targets.${target}`),
  ...TRIP_REPORT_CODES.flatMap((code) => [
    `reportList.${code}`,
    `reportDescriptions.${code}`,
  ]),
  // The status page probes TripManagement as a service tile.
  'platformStatus.services.tripManagement.name',
  'platformStatus.services.tripManagement.description',
  // Share field flags are rendered from the flag name.
  'tripShare.includeStaffName',
  'tripShare.includeVehicle',
  'tripShare.includeLivePosition',
  'tripShare.includeStopDetail',
  'tripShare.includePodSummary',
  // Route geometry is flag-gated and defaults to false — it must be labelled.
  'tripShare.includeRoute',
];

describe.each([
  ['en', en],
  ['es', es],
])('trip management translations (%s)', (_, bundle) => {
  test('every dynamically-built trip key resolves to a string', () => {
    const missing = DYNAMIC_KEYS.filter((key) => typeof resolveKey(bundle, key) !== 'string');
    expect(missing).toEqual([]);
  });
});

describe('en/es key parity', () => {
  const bundles = { en, es } as unknown as Record<string, Record<string, Record<string, unknown>>>;

  test.each(TRIP_NAMESPACES)('the %s namespace keeps exact parity', (namespace) => {
    expect(flatten(bundles.es[namespace] ?? {}).sort()).toEqual(
      flatten(bundles.en[namespace] ?? {}).sort()
    );
  });

  test('the trip error codes keep exact parity', () => {
    const missing = TRIP_ERROR_KEYS.filter(
      (key) => typeof resolveKey(bundles.es, key) !== typeof resolveKey(bundles.en, key)
    );
    expect(missing).toEqual([]);
  });
});

describe('backend error-code coverage', () => {
  test('every TripManagement rejection code is mapped to an i18n key', () => {
    const unmapped = BACKEND_TRIP_ERROR_CODES.filter((code) => !(code in ERROR_CODE_I18N));
    expect(unmapped).toEqual([]);
  });

  test.each([
    ['en', en],
    ['es', es],
  ])('every mapped key resolves to a string in %s', (_, bundle) => {
    const missing = Object.entries(ERROR_CODE_I18N)
      .filter(([, key]) => typeof resolveKey(bundle, key) !== 'string')
      .map(([code, key]) => `${code} -> ${key}`);
    expect(missing).toEqual([]);
  });
});
