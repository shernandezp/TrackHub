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

import i18next from 'i18next';
import { accountRegion, numberLocale } from 'utils/region';

const currentLocale = (): string => i18next.resolvedLanguage ?? i18next.language ?? 'en';

/** Currencies people write without cents, whatever their ISO minor unit says. */
const WHOLE_UNIT_CURRENCIES = new Set(['COP', 'CLP', 'PYG']);

/**
 * The account's own currency reads the way people write it there ($ 1.250.000); any other currency
 * keeps its code so two amounts are never mistaken for the same money. A missing amount is an em
 * dash, never zero: undecided or unpriced is not "costs nothing".
 */
export function formatMoney(
  amount: number | null | undefined,
  currency?: string | null,
  locale: string = currentLocale()
): string {
  if (amount == null) return '—';

  const region = accountRegion();
  const code = (currency || region.currencyCode).toUpperCase();
  const digits = WHOLE_UNIT_CURRENCIES.has(code) ? { minimumFractionDigits: 0, maximumFractionDigits: 0 } : {};

  try {
    return new Intl.NumberFormat(numberLocale(locale), {
      style: 'currency',
      currency: code,
      currencyDisplay: code === region.currencyCode ? 'narrowSymbol' : 'code',
      ...digits,
    }).format(amount);
  } catch {
    return `${amount.toLocaleString(locale)} ${currency ?? ''}`.trim();
  }
}

export function formatDecimal(
  value: number | null | undefined,
  digits = 2,
  locale: string = currentLocale()
): string {
  return value == null
    ? '—'
    : value.toLocaleString(numberLocale(locale), { minimumFractionDigits: digits, maximumFractionDigits: digits });
}
