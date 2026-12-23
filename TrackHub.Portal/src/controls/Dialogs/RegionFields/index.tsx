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

import { useTranslation } from 'react-i18next';
import ArgonTypography from 'components/ArgonTypography';
import CustomSelect from 'controls/Dialogs/CustomSelect';
import CurrencyField from 'controls/Dialogs/CurrencyField';
import type { FormChangeHandler } from 'controls/Dialogs/useForm';
import { COUNTRY_DEFAULTS, DEFAULT_REGION, VOLUME_UNITS } from 'utils/region';

export interface RegionFormValues {
  countryCode?: string | null;
  currencyCode?: string | null;
  volumeUnit?: string | null;
}

interface RegionFieldsProps {
  values: RegionFormValues;
  handleChange: FormChangeHandler;
}

/** Country, currency and fuel unit of an account. Picking a country fills the other two and the time zone. */
function RegionFields({ values, handleChange }: RegionFieldsProps) {
  const { t, i18n } = useTranslation();
  const countryCode = values.countryCode || DEFAULT_REGION.countryCode;
  const countryNames = new Intl.DisplayNames(i18n.language, { type: 'region' });
  const codes = COUNTRY_DEFAULTS[countryCode] ? Object.keys(COUNTRY_DEFAULTS) : [countryCode, ...Object.keys(COUNTRY_DEFAULTS)];
  const countries = codes
    .map((code) => ({ value: code, label: countryNames.of(code) ?? code }))
    .sort((a, b) => a.label.localeCompare(b.label, i18n.language));

  const handleCountry: FormChangeHandler = (event) => {
    handleChange(event);
    const defaults = COUNTRY_DEFAULTS[String(event.target.value)];
    if (!defaults) return;
    handleChange({ target: { name: 'currencyCode', value: defaults.currencyCode } });
    handleChange({ target: { name: 'volumeUnit', value: defaults.volumeUnit } });
    handleChange({ target: { name: 'timeZoneId', value: defaults.timeZoneId } });
  };

  return (
    <>
      <CustomSelect
        list={countries}
        handleChange={handleCountry}
        name="countryCode"
        id="countryCode"
        label={t('account.country')}
        value={countryCode}
        numericValue={false}
        required
      />
      <CurrencyField
        id="currencyCode"
        name="currencyCode"
        label={t('account.currency')}
        value={values.currencyCode || DEFAULT_REGION.currencyCode}
        onChange={handleChange}
        required
      />
      <CustomSelect
        list={VOLUME_UNITS.map((unit) => ({ value: unit, label: t(`account.volumeUnits.${unit}`) }))}
        handleChange={handleChange}
        name="volumeUnit"
        id="volumeUnit"
        label={t('account.volumeUnit')}
        value={values.volumeUnit || DEFAULT_REGION.volumeUnit}
        numericValue={false}
        required
      />
      <ArgonTypography variant="caption" color="secondary">
        {t('account.regionHint')}
      </ArgonTypography>
    </>
  );
}

export default RegionFields;
