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

import { countDevicesInMovement, filterPositions, getUnitStatus } from 'layouts/dashboard/utils/dashboard';
import type { Position } from 'api/router/router';

const isOnline = (transporterId: string) => transporterId !== 't-3' && transporterId !== 't-4';

// Minimal Position fixtures — only the fields filterPositions actually reads
// (id, deviceName, transporterType, speed) are populated; t-3 and t-4 are offline.
const positions = [
  { transporterId: 't-1', deviceName: 'ABC-123', transporterType: 'Truck', speed: 10, deviceDateTime: new Date().toISOString() },
  { transporterId: 't-2', deviceName: 'XYZ-789', transporterType: 'Van', speed: 0, deviceDateTime: new Date().toISOString() },
  { transporterId: 't-3', deviceName: 'JKL-456', transporterType: 'Truck', speed: 0, deviceDateTime: '2001-01-01T00:00:00Z' },
] as unknown as Position[];

describe('filterPositions defaults (live map regression)', () => {
  // Regression: default filter state must mean "no narrowing" — an
  // over-eager default would blank the live map after a refresh cycle.
  test('default Transporters filter state keeps every position', () => {
    const defaults = { transporterType: 'all', groupId: 'all', operatorId: 'all', status: 'all' };
    expect(filterPositions(positions, defaults)).toHaveLength(positions.length);
  });

  test('no options at all keeps every position', () => {
    expect(filterPositions(positions)).toHaveLength(positions.length);
    expect(filterPositions(positions, {})).toHaveLength(positions.length);
  });

  test('narrowing still works when explicitly requested', () => {
    expect(filterPositions(positions, { transporterType: 'Truck' })).toHaveLength(2);
    expect(filterPositions(positions, { searchText: 'abc' })).toHaveLength(1);
    expect(filterPositions(positions, { status: 'offline', isOnline })).toHaveLength(1);
  });
});

describe('countDevicesInMovement', () => {
  test('an offline unit with speed is offline, not moving', () => {
    const stale = [
      ...positions,
      { transporterId: 't-4', deviceName: 'OLD-001', transporterType: 'Truck', speed: 80, deviceDateTime: '2001-01-01T00:00:00Z' },
    ] as unknown as Position[];
    expect(countDevicesInMovement(stale, isOnline)).toBe(1);
  });
});

describe('getUnitStatus without a connectivity answer', () => {
  test('keeps moving or stopped instead of calling the unit offline', () => {
    expect(getUnitStatus(positions[0], undefined)).toBe('moving');
    expect(getUnitStatus(positions[1], undefined)).toBe('stopped');
    expect(filterPositions(positions, { status: 'offline', isOnline: () => undefined })).toHaveLength(0);
  });
});
