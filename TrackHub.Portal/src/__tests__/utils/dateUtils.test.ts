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

import i18next from 'i18next';
import {
  formatDate, formatDateOnly, formatDateTime, formatDateTimeToMinute, formatShortDateTime, formatTimeWindow, toISOStringWithTimezone, formatDurationString,
} from 'utils/dateUtils';

describe('formatDate', () => {
  test('pads single-digit month and day', () => {
    const result = formatDate(new Date(2025, 2, 5));
    expect(result).toBe('03/05/2025');
  });

  test('returns empty string for invalid date string', () => {
    expect(formatDate('not-a-date')).toBe('');
  });

  test('returns empty string for null', () => {
    expect(formatDate(null)).toBe('');
  });

  test('handles epoch timestamp', () => {
    // Epoch 0 may render as 12/31/1969 or 01/01/1970 depending on timezone
    const result = formatDate(0);
    expect(result).toMatch(/^\d{2}\/\d{2}\/\d{4}$/);
  });
});

describe('formatShortDateTime', () => {
  test('drops the year and keeps the time', () => {
    expect(formatShortDateTime(new Date(2025, 8, 16, 19, 55, 0))).toBe('09/16 19:55:00');
  });

  test('returns empty for an invalid value', () => {
    expect(formatShortDateTime('not a date')).toBe('');
  });
});

describe('formatDateTimeToMinute', () => {
  test('drops the seconds', () => {
    expect(formatDateTimeToMinute(new Date(2025, 8, 16, 19, 55, 30))).toBe('09/16/2025 19:55');
  });
});

describe('formatTimeWindow', () => {
  test('does not repeat the date when both ends fall on the same day', () => {
    expect(formatTimeWindow(new Date(2025, 8, 16, 7, 30), new Date(2025, 8, 16, 8, 30))).toBe('09/16/2025 07:30 – 08:30');
  });

  test('keeps both dates across days', () => {
    expect(formatTimeWindow(new Date(2025, 8, 16, 7, 0), new Date(2025, 8, 20, 18, 0))).toBe('09/16/2025 07:00 – 09/20/2025 18:00');
  });

  test('shows the one end it has', () => {
    expect(formatTimeWindow(new Date(2025, 8, 16, 7, 0), null)).toBe('09/16/2025 07:00');
    expect(formatTimeWindow(null, null)).toBe('');
  });
});

describe('formatDateTime', () => {
  test('formats date and time correctly', () => {
    const result = formatDateTime(new Date(2025, 0, 15, 14, 30, 45));
    expect(result).toBe('01/15/2025 14:30:45');
  });

  test('pads single-digit hours, minutes, seconds', () => {
    const result = formatDateTime(new Date(2025, 0, 1, 3, 5, 7));
    expect(result).toBe('01/01/2025 03:05:07');
  });

  test('returns empty string for invalid date', () => {
    expect(formatDateTime('garbage')).toBe('');
  });

  test('returns empty string for null', () => {
    expect(formatDateTime(null)).toBe('');
  });
});

describe('outside English', () => {
  beforeAll(() => i18next.init({ lng: 'es', resources: { es: { translation: {} } } }));
  afterAll(() => i18next.changeLanguage('en'));

  test('dates are day-first', () => {
    const date = new Date(2025, 8, 16, 19, 55, 0);
    expect(formatDate(date)).toBe('16/09/2025');
    expect(formatDateTime(date)).toBe('16/09/2025 19:55:00');
    expect(formatShortDateTime(date)).toBe('16/09 19:55:00');
    expect(formatDateOnly('2025-09-16')).toBe('16/09/2025');
  });
});

describe('toISOStringWithTimezone', () => {
  test('produces ISO format with timezone offset', () => {
    const date = new Date(2025, 5, 15, 10, 30, 45);
    const result = toISOStringWithTimezone(date);
    expect(result).toMatch(/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}[+-]\d{2}:\d{2}$/);
  });

  test('includes correct time components', () => {
    const date = new Date(2025, 5, 15, 14, 30, 45);
    const result = toISOStringWithTimezone(date);
    expect(result).toContain('T14:30:45');
  });
});

describe('formatDurationString', () => {
  test('formats hours and minutes', () => {
    expect(formatDurationString(5580)).toBe('1h 33m');
  });

  test('formats zero seconds', () => {
    expect(formatDurationString(0)).toBe('0h 0m');
  });

  test('formats null', () => {
    expect(formatDurationString(null)).toBe('0h 0m');
  });

  test('formats negative seconds', () => {
    expect(formatDurationString(-100)).toBe('0h 0m');
  });

  test('formats seconds less than a minute', () => {
    expect(formatDurationString(45)).toBe('0h 0m');
  });

  test('formats exactly one minute', () => {
    expect(formatDurationString(60)).toBe('0h 1m');
  });

  test('formats large duration', () => {
    expect(formatDurationString(86400)).toBe('24h 0m');
  });
});
