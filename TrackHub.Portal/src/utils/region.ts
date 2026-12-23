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

export type VolumeUnit = 'Liters' | 'Gallons';

export interface AccountRegion {
  countryCode: string;
  currencyCode: string;
  volumeUnit: VolumeUnit;
}

/** What a new account starts with. */
export const DEFAULT_REGION: AccountRegion = { countryCode: 'CO', currencyCode: 'COP', volumeUnit: 'Gallons' };

/** Until the account's region is read, volumes show in litres, the unit they are stored in, so a figure is never wrong. */
export const UNREAD_REGION: AccountRegion = { ...DEFAULT_REGION, volumeUnit: 'Liters' };

export const VOLUME_UNITS: readonly VolumeUnit[] = ['Liters', 'Gallons'];

interface CountryDefaults {
  currencyCode: string;
  volumeUnit: VolumeUnit;
  timeZoneId: string;
}

/** What picking a country pre-fills; every value stays editable on the account. */
export const COUNTRY_DEFAULTS: Record<string, CountryDefaults> = {
  CO: { currencyCode: 'COP', volumeUnit: 'Gallons', timeZoneId: 'America/Bogota' },
  MX: { currencyCode: 'MXN', volumeUnit: 'Liters', timeZoneId: 'America/Mexico_City' },
  PE: { currencyCode: 'PEN', volumeUnit: 'Gallons', timeZoneId: 'America/Lima' },
  EC: { currencyCode: 'USD', volumeUnit: 'Gallons', timeZoneId: 'America/Guayaquil' },
  CL: { currencyCode: 'CLP', volumeUnit: 'Liters', timeZoneId: 'America/Santiago' },
  AR: { currencyCode: 'ARS', volumeUnit: 'Liters', timeZoneId: 'America/Argentina/Buenos_Aires' },
  BR: { currencyCode: 'BRL', volumeUnit: 'Liters', timeZoneId: 'America/Sao_Paulo' },
  BO: { currencyCode: 'BOB', volumeUnit: 'Liters', timeZoneId: 'America/La_Paz' },
  UY: { currencyCode: 'UYU', volumeUnit: 'Liters', timeZoneId: 'America/Montevideo' },
  PY: { currencyCode: 'PYG', volumeUnit: 'Liters', timeZoneId: 'America/Asuncion' },
  PA: { currencyCode: 'USD', volumeUnit: 'Liters', timeZoneId: 'America/Panama' },
  CR: { currencyCode: 'CRC', volumeUnit: 'Liters', timeZoneId: 'America/Costa_Rica' },
  GT: { currencyCode: 'GTQ', volumeUnit: 'Gallons', timeZoneId: 'America/Guatemala' },
  DO: { currencyCode: 'DOP', volumeUnit: 'Gallons', timeZoneId: 'America/Santo_Domingo' },
  US: { currencyCode: 'USD', volumeUnit: 'Gallons', timeZoneId: 'America/New_York' },
};

let current: AccountRegion = UNREAD_REGION;

/** Formatters that run outside React read the signed-in account's region from here; the shell sets it at sign-in. */
export const setAccountRegion = (region: AccountRegion | null | undefined): void => {
  current = region ?? UNREAD_REGION;
};

export const accountRegion = (): AccountRegion => current;

export const toRegion = (
  region: { countryCode: string; currencyCode: string; volumeUnit: string } | null | undefined
): AccountRegion =>
  region
    ? {
        countryCode: region.countryCode,
        currencyCode: region.currencyCode,
        volumeUnit: region.volumeUnit === 'Gallons' ? 'Gallons' : 'Liters',
      }
    : UNREAD_REGION;

/** The region a form holds as flat fields; a blank field reads as the default. */
export const regionOf = (values: { countryCode?: string | null; currencyCode?: string | null; volumeUnit?: string | null }): AccountRegion =>
  toRegion({
    countryCode: values.countryCode || DEFAULT_REGION.countryCode,
    currencyCode: values.currencyCode || DEFAULT_REGION.currencyCode,
    volumeUnit: values.volumeUnit || DEFAULT_REGION.volumeUnit,
  });

/** Numbers follow the account country's conventions (grouping, decimal mark), in the user's language. */
export const numberLocale = (language: string): string => `${language.split('-')[0]}-${current.countryCode}`;
