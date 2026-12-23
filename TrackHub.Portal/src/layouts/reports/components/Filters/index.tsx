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

import { useEffect, useState } from "react";
import Card from "@mui/material/Card";
import Icon from "@mui/material/Icon";
import ArgonButton from "components/ArgonButton";
import ArgonBox from "components/ArgonBox";
import CustomSelect from 'controls/Dialogs/CustomSelect';
import CustomTextField from 'controls/Dialogs/CustomTextField';
import SearchSelect from 'edition/SearchSelect';
import type { SearchOption } from 'edition/SearchSelect';
import { unitOptionLabel } from 'controls/UnitOnlineDot';
import useFiltersData, { SEARCH_PICKER_SOURCES, isSearchPickerSource } from "layouts/reports/data/filtersData";
import type { ReportFilterDefinition } from "layouts/reports/data/filtersData";
import useForm from 'controls/Dialogs/useForm';
import type { ReportFilterValues } from "api/reporting/reports";
import { formatDateTimeOffSet, formatJSONValue } from 'utils/dataUtils';
import { useTranslation } from 'react-i18next';

export type ReportAction = 'preview' | 'xlsx' | 'pdf';

type FormValues = Record<string, string>;

interface ReportFiltersProps {
  selectedReport?: string;
  filtersJson?: string | null;
  supportsPdf?: boolean;
  running?: boolean;
  onRun: (values: ReportFilterValues, action: ReportAction) => void | Promise<void>;
}

interface LastFilters {
  values: Record<string, string>;
  labels: Record<string, string>;
}

const lastFiltersKey = (code: string) => `trackhub.reportFilters.${code}`;

function readLastFilters(code: string | undefined): LastFilters | null {
  if (!code) return null;
  try {
    const stored = JSON.parse(window.localStorage.getItem(lastFiltersKey(code)) ?? 'null') as LastFilters | null;
    return stored && typeof stored.values === 'object' ? { values: stored.values, labels: stored.labels ?? {} } : null;
  } catch {
    return null;
  }
}

function rememberLastFilters(code: string | undefined, filters: LastFilters): void {
  if (code) window.localStorage.setItem(lastFiltersKey(code), JSON.stringify(filters));
}

function toWireValue(definition: ReportFilterDefinition, raw: string | undefined): string | null {
  if (definition.type === 'datetime') return formatDateTimeOffSet(raw || null);
  return formatJSONValue(raw?.trim() || null);
}

/** An optional picker's empty option is a selectable "All" ("no filter" server-side); a required one has none. */
function ReportFilters({ selectedReport, filtersJson, supportsPdf = false, running = false, onRun }: ReportFiltersProps) {
  const [values, handleChange, setValues, setErrors, validate, errors] =
    useForm<FormValues>({});

  const { t } = useTranslation();
  const { definitions, optionsBySource } = useFiltersData(filtersJson);
  const [searchLabels, setSearchLabels] = useState<Record<string, string>>({});

  useEffect(() => {
    // A report opens with what this user last ran it with.
    const remembered = readLastFilters(selectedReport);
    setValues({ ...remembered?.values });
    setErrors({});
    setSearchLabels(remembered?.labels ?? {});
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [selectedReport]);

  async function run(action: ReportAction) {
    if (validate(definitions.filter((definition) => definition.required).map((definition) => definition.name))) {
      const wireValues: ReportFilterValues = {};
      for (const definition of definitions) {
        wireValues[definition.name] = toWireValue(definition, values[definition.name]);
      }
      // Dates are left out, since the next run is rarely the same period.
      const kept = definitions.filter((definition) => definition.type !== 'datetime').map((definition) => definition.name);
      rememberLastFilters(selectedReport, {
        values: Object.fromEntries(kept.filter((name) => values[name]).map((name) => [name, values[name]])),
        labels: Object.fromEntries(kept.filter((name) => searchLabels[name]).map((name) => [name, searchLabels[name]])),
      });
      await onRun(wireValues, action);
    }
  }

  const label = (definition: ReportFilterDefinition) =>
    t(definition.labelKey as 'reports.from', { defaultValue: definition.name });

  const selectSearchOption = (name: string, option: SearchOption | null) => {
    setValues((current) => ({ ...current, [name]: option?.value ?? '' }));
    setSearchLabels((current) => ({ ...current, [name]: option?.label ?? '' }));
  };

  return (
    <Card data-testid="card-report-filters">
      <ArgonBox pt={1.5} pb={2} px={2} lineHeight={1.25}>
        {definitions.map((definition) => (
          <ArgonBox display="flex" py={1} mb={0.25} key={definition.name}>
            {definition.source && isSearchPickerSource(definition.source) ? (
              <ArgonBox width="100%">
                <SearchSelect
                  id={definition.name}
                  label={label(definition)}
                  value={values[definition.name] || null}
                  valueLabel={searchLabels[definition.name]}
                  onChange={(option) => selectSearchOption(definition.name, option)}
                  useOptions={SEARCH_PICKER_SOURCES[definition.source]}
                  renderOptionLabel={definition.source === 'transporters' ? unitOptionLabel : undefined}
                  placeholder={definition.required ? undefined : t('reports.all')}
                  errorMsg={errors[definition.name]}
                />
              </ArgonBox>
            ) : definition.source ? (
              <CustomSelect
                list={optionsBySource[definition.source]}
                handleChange={handleChange}
                name={definition.name}
                id={definition.name}
                label={label(definition)}
                value={values[definition.name] || ''}
                numericValue={false}
                allowEmpty={!definition.required}
                placeholder={definition.required ? undefined : t('reports.all')}
                required={definition.required}
                errorMsg={errors[definition.name]}
              />
            ) : (
              <CustomTextField
                name={definition.name}
                id={definition.name}
                label={label(definition)}
                type={
                  definition.type === 'datetime'
                    ? 'datetime-local'
                    : definition.type === 'number'
                      ? 'number'
                      : 'text'
                }
                fullWidth
                required={definition.required}
                value={values[definition.name] || ''}
                errorMsg={errors[definition.name]}
                onChange={handleChange} />
            )}
          </ArgonBox>
        ))}

        <ArgonBox display="flex" gap={1} mt={2} flexWrap="wrap">
          <ArgonButton
            variant="gradient"
            onClick={() => run('preview')}
            disabled={running}
            color="info">
            <Icon sx={{ fontWeight: "bold" }}>visibility</Icon>
            &nbsp;{t('reports.preview')}
          </ArgonButton>
          <ArgonButton
            variant="gradient"
            onClick={() => run('xlsx')}
            disabled={running}
            color="success">
            <Icon sx={{ fontWeight: "bold" }}>download</Icon>
            &nbsp;{t('reports.exportExcel')}
          </ArgonButton>
          {supportsPdf && (
            <ArgonButton
              variant="gradient"
              onClick={() => run('pdf')}
              disabled={running}
              color="error">
              <Icon sx={{ fontWeight: "bold" }}>picture_as_pdf</Icon>
              &nbsp;{t('reports.exportPdf')}
            </ArgonButton>)}
        </ArgonBox>
      </ArgonBox>
    </Card>
  );
};

export default ReportFilters;
