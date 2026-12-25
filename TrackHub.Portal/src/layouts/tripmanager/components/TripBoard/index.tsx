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
import { useTranslation } from 'react-i18next';
import Grid from '@mui/material/Grid';
import Icon from '@mui/material/Icon';
import Table from 'controls/Tables/Table';
import { useColumnChoice } from 'controls/Tables/useColumnChoice';
import ServerPagination from 'controls/Tables/ServerPagination';
import CompactSelect from 'controls/Selects/CompactSelect';
import CustomTextField from 'controls/Dialogs/CustomTextField';
import { filterRowSx } from 'controls/Dialogs/fieldStyles';
import { Name, Description } from 'controls/Tables/components/tableComponents';
import UnitOnlineDot, { unitOptionLabel } from 'controls/UnitOnlineDot';
import ArgonBox from 'components/ArgonBox';
import ArgonBadge from 'components/ArgonBadge';
import ArgonButton from 'components/ArgonButton';
import ArgonTypography from 'components/ArgonTypography';
import SearchSelect from 'edition/SearchSelect';
import { useUserTransporterOptions } from 'edition/pickerOptions';
import { useStaffSearchOptions } from 'queries/staff';
import type { StaffLookup } from 'api/manager/staff';
import type { TransporterLookup } from 'api/manager/transporters';
import { formatDateTimeToMinute } from 'utils/dateUtils';
import { TRIP_EXCEPTIONS } from '../../tripWriteForms';
import { phaseColor, statusColor, usePhaseLabel } from '../../tripDisplay';
import { ALL, PAGE_SIZE } from '../../useTripBoard';
import type { TripBoardState } from '../../useTripBoard';

const TRIP_STATUSES = ['Created', 'InProgress', 'Paused', 'Completed', 'Cancelled', 'Aborted'] as const;

interface TripBoardProps {
  board: TripBoardState;
  transporters: TransporterLookup[];
  staff: StaffLookup[];
  selectedTripId: string | null;
  onSelect: (tripId: string | null) => void;
  onNewTrip: () => void;
  onImport: () => void;
}

