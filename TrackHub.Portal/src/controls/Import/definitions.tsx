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
import { useQueryClient } from '@tanstack/react-query';
import Icon from '@mui/material/Icon';
import ArgonButton from 'components/ArgonButton';
import { createStaffGroup, createTransporterGroup } from 'api/manager/groups';
import { createPointOfInterest, type PointOfInterestDtoInput } from 'api/manager/pointsOfInterest';
import { createStaffMember, type StaffMemberDtoInput } from 'api/manager/staff';
import { createTransporter } from 'api/manager/transporters';
import { poiTypes } from 'data/poiTypes';
import transporterTypes from 'data/transporterTypes';
import { STAFF_TYPES, staffTypeLabelKey } from 'layouts/manageadmin/components/staff/staffTypes';
import { useAccountByUser } from 'queries/accounts';
import { useGroupLookup } from 'queries/groups';
import { useTransporterLookupByUser } from 'queries/transporters';
import { toCamelCase } from 'utils/stringUtils';
import { parseLooseDate, parseLooseNumber } from 'utils/delimited';
import { foldText } from 'utils/textSearch';
import ImportDialog from './ImportDialog';
import type { ImportDefinition, ImportField } from './types';

type FieldKey =
  | 'name' | 'type' | 'group' | 'staffType' | 'documentType' | 'documentNumber' | 'phone' | 'employeeCode'
  | 'licenseNumber' | 'licenseExpiresAt' | 'defaultUnit' | 'latitude' | 'longitude' | 'address' | 'description';

/** What the lookups every definition shares give it: field labels, a matcher by name, and the account. */
export function useImportTools<Key extends string = FieldKey>() {
  const { t } = useTranslation();
  const { data: account } = useAccountByUser();
  const { data: groups } = useGroupLookup();

  return useMemo(() => {
    const label = (key: Key) => t(`import.fields.${key}` as 'import.fields.name');
    const field = (key: Key, example: string, required = false): ImportField => ({
      key,
      label: label(key),
      example,
      required,
    });
    /** Finds an option by the name a person typed, ignoring case and accents. */
    const match = <T,>(options: { names: string[]; value: T }[], typed: string): T | undefined =>
      options.find((option) => option.names.some((name) => foldText(name) === foldText(typed)))?.value;
    const unknown = (key: Key, value: string) => t('import.unknown', { field: label(key), value });
    const groupOptions = (groups ?? []).map((group) => ({ names: [group.name], value: group.groupId }));
    const groupOf = (typed: string): number | undefined | string =>
      typed === '' ? undefined : match(groupOptions, typed) ?? unknown('group' as Key, typed);

    return { t, accountId: account?.accountId, ready: Boolean(account && groups), field, match, unknown, groupOf };
  }, [t, account, groups]);
}

interface UnitRow {
  name: string;
  transporterTypeId: number;
  groupId?: number;
}

export function useUnitImport(): ImportDefinition<UnitRow> | null {
  const { t, accountId, ready, field, match, unknown, groupOf } = useImportTools();

  return useMemo(() => {
    if (!ready || !accountId) return null;
    const types = transporterTypes
      .filter((type) => type.value !== 0)
      .map((type) => ({
        names: [type.label, t(`transporterTypes.${type.label.toLowerCase()}` as 'transporterTypes.car')],
        value: type.value as number,
      }));

    return {
      key: 'units',
      title: t('import.titles.units'),
      fields: [field('name', 'TR-01 ABC123', true), field('type', t('transporterTypes.truck'), true), field('group', '')],
      identity: (row) => row.name,
      read: (values) => {
        const transporterTypeId = match(types, values.type);
        if (transporterTypeId === undefined) return unknown('type', values.type);
        const groupId = groupOf(values.group);
        return typeof groupId === 'string' ? groupId : { name: values.name, transporterTypeId, groupId };
      },
      save: async (row) => {
        const created = await createTransporter({ name: row.name, transporterTypeId: row.transporterTypeId, accountId });
        if (row.groupId === undefined) return undefined;
        return createTransporterGroup(created.transporterId, row.groupId).then(() => undefined, () => t('import.groupNotAssigned'));
      },
    };
  }, [t, accountId, ready, field, match, unknown, groupOf]);
}

interface StaffRow {
  staff: StaffMemberDtoInput;
  groupId?: number;
}

