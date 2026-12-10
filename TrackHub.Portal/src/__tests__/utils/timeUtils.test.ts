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

import { formatISODuration, formatTime } from 'utils/timeUtils';

describe('formatISODuration', () => {
  test('formats hours, minutes, and seconds', () => {
    expect(formatISODuration('PT2H30M15S')).toBe('2 hr 30 min 15 s');
  });

  test('formats hours and seconds', () => {
    expect(formatISODuration('PT2H15S')).toBe('2 hr 15 s');
  });

  test('returns empty string for invalid format', () => {
    expect(formatISODuration('invalid')).toBe('');
  });

  test('formats a multi-day duration the way Router serialises a TimeSpan', () => {
    expect(formatISODuration('P1DT2H5M')).toBe('1 d 2 hr 5 min');
  });

  test('rounds fractional seconds', () => {
    expect(formatISODuration('PT5M3.25S')).toBe('5 min 3 s');
  });

  test('handles PT0H0M0S edge case', () => {
    // PT with no values - the regex won't match any groups with digits
    expect(formatISODuration('PT')).toBe('');
  });
});

describe('formatTime', () => {
  test('formats time with padded components', () => {
    const result = formatTime(new Date(2025, 0, 1, 9, 5, 3));
    expect(result).toBe('09:05:03');
  });
});