function TripBoard({
  board,
  transporters,
  staff,
  selectedTripId,
  onSelect,
  onNewTrip,
  onImport,
}: TripBoardProps) {
  const { t } = useTranslation();
  const phaseLabel = usePhaseLabel();
  const { filters, changeFilters, page, setPage, sort, trips, totalCount } = board;

  const statusOptions = useMemo(
    () => [
      { value: ALL, label: t('trips.allStatuses') },
      ...TRIP_STATUSES.map((value) => ({
        value,
        label: t(`trips.statuses.${value}` as 'trips.statuses.Created'),
      })),
    ],
    [t]
  );

  const exceptionOptions = useMemo(
    () => [
      { value: ALL, label: t('trips.exceptions.all') },
      ...TRIP_EXCEPTIONS.map((value) => ({
        value,
        label: t(`trips.exceptions.${value}` as 'trips.exceptions.overdue'),
      })),
    ],
    [t]
  );

  // The board spans the full width, so it can afford the columns a dispatcher
  // scans by: who is carrying it and who is driving.
  const columns = [
    { name: 'code', title: t('trips.code'), align: 'left' as const, sortKey: 'code' },
    { name: 'customer', title: t('trips.customerName'), align: 'left' as const, sortKey: 'customer' },
    { name: 'transporter', title: t('trips.transporter'), align: 'left' as const },
    { name: 'staff', title: t('trips.staff'), align: 'left' as const },
    { name: 'plannedStart', title: t('trips.plannedStart'), align: 'left' as const, sortKey: 'plannedStart' },
    { name: 'stops', title: t('trips.stops'), align: 'center' as const },
    { name: 'phase', title: t('trips.phase'), align: 'left' as const },
    { name: 'status', title: t('trips.status'), align: 'center' as const, sortKey: 'status' },
    { name: 'id' },
  ];
  const columnChoice = useColumnChoice('trips', columns);

  const rows = trips.map((trip) => ({
    code: <Name name={trip.code} />,
    customer: <Description description={trip.customerName ?? '-'} />,
    transporter: (
      <UnitOnlineDot transporterId={trip.transporterId}>
        <Description
          description={
            transporters.find((transporter) => transporter.transporterId === trip.transporterId)?.name ?? '-'
          }
        />
      </UnitOnlineDot>
    ),
    staff: <Description description={staff.find((staff) => staff.staffId === trip.staffId)?.name ?? '-'} />,
    plannedStart: <Description description={formatDateTimeToMinute(trip.plannedStartAt)} />,
    stops: <Name name={trip.stopCount} />,
    phase: (
      <ArgonBadge
        variant="gradient"
        color={phaseColor(trip.phase)}
        size="xs"
        container
        badgeContent={phaseLabel(trip)}
      />
    ),
    status: (
      <ArgonBox display="flex" alignItems="center" justifyContent="center" gap={0.5}>
        <ArgonBadge
          variant="gradient"
          color={statusColor(trip.status)}
          size="xs"
          container
          badgeContent={t(`trips.statuses.${trip.status}` as 'trips.statuses.Created')}
        />
        {trip.deviationOpenedAt && (
          <ArgonBadge variant="gradient" color="error" size="xs" container badgeContent={t('trips.deviation')} />
        )}
      </ArgonBox>
    ),
    id: trip.tripId,
  }));

  return (
    <>
      <Grid size={{ xs: 12 }}>
        <ArgonBox display="flex" gap={1} flexWrap="wrap" sx={filterRowSx}>
          <CompactSelect
            name="status"
            value={filters.status}
            options={statusOptions}
            label={t('trips.filterStatus')}
            onChange={(_, value) => changeFilters({ status: String(value) })}
          />
          {/* Exception-driven attention: the system runs the ordinary lifecycle, so
              what a dispatcher needs on screen is the short list of trips
              that are NOT going to plan. */}
          <CompactSelect
            name="exception"
            value={filters.exception}
            options={exceptionOptions}
            label={t('trips.exceptions.label')}
            onChange={(_, value) => changeFilters({ exception: String(value) })}
          />
          <ArgonBox flex="1 1 170px" maxWidth="220px">
            <SearchSelect
              id="transporterFilter"
              label={t('trips.filterTransporter')}
              value={filters.transporter?.value ?? null}
              valueLabel={filters.transporter?.label}
              onChange={(option) => changeFilters({ transporter: option })}
              useOptions={useUserTransporterOptions}
              renderOptionLabel={unitOptionLabel}
              placeholder={t('trips.allTransporters')}
            />
          </ArgonBox>
          <ArgonBox flex="1 1 170px" maxWidth="220px">
            <SearchSelect
              id="staffFilter"
              label={t('trips.filterStaff')}
              value={filters.staff?.value ?? null}
              valueLabel={filters.staff?.label}
              onChange={(option) => changeFilters({ staff: option })}
              useOptions={useStaffSearchOptions}
              placeholder={t('trips.allStaff')}
            />
          </ArgonBox>
          <ArgonBox flex="1 1 150px" maxWidth="190px">
            <CustomTextField
              margin="none"
              name="from"
              id="from"
              label={t('trips.filterFrom')}
              type="date"
              value={filters.from}
              onChange={(event) => changeFilters({ from: event.target.value })}
            />
          </ArgonBox>
          <ArgonBox flex="1 1 150px" maxWidth="190px">
            <CustomTextField
              margin="none"
              name="to"
              id="to"
              label={t('trips.filterTo')}
              type="date"
              value={filters.to}
              onChange={(event) => changeFilters({ to: event.target.value })}
            />
          </ArgonBox>
          <ArgonButton variant="gradient" color="info" size="small" onClick={onNewTrip}>
            <Icon>add</Icon>&nbsp;{t('trips.newTrip')}
          </ArgonButton>
          <ArgonButton variant="outlined" color="info" size="small" onClick={onImport}>
            <Icon>upload_file</Icon>&nbsp;{t('trips.import.action')}
          </ArgonButton>
        </ArgonBox>
      </Grid>

      {/* Master over detail, stacked: side by side, neither half had room. The board
          is short enough (10 rows) that the workspace still starts above the fold. */}
      <Grid size={{ xs: 12 }}>
        <ArgonTypography variant="button" fontWeight="medium">
          {t('trips.board')}
        </ArgonTypography>
        {columnChoice.chooser}
        {rows.length === 0 ? (
          <ArgonTypography variant="caption" color="secondary" display="block">
            {t('trips.noTrips')}
          </ArgonTypography>
        ) : (
          <Table
            columns={columnChoice.columns}
            rows={rows}
            serverSort={sort}
            compact
            scrollable
            /* Kept even at full width: the default `tableLayout: fixed; width: 100%` divides
               space evenly regardless of content, and `scrollable` alone sets
               `overflowX: hidden`, which clips the container without stopping cells from
               colliding. `horizontalScroll` sizes columns to their content, so a narrow
               viewport scrolls sideways instead of overlapping. */
            horizontalScroll
            /* Fits the 10-row page without scrolling; a wrapped cell scrolls slightly rather
               than pushing the workspace below off screen. */
            maxHeight="440px"
            selectedField="code"
            selected={trips.find((trip) => trip.tripId === selectedTripId)?.code ?? null}
            handleSelected={(code) => onSelect(trips.find((trip) => trip.code === code)?.tripId ?? null)}
          />
        )}
        <ServerPagination page={page} pageSize={PAGE_SIZE} totalCount={totalCount} onPageChange={setPage} />
      </Grid>
    </>
  );
}

export default TripBoard;
