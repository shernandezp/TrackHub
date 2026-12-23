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

import { formatDecimal, formatMoney } from 'utils/money';
import { setAccountRegion } from 'utils/region';

const plain = (text: string) => text.replace(/\s/g, ' ');

describe('formatMoney', () => {
  afterEach(() => setAccountRegion(null));

  it('writes the account currency the way the country does: symbol, no code, no cents', () => {
    expect(plain(formatMoney(25483750.4, 'COP', 'es'))).toBe('$ 25.483.750');
    expect(plain(formatMoney(25483750.4, null, 'es'))).toBe('$ 25.483.750');
  });

  it('keeps the code on a currency that is not the account one', () => {
    expect(plain(formatMoney(1234.5, 'USD', 'es'))).toBe('USD 1.234,50');
  });

  it('follows the account region, not a fixed country', () => {
    setAccountRegion({ countryCode: 'MX', currencyCode: 'MXN', volumeUnit: 'Liters' });

    expect(plain(formatMoney(1234.5, 'MXN', 'es'))).toBe('$1,234.50');
    expect(plain(formatMoney(1000, 'COP', 'es'))).toBe('COP 1,000');
  });

  it('shows a missing amount as a dash, never as zero', () => {
    expect(formatMoney(null, 'COP', 'es')).toBe('—');
    expect(formatMoney(undefined, 'COP', 'es')).toBe('—');
  });

  it('survives a malformed currency code', () => {
    expect(plain(formatMoney(10, 'pesos', 'en'))).toBe('10 pesos');
  });
});

describe('formatDecimal', () => {
  it('uses the locale separators with fixed decimals', () => {
    expect(formatDecimal(10, 2, 'es')).toBe('10,00');
    expect(formatDecimal(1234.5, 1, 'en')).toBe('1,234.5');
  });

  it('shows a missing value as a dash', () => {
    expect(formatDecimal(null, 2, 'es')).toBe('—');
  });
});