export function useStaffImport(): ImportDefinition<StaffRow> | null {
  const { t, accountId, ready, field, match, unknown, groupOf } = useImportTools();
  const { data: units } = useTransporterLookupByUser();

  return useMemo(() => {
    if (!ready || !accountId || !units) return null;
    const types = STAFF_TYPES.map((type) => ({ names: [type, t(staffTypeLabelKey(type))], value: type as string }));
    const unitOptions = units.map((unit) => ({ names: [unit.name], value: unit.transporterId }));

    return {
      key: 'staff',
      title: t('import.titles.staff'),
      fields: [
        field('name', 'Ana Gómez Ruiz', true),
        field('staffType', t(staffTypeLabelKey('Driver')), true),
        field('documentType', 'CC'),
        field('documentNumber', '1020304050'),
        field('phone', '3001234567'),
        field('employeeCode', ''),
        field('licenseNumber', ''),
        field('licenseExpiresAt', '31/12/2027'),
        field('defaultUnit', ''),
        field('group', ''),
      ],
      identity: (row) => row.staff.documentNumber || row.staff.name,
      read: (values) => {
        const staffType = match(types, values.staffType);
        if (staffType === undefined) return unknown('staffType', values.staffType);
        const licenseExpiresAt = values.licenseExpiresAt === '' ? null : parseLooseDate(values.licenseExpiresAt);
        if (licenseExpiresAt === undefined) return unknown('licenseExpiresAt', values.licenseExpiresAt);
        const defaultTransporterId = values.defaultUnit === '' ? null : match(unitOptions, values.defaultUnit);
        if (defaultTransporterId === undefined) return unknown('defaultUnit', values.defaultUnit);
        const groupId = groupOf(values.group);
        if (typeof groupId === 'string') return groupId;

        return {
          groupId,
          staff: {
            accountId,
            name: values.name,
            staffType,
            active: true,
            documentType: values.documentType.toUpperCase() || null,
            documentNumber: values.documentNumber || null,
            phone: values.phone || null,
            employeeCode: values.employeeCode || null,
            licenseNumber: values.licenseNumber || null,
            licenseExpiresAt,
            defaultTransporterId,
          },
        };
      },
      save: async (row) => {
        const created = await createStaffMember(row.staff);
        if (row.groupId === undefined) return undefined;
        return createStaffGroup(created.staffId, row.groupId).then(() => undefined, () => t('import.groupNotAssigned'));
      },
    };
  }, [t, accountId, ready, units, field, match, unknown, groupOf]);
}

export function usePlaceImport(): ImportDefinition<PointOfInterestDtoInput> | null {
  const { t, accountId, ready, field, match, unknown, groupOf } = useImportTools();

  return useMemo(() => {
    if (!ready || !accountId) return null;
    const types = poiTypes.map((type) => ({
      names: [type.label, t(`poi.types.${toCamelCase(type.label)}` as 'poi.types.clientSite')],
      value: type.value as number,
    }));

    return {
      key: 'places',
      title: t('import.titles.places'),
      fields: [
        field('name', 'Bodega Norte', true),
        field('type', t('poi.types.warehouse'), true),
        field('latitude', '4,6486', true),
        field('longitude', '-74,1014', true),
        field('address', 'Calle 26 #59-51, Bogotá'),
        field('description', ''),
        field('group', ''),
      ],
      identity: (row) => row.name,
      read: (values) => {
        const type = match(types, values.type);
        if (type === undefined) return unknown('type', values.type);
        const latitude = parseLooseNumber(values.latitude);
        const longitude = parseLooseNumber(values.longitude);
        if (latitude === undefined || Math.abs(latitude) > 90) return t('poi.invalidLatitude');
        if (longitude === undefined || Math.abs(longitude) > 180) return t('poi.invalidLongitude');
        const groupId = groupOf(values.group);
        if (typeof groupId === 'string') return groupId;

        return {
          accountId,
          name: values.name,
          type,
          latitude,
          longitude,
          address: values.address || null,
          description: values.description || null,
          groupId: groupId ?? null,
          active: true,
        };
      },
      save: async (row) => {
        await createPointOfInterest(row);
      },
    };
  }, [t, accountId, ready, field, match, unknown, groupOf]);
}

/** The section button that opens an import; nothing until its lookups have loaded. */
export function ImportButton<Row>({ definition }: { definition: ImportDefinition<Row> | null }) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const [open, setOpen] = useState(false);
  if (!definition) return null;

  return (
    <>
      <ArgonButton variant="outlined" color="info" size="small" data-testid={`import-open-${definition.key}`} onClick={() => setOpen(true)}>
        <Icon>upload_file</Icon>&nbsp;{t('import.open')}
      </ArgonButton>
      {open && (
        <ImportDialog definition={definition} onClose={() => setOpen(false)} onImported={() => void queryClient.invalidateQueries()} />
      )}
    </>
  );
}

export const UnitImport = () => <ImportButton definition={useUnitImport()} />;
export const StaffImport = () => <ImportButton definition={useStaffImport()} />;
export const PlaceImport = () => <ImportButton definition={usePlaceImport()} />;
