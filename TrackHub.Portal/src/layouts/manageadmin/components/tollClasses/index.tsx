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

import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import TableAccordion from 'controls/Accordions/TableAccordion';
import Table from 'controls/Tables/Table';
import RowActionButton, { RowActions } from 'controls/Tables/RowActionButton';
import useForm from 'controls/Dialogs/useForm';
import ArgonBox from 'components/ArgonBox';
import ArgonTypography from 'components/ArgonTypography';
import type { SearchOption } from 'edition/SearchSelect';
import { usePermissions } from 'context/permissions';
import { PermissionActions, PermissionResources } from 'constants/permissions';
import { useSetTransporterTollClass, useTollVehicleClasses, useTransporterTollClasses } from 'queries/trips';
import { useTransporterTypes } from 'queries/transporterTypes';
import { useTransporterNames } from 'queries/transporters';
import UnitOnlineDot from 'controls/UnitOnlineDot';
import type { TransporterTollClass } from 'api/tripManagement/trips';
import { cleanString } from 'utils/stringUtils';
import { buildTollClassVariables } from 'layouts/manageadmin/components/tollClasses/tollClassForm';
import type { TollClassFormValues } from 'layouts/manageadmin/components/tollClasses/tollClassForm';
import TollClassDialog from './TollClassDialog';

function ManageTollClasses() {
  const { t } = useTranslation();
  const { can } = usePermissions();
  const canEdit = can(PermissionResources.Trips, PermissionActions.Edit);
  const [expanded, setExpanded] = useState(false);
  const [open, setOpen] = useState(false);
  const [values, handleChange, setValues, setErrors, , errors] = useForm<TollClassFormValues>({
    target: 'transporterType',
  });
  const [transporter, setTransporter] = useState<SearchOption | null>(null);

  const mappingsQuery = useTransporterTollClasses({ enabled: canEdit && expanded });
  const vehicleClassesQuery = useTollVehicleClasses({ enabled: canEdit && (expanded || open) });
  const transporterTypesQuery = useTransporterTypes({ enabled: canEdit && (expanded || open) });
  const setTransporterTollClass = useSetTransporterTollClass();

  const mappings = useMemo(() => mappingsQuery.data ?? [], [mappingsQuery.data]);
  const overrideIds = useMemo(
    () => mappings.flatMap((mapping) => (mapping.transporterId ? [mapping.transporterId] : [])),
    [mappings]
  );
  const transporterNames = useTransporterNames(overrideIds);

  if (!canEdit) return null;

  const typeLabel = (transporterTypeId: number | null | undefined): string => {
    const type = transporterTypesQuery.data?.find((candidate) => candidate.transporterTypeId === transporterTypeId);
    return type
      ? t(`transporterTypes.${cleanString(type.type)}` as 'transporterTypes.car', { defaultValue: type.type })
      : String(transporterTypeId ?? '');
  };

  const classLabel = (code: string): string => {
    const vehicleClass = vehicleClassesQuery.data?.find((candidate) => candidate.code === code);
    return vehicleClass ? `${vehicleClass.code} · ${vehicleClass.name}` : code;
  };

  const openDialog = (mapping?: TransporterTollClass) => {
    setErrors({});
    if (mapping?.transporterId) {
      setValues({ target: 'transporter', transporterId: mapping.transporterId, tollVehicleClassCode: mapping.tollVehicleClassCode });
      setTransporter({ value: mapping.transporterId, label: transporterNames.get(mapping.transporterId) ?? mapping.transporterId });
    } else {
      setValues({
        target: 'transporterType',
        transporterTypeId: mapping?.transporterTypeId ?? null,
        tollVehicleClassCode: mapping?.tollVehicleClassCode,
      });
      setTransporter(null);
    }
    setOpen(true);
  };

  const changeTransporter = (option: SearchOption | null) => {
    setTransporter(option);
    setValues((previous) => ({ ...previous, transporterId: option?.value ?? null }));
  };

  const save = async () => {
    const variables = buildTollClassVariables(values);
    if (!variables) {
      setErrors({
        transporterTypeId: values.target === 'transporterType' ? t('tolls.transporterClass.required') : undefined,
        transporterId: values.target === 'transporter' ? t('tolls.transporterClass.required') : undefined,
        tollVehicleClassCode: values.tollVehicleClassCode ? undefined : t('tolls.transporterClass.required'),
      });
      return;
    }
    try {
      await setTransporterTollClass.mutateAsync(variables);
      setOpen(false);
    } catch {
      // Surfaced by the global toast.
    }
  };

  const rows = [...mappings]
    .sort((a, b) => Number(!!a.transporterId) - Number(!!b.transporterId))
    .map((mapping) => ({
      appliesTo: (
        <UnitOnlineDot transporterId={mapping.transporterId}>
          <ArgonTypography variant="caption" fontWeight="medium">
            {mapping.transporterId ? transporterNames.get(mapping.transporterId) ?? mapping.transporterId : typeLabel(mapping.transporterTypeId)}
          </ArgonTypography>
        </UnitOnlineDot>
      ),
      target: (
        <ArgonTypography variant="caption">
          {t(`tolls.transporterClass.targets.${mapping.transporterId ? 'transporter' : 'transporterType'}`)}
        </ArgonTypography>
      ),
      vehicleClass: <ArgonTypography variant="caption">{classLabel(mapping.tollVehicleClassCode)}</ArgonTypography>,
      actions: (
        <RowActions>
          <RowActionButton icon="edit" label={t('generic.edit')} onClick={() => openDialog(mapping)} />
        </RowActions>
      ),
      id: mapping.transporterTollClassId,
    }));

  return (
    <>
      <TableAccordion
        sectionKey="toll-classes"
        title={t('tolls.transporterClass.title')}
        showAddIcon
        expanded={expanded}
        setExpanded={setExpanded}
        handleAddClick={() => openDialog()}
      >
        <ArgonTypography variant="caption" color="secondary" display="block">
          {t('tolls.transporterClass.description')}
        </ArgonTypography>
        {vehicleClassesQuery.isSuccess && vehicleClassesQuery.data.length === 0 && (
          <ArgonBox mt={1}>
            <ArgonTypography variant="caption" color="warning" fontWeight="medium" display="block">
              {t('tolls.transporterClass.noClasses')}
            </ArgonTypography>
          </ArgonBox>
        )}
        <ArgonBox mt={1}>
          {mappingsQuery.isSuccess && mappings.length === 0 ? (
            <ArgonTypography variant="caption" color="secondary">
              {t('tolls.transporterClass.none')}
            </ArgonTypography>
          ) : (
            <Table
              columns={[
                { name: 'appliesTo', title: t('tolls.transporterClass.appliesTo') },
                { name: 'target', title: t('tolls.transporterClass.target') },
                { name: 'vehicleClass', title: t('tolls.transporterClass.vehicleClass') },
                { name: 'actions', title: t('generic.action'), align: 'center' },
              ]}
              rows={rows}
            />
          )}
        </ArgonBox>
      </TableAccordion>
      <TollClassDialog
        open={open}
        setOpen={setOpen}
        handleSubmit={save}
        values={values}
        handleChange={handleChange}
        errors={errors}
        transporterTypes={transporterTypesQuery.data ?? []}
        transporter={transporter}
        onTransporterChange={changeTransporter}
        vehicleClasses={vehicleClassesQuery.data ?? []}
        saving={setTransporterTollClass.isPending}
      />
    </>
  );
}

export default ManageTollClasses;
