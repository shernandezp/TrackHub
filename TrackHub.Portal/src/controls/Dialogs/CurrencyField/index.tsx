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

import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import CustomSelect from 'controls/Dialogs/CustomSelect';
import type { FormChangeHandler } from 'controls/Dialogs/useForm';

// ISO 4217 codes of the markets served, the most used first.
export const CURRENCIES = ['COP', 'USD', 'MXN', 'PEN', 'CLP', 'ARS', 'BRL', 'BOB', 'UYU', 'PYG', 'GTQ', 'CRC', 'DOP', 'PAB', 'EUR'];

export interface CurrencyFieldProps {
  id: string;
  name?: string;
  label?: ReactNode;
  value?: string | null;
  onChange: FormChangeHandler;
  required?: boolean;
  disabled?: boolean;
  /** Lets the field be left without a currency. */
  optional?: boolean;
  errorMsg?: string;
}

function CurrencyField({ id, name = 'currency', label, value, onChange, required, disabled, optional, errorMsg }: CurrencyFieldProps) {
  const { i18n } = useTranslation();
  const current = (value ?? '').toUpperCase();
  const codes = current && !CURRENCIES.includes(current) ? [current, ...CURRENCIES] : CURRENCIES;
  const names = new Intl.DisplayNames(i18n.language, { type: 'currency', fallback: 'none' });
  const nameOf = (code: string) => {
    try {
      return names.of(code);
    } catch {
      return undefined;
    }
  };

  return (
    <CustomSelect
      list={codes.map((code) => ({ value: code, label: [code, nameOf(code)].filter(Boolean).join(' · ') }))}
      handleChange={onChange}
      name={name}
      id={id}
      label={label}
      value={current}
      numericValue={false}
      required={required}
      disabled={disabled}
      allowEmpty={optional}
      placeholder={optional ? '—' : undefined}
      errorMsg={errorMsg}
    />
  );
}

export default CurrencyField;
