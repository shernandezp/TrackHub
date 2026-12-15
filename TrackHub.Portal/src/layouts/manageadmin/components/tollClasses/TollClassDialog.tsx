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

import { useMemo } from 'react';
import type { Dispatch, SetStateAction } from 'react';
import { useTranslation } from 'react-i18next';
import Grid from '@mui/material/Grid';
import ArgonBox from 'components/ArgonBox';
import ArgonTypography from 'components/ArgonTypography';
import FormDialog from 'controls/Dialogs/FormDialog';
import CustomSelect from 'controls/Dialogs/CustomSelect';
import type { FormChangeHandler } from 'controls/Dialogs/useForm';
import SearchSelect from 'edition/SearchSelect';
import type { SearchOption } from 'edition/SearchSelect';
import { useAccountTransporterOptions } from 'edition/pickerOptions';
import { unitOptionLabel } from 'controls/UnitOnlineDot';
import type { TollVehicleClass } from 'api/tripManagement/trips';
import type { TransporterTypeItem } from 'api/manager/transporterTypes';
import { cleanString } from 'utils/stringUtils';
import { TOLL_CLASS_TARGETS } from 'layouts/manageadmin/components/tollClasses/tollClassForm';
import type { TollClassFormValues } from 'layouts/manageadmin/components/tollClasses/tollClassForm';

interface TollClassDialogProps {
  open: boolean;
  setOpen: Dispatch<SetStateAction<boolean>>;
  handleSubmit: () => void | Promise<void>;
  values: TollClassFormValues;
  handleChange: FormChangeHandler;
  errors: Record<string, string>;
  transporterTypes: TransporterTypeItem[];
  transporter: SearchOption | null;
  onTransporterChange: (option: SearchOption | null) => void;
  vehicleClasses: TollVehicleClass[];
  saving: boolean;
}

/**
 * Account-scoped transporter → toll-class mapping, tenant data under `Resources.Trips`/`Edit` (not
 * the SuperAdministrator toll catalog). Without a mapping `CreateTripCommand` has nothing to default
 * `Trip.TollVehicleClass` from, so toll estimation silently never engages.
 */
function TollClassDialog({
  open,
  setOpen,
  handleSubmit,
  values,
  handleChange,
  errors,
  transporterTypes,
  transporter,
  onTransporterChange,
  vehicleClasses,
  saving,
}: TollClassDialogProps) {
  const { t } = useTranslation();

  const typeOptions = useMemo(
    () =>
      transporterTypes.map((type) => ({
        value: type.transporterTypeId,
        label: t(`transporterTypes.${cleanString(type.type)}` as 'transporterTypes.car', { defaultValue: type.type }),
      })),
    [transporterTypes, t]
  );

  const classOptions = useMemo(
    () =>
      vehicleClasses
        .filter((vehicleClass) => vehicleClass.active)
        .map((vehicleClass) => ({
          value: vehicleClass.code,
          label: `${vehicleClass.code} · ${vehicleClass.name}`,
        })),
    [vehicleClasses]
  );

  const targetOptions = TOLL_CLASS_TARGETS.map((value) => ({
    value,
    label: t(`tolls.transporterClass.targets.${value}` as 'tolls.transporterClass.targets.transporterType'),
  }));

  const target = values.target ?? 'transporterType';

  return (
    <FormDialog
      title={t('tolls.transporterClass.title')}
      handleSave={handleSubmit}
      open={open}
      setOpen={setOpen}
      maxWidth="sm"
    >
      <form>
        <ArgonBox mb={1}>
          <ArgonTypography variant="caption" color="secondary" display="block">
            {t('tolls.transporterClass.description')}
          </ArgonTypography>
        </ArgonBox>
        {classOptions.length === 0 ? (
          <ArgonTypography variant="caption" color="warning" fontWeight="medium" display="block">
            {t('tolls.transporterClass.noClasses')}
          </ArgonTypography>
        ) : (
          <Grid container spacing={2}>
            <Grid size={{ xs: 12 }}>
              <CustomSelect
                list={targetOptions}
                handleChange={handleChange}
                name="target"
                id="target"
                label={t('tolls.transporterClass.target')}
                value={target}
                numericValue={false}
                required
                errorMsg={errors.target}
              />
            </Grid>
            {target === 'transporterType' ? (
              <Grid size={{ xs: 12 }}>
                <CustomSelect
                  list={typeOptions}
                  handleChange={handleChange}
                  name="transporterTypeId"
                  id="transporterTypeId"
                  label={t('tolls.transporterClass.transporterType')}
                  value={values.transporterTypeId ?? 0}
                  required
                  errorMsg={errors.transporterTypeId}
                />
              </Grid>
            ) : (
              <Grid size={{ xs: 12 }}>
                <SearchSelect
                  id="transporterId"
                  label={t('tolls.transporterClass.transporter')}
                  value={transporter?.value ?? null}
                  valueLabel={transporter?.label}
                  onChange={onTransporterChange}
                  useOptions={useAccountTransporterOptions}
                  renderOptionLabel={unitOptionLabel}
                  errorMsg={errors.transporterId}
                />
              </Grid>
            )}
            <Grid size={{ xs: 12 }}>
              <CustomSelect
                list={classOptions}
                handleChange={handleChange}
                name="tollVehicleClassCode"
                id="tollVehicleClassCode"
                label={t('tolls.transporterClass.vehicleClass')}
                value={values.tollVehicleClassCode ?? ''}
                numericValue={false}
                required
                errorMsg={errors.tollVehicleClassCode}
              />
            </Grid>
            <Grid size={{ xs: 12 }}>
              <ArgonTypography variant="caption" color="secondary" display="block">
                {t('tolls.transporterClass.appliesHint')}
              </ArgonTypography>
            </Grid>
            {saving && (
              <Grid size={{ xs: 12 }}>
                <ArgonTypography variant="caption" color="secondary">
                  {t('tolls.transporterClass.saving')}
                </ArgonTypography>
              </Grid>
            )}
          </Grid>
        )}
      </form>
    </FormDialog>
  );
}

export default TollClassDialog;
