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

import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import Icon from '@mui/material/Icon';
import ConfirmDialog from 'controls/Dialogs/ConfirmDialog';
import ArgonBox from 'components/ArgonBox';
import ArgonBadge from 'components/ArgonBadge';
import ArgonButton from 'components/ArgonButton';
import ArgonTypography from 'components/ArgonTypography';
import { usePermissions } from 'context/permissions';
import { PermissionResources, PermissionActions } from 'constants/permissions';
import { useDeleteTrip } from 'queries/trips';
import type { TripDetail } from 'api/tripManagement/trips';
import { formatDateTime } from 'utils/dateUtils';
import { deriveTripType } from '../../tripWriteForms';
import { phaseColor, statusColor, usePhaseLabel } from '../../tripDisplay';
import ShareDialog from '../ShareDialog';

interface TripHeaderProps {
  detail: TripDetail;
  overrideOpen: boolean;
  onToggleOverride: () => void;
  onEdit: () => void;
  onDeleted: () => void;
}

function TripHeader({ detail, overrideOpen, onToggleOverride, onEdit, onDeleted }: TripHeaderProps) {
  const { t } = useTranslation();
  const phaseLabel = usePhaseLabel();
  // Trips/Delete is not in the default User role: retiring a trip is a Manager action.
  const { can } = usePermissions();
  const canDeleteTrips = can(PermissionResources.Trips, PermissionActions.Delete);
  const deleteTrip = useDeleteTrip();
  const [confirmDelete, setConfirmDelete] = useState(false);
  const [shareOpen, setShareOpen] = useState(false);

  return (
    <>
      <ArgonBox display="flex" alignItems="center" gap={1} flexWrap="wrap" mb={1}>
        <ArgonTypography variant="h5" fontWeight="medium">
          {detail.trip.code}
        </ArgonTypography>
        <ArgonBadge
          variant="gradient"
          color={statusColor(detail.trip.status)}
          size="sm"
          container
          badgeContent={t(`trips.statuses.${detail.trip.status}` as 'trips.statuses.Created')}
        />
        {/* Derived from the stops, not stored: the shape of a trip IS its route. */}
        {detail.stops.length > 0 && (
          <ArgonBadge
            variant="gradient"
            color="dark"
            size="sm"
            container
            badgeContent={t(
              `trips.type.${deriveTripType(
                detail.trip.originLatitude,
                detail.trip.originLongitude,
                detail.stops
              )}` as 'trips.type.single'
            )}
          />
        )}
        {/* The phase chip: what this trip is actually doing right now,
              derived from the measured origin and stop timestamps. */}
        <ArgonBadge
          variant="gradient"
          color={phaseColor(detail.trip.phase)}
          size="sm"
          container
          badgeContent={phaseLabel(detail.trip)}
        />
        {detail.trip.deviationOpenedAt && (
          <ArgonTypography variant="caption" color="error">
            {t('trips.deviationSince', {
              since: formatDateTime(detail.trip.deviationOpenedAt),
            })}
          </ArgonTypography>
        )}
        <ArgonBox flexGrow={1} />
        <ArgonButton variant="outlined" color="dark" size="small" onClick={onEdit}>
          <Icon>edit</Icon>&nbsp;{t('generic.edit')}
        </ArgonButton>
        <ArgonButton variant="outlined" color="info" size="small" onClick={() => setShareOpen(true)}>
          <Icon>share</Icon>&nbsp;{t('trips.actions.share')}
        </ArgonButton>
        {/* The manual lifecycle verbs are OVERRIDES, grouped to say so: the system
              starts, advances and closes a trip from the zones; these exist for
              the exceptions (a dead tracker, a dispatcher correction). */}
        <ArgonButton
          variant={overrideOpen ? 'gradient' : 'outlined'}
          color="secondary"
          size="small"
          onClick={onToggleOverride}
        >
          <Icon>build</Icon>&nbsp;{t('trips.override.action')}
        </ArgonButton>
        {detail.trip.status === 'Created' && canDeleteTrips && (
          <ArgonButton variant="text" color="error" size="small" onClick={() => setConfirmDelete(true)}>
            <Icon>delete</Icon>&nbsp;{t('trips.actions.delete')}
          </ArgonButton>
        )}
      </ArgonBox>

      <ShareDialog open={shareOpen} setOpen={setShareOpen} detail={detail} />

      <ConfirmDialog
        title={t('trips.deleteTitle')}
        message={t('trips.deleteMessage')}
        open={confirmDelete}
        setOpen={setConfirmDelete}
        onConfirm={async () => {
          await deleteTrip.mutateAsync(detail.trip.tripId).catch(() => undefined);
          onDeleted();
          setConfirmDelete(false);
        }}
      />
    </>
  );
}

export default TripHeader;
