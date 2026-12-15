/**
* Copyright (c) 2025 Sergio Hernandez. All rights reserved.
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

import type { Position } from 'api/router/router';

export type UnitStatus = 'moving' | 'stopped' | 'offline';

/** Undefined when there is no connectivity answer for the unit. */
export type IsOnline = (transporterId: string) => boolean | undefined;

/** Every field is a pure narrowing; group/operator narrowing is applied server-side by devicePositionsByUser. */
export interface PositionFilterOptions {
  transporterType?: string;
  status?: string;
  searchText?: string;
  isOnline?: IsOnline;
}

export function countOnlineDevices(positions: Position[], isOnline: IsOnline): number {
    return positions.filter(device => isOnline(device.transporterId) === true).length;
  }

  export function countDevicesInMovement(positions: Position[], isOnline: IsOnline): number {
    return positions.filter(device => getUnitStatus(device, isOnline(device.transporterId)) === 'moving').length;
  }

  export function getPercentage(count: number, total: number): string {
    const percentage = total && total > 0 ? (count / total) * 100 : 0;
    return percentage.toFixed(2);
  }

  /** `online` comes from the unit type's online window; without an answer the unit is not called offline. */
  export function getUnitStatus(device: Position, online: boolean | undefined): UnitStatus {
    if (online === false) {
      return 'offline';
    }
    if ((device.speed || 0) > 0 || device.attributes?.ignition === true) {
      return 'moving';
    }
    return 'stopped';
  }

  /** Filters never widen the set the user was authorized to receive. */
  export function filterPositions(
    positions: Position[],
    { transporterType, status, searchText, isOnline }: PositionFilterOptions = {}
  ): Position[] {
    let filtered = positions || [];
    if (transporterType && transporterType !== 'all') {
      filtered = filtered.filter(position => position.transporterType === transporterType);
    }
    if (status && status !== 'all') {
      filtered = filtered.filter(position => getUnitStatus(position, isOnline?.(position.transporterId)) === status);
    }
    if (searchText) {
      const search = searchText.toLowerCase();
      filtered = filtered.filter(position => position.deviceName?.toLowerCase().includes(search));
    }
    return filtered;
  }
