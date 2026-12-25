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

import { useEffect, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import Tabs from '@mui/material/Tabs';
import Tab from '@mui/material/Tab';
import ConfirmDialog from 'controls/Dialogs/ConfirmDialog';
import { useMapSettings } from 'controls/Maps/core/useMapSettings';
import ArgonBox from 'components/ArgonBox';
import ArgonTypography from 'components/ArgonTypography';
import { useFeatures } from 'context/features';
import { useAllGeofences } from 'queries/geofences';
import { usePointOfInterestLookup } from 'queries/pointsOfInterest';
import {
  useAssignTrip,
  usePlanTripRoute,
  useRemoveTripStop,
  useReorderTripStops,
  useTollVehicleClasses,
} from 'queries/trips';
import type { TripDetail as TripDetailVm } from 'api/tripManagement/trips';
import type { StaffLookup } from 'api/manager/staff';
import type { TransporterLookup } from 'api/manager/transporters';
import AssignmentPanel from '../AssignmentPanel';
import DeliveryDialog from '../DeliveryDialog';
import DeliveryOutcomeDialog from '../DeliveryOutcomeDialog';
import PodDialog from '../PodDialog';
import RoutePlanner, { DEFAULT_CORRIDOR_METERS } from '../RoutePlanner';
import StopDialog from '../StopDialog';
import TollPanel from '../TollPanel';
import TripDetail from '../TripDetail';
import SkipStopDialog from './SkipStopDialog';
import TripHeader from './TripHeader';
import TripOverrides from './TripOverrides';
import { useDeliveryForms } from './useDeliveryForms';
import { usePodForm } from './usePodForm';
import { useStopActions } from './useStopActions';
import { useStopForm } from './useStopForm';

/** Statuses whose trips are still being planned — stops and routes stay editable. */
const EDITABLE_STATUSES = new Set(['Created', 'Paused']);

/** Statuses that still accept delivery/POD writes — the backend's own rule is "not terminal". */
const TERMINAL_STATUSES = new Set(['Completed', 'Cancelled', 'Aborted']);

/**
 * Tabbed rather than stacked: each panel mounts only when opened, so the replay query and the
 * second map cost nothing until asked for. Ordered by how a trip is worked.
 */
const WORKSPACE_TABS = ['route', 'assignment', 'stops', 'tolls', 'pod', 'timeline', 'replay'] as const;
type WorkspaceTab = (typeof WORKSPACE_TABS)[number];

interface TripWorkspaceProps {
  tripId: string | null;
  detail: TripDetailVm | undefined;
  transporters: TransporterLookup[];
  staff: StaffLookup[];
  onEdit: () => void;
  onDeleted: () => void;
}

function TripWorkspace({ tripId, detail, transporters, staff, onEdit, onDeleted }: TripWorkspaceProps) {
  const { t } = useTranslation();
  const mapSettings = useMapSettings();
  const { isFeatureEnabled } = useFeatures();
  const poisQuery = usePointOfInterestLookup();
  const pois = useMemo(() => poisQuery.data ?? [], [poisQuery.data]);
  const vehicleClassesQuery = useTollVehicleClasses();
  const vehicleClasses = useMemo(() => vehicleClassesQuery.data ?? [], [vehicleClassesQuery.data]);

  const assignTrip = useAssignTrip();
  const planRoute = usePlanTripRoute();
  const removeStop = useRemoveTripStop();
  const reorderStops = useReorderTripStops();

  const stopForm = useStopForm(tripId, detail);
  const deliveryForms = useDeliveryForms(tripId);
  const podForm = usePodForm(tripId, detail);
  const stopActions = useStopActions(tripId);
  const geofencesQuery = useAllGeofences(
    { active: true },
    { enabled: stopForm.dialogProps.open && isFeatureEnabled('geofencing') }
  );
  const geofences = useMemo(() => geofencesQuery.data ?? [], [geofencesQuery.data]);

  const [overrideOpen, setOverrideOpen] = useState(false);
  // Every trip opens on the first tab: another one may be empty and say nothing about why it was selected.
  const [workspaceTab, setWorkspaceTab] = useState<WorkspaceTab>('route');
  useEffect(() => setWorkspaceTab('route'), [tripId]);

  const stopLabel = (tripStopId?: string | null): string => {
    const stop = detail?.stops.find((candidate) => candidate.tripStopId === tripStopId);
    return stop ? `${stop.sequence}. ${stop.name}` : '';
  };

  if (!detail) {
    return (
      <ArgonTypography variant="caption" color="secondary">
        {t('trips.selectTripHint')}
      </ArgonTypography>
    );
  }

  return (
    <ArgonBox>
      <TripHeader
        detail={detail}
        overrideOpen={overrideOpen}
        onToggleOverride={() => setOverrideOpen((open) => !open)}
        onEdit={onEdit}
        onDeleted={onDeleted}
      />
      {overrideOpen && <TripOverrides detail={detail} />}

      <Tabs
        value={workspaceTab}
        onChange={(_, value: WorkspaceTab) => setWorkspaceTab(value)}
        variant="scrollable"
        scrollButtons="auto"
        sx={{ mb: 2 }}
      >
        {WORKSPACE_TABS.map((tab) => (
          <Tab key={tab} value={tab} label={t(`trips.workspace.${tab}` as 'trips.workspace.route')} />
        ))}
      </Tabs>

      {/* Every panel below is keyed by trip id so switching trips REMOUNTS it:
          each holds trip-specific `useState` seeded at mount, and TanStack
          serves a visited trip's detail from cache synchronously, so the
          ternary never unmounts them. Without the key, Assign writes
          trip A's staff onto trip B. */}
      {workspaceTab === 'route' && (
        <RoutePlanner
          key={detail.trip.tripId}
          stops={detail.stops}
          routePlan={detail.routePlan}
          pois={pois}
          {...mapSettings}
          placing={stopForm.placing}
          onMapClick={stopForm.handleMapClick}
          onAddStop={() => stopForm.openStop()}
          onEditStop={stopForm.openStop}
          onRemoveStop={(tripStopId) => removeStop.mutate(tripStopId)}
          onReorder={(orderedStopIds) => reorderStops.mutate({ tripId: detail.trip.tripId, orderedStopIds })}
          onPlanRoute={(corridorMeters) =>
            planRoute.mutate({
              tripId: detail.trip.tripId,
              corridorMeters: corridorMeters || DEFAULT_CORRIDOR_METERS,
              tollVehicleClass: detail.trip.tollVehicleClass,
            })
          }
          planning={planRoute.isPending}
          editable={EDITABLE_STATUSES.has(detail.trip.status)}
          // A suggested stop order is applied as a reorder followed by a new plan
          tripId={detail.trip.tripId}
          onApplyStopOrder={async (orderedStopIds, corridorMeters) => {
            await reorderStops.mutateAsync({ tripId: detail.trip.tripId, orderedStopIds });
            await planRoute.mutateAsync({
              tripId: detail.trip.tripId,
              corridorMeters,
              tollVehicleClass: detail.trip.tollVehicleClass,
            });
          }}
        />
      )}

      {workspaceTab === 'assignment' && (
        <AssignmentPanel
          key={detail.trip.tripId}
          detail={detail}
          staff={staff}
          transporters={transporters}
          onAssign={(staffId, transporterId) =>
            assignTrip.mutate({ tripId: detail.trip.tripId, staffId, transporterId })
          }
          assigning={assignTrip.isPending}
          editable={detail.trip.status !== 'Completed'}
        />
      )}

      {workspaceTab === 'tolls' && (
        <TollPanel
          key={detail.trip.tripId}
          routePlan={detail.routePlan}
          vehicleClasses={vehicleClasses}
          tripVehicleClass={detail.trip.tollVehicleClass}
        />
      )}

      {(workspaceTab === 'stops' ||
        workspaceTab === 'pod' ||
        workspaceTab === 'timeline' ||
        workspaceTab === 'replay') && (
        <TripDetail
          section={workspaceTab}
          detail={detail}
          {...mapSettings}
          onStopAction={stopActions.handleStopAction}
          stopActionPending={stopActions.pending}
          canRecordProgress={detail.trip.status === 'InProgress'}
          onRecordPod={podForm.openPod}
          onAddDelivery={(tripStopId) => deliveryForms.openDelivery(tripStopId)}
          onEditDelivery={(delivery) => deliveryForms.openDelivery(delivery.tripStopId, delivery)}
          onDeliveryOutcome={deliveryForms.openOutcome}
          onDeleteDelivery={deliveryForms.openDelete}
          canWriteDeliveries={!TERMINAL_STATUSES.has(detail.trip.status)}
        />
      )}

      <StopDialog {...stopForm.dialogProps} pois={pois} geofences={geofences} />
      <DeliveryDialog
        {...deliveryForms.dialogProps}
        stopLabel={stopLabel(deliveryForms.dialogProps.values.tripStopId)}
      />
      <DeliveryOutcomeDialog {...deliveryForms.outcomeProps} />
      <ConfirmDialog
        title={t('trips.deliveries.deleteTitle')}
        message={t('trips.deliveries.deleteMessage')}
        {...deliveryForms.deleteProps}
      />
      <PodDialog {...podForm.dialogProps} stopLabel={stopLabel(podForm.dialogProps.values.tripStopId)} />
      <SkipStopDialog {...stopActions.skipProps} />
    </ArgonBox>
  );
}

export default TripWorkspace;
