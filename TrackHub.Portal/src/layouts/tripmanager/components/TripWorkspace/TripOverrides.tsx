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
import FormDialog from 'controls/Dialogs/FormDialog';
import CustomTextField from 'controls/Dialogs/CustomTextField';
import CustomCheckbox from 'controls/Dialogs/CustomCheckbox';
import ArgonBox from 'components/ArgonBox';
import ArgonButton from 'components/ArgonButton';
import ArgonTypography from 'components/ArgonTypography';
import { useDeclareTripInTransit, useTripLifecycle } from 'queries/trips';
import type { TripDetail } from 'api/tripManagement/trips';
import { toIso } from '../../tripWriteForms';

/** The verbs a dispatcher uses when the automatic lifecycle cannot do its work. */
function TripOverrides({ detail }: { detail: TripDetail }) {
  const { t } = useTranslation();
  const lifecycle = useTripLifecycle();
  const declareInTransit = useDeclareTripInTransit();
  const { tripId } = detail.trip;
  const running = detail.trip.status === 'InProgress';

  const [reasonAction, setReasonAction] = useState<'cancel' | 'abort' | null>(null);
  const [reason, setReason] = useState('');
  const [completeOpen, setCompleteOpen] = useState(false);
  const [forceComplete, setForceComplete] = useState(false);
  const [inTransitOpen, setInTransitOpen] = useState(false);
  const [inTransitStartedAt, setInTransitStartedAt] = useState('');

  const runLifecycle = (action: 'start' | 'pause' | 'resume') => {
    if (lifecycle.isPending) return;
    lifecycle.mutate({ action, tripId });
  };

  return (
    <>
      <ArgonBox
        display="flex"
        alignItems="center"
        gap={1}
        flexWrap="wrap"
        mb={2}
        p={1.5}
        borderRadius="md"
        sx={{ border: '1px dashed', borderColor: 'secondary.main' }}
      >
        <ArgonTypography variant="caption" color="secondary">
          {t('trips.override.hint')}
        </ArgonTypography>
        {detail.trip.status === 'Created' && (
          <>
            <ArgonButton
              variant="outlined"
              color="success"
              size="small"
              disabled={lifecycle.isPending}
              onClick={() => runLifecycle('start')}
            >
              <Icon>play_arrow</Icon>&nbsp;{t('trips.actions.start')}
            </ArgonButton>
            {/* The trip whose truck left before anyone wrote it down.
                  Backfill from Geofencing's record wins over the declared
                  time whenever there is one. */}
            <ArgonButton
              variant="outlined"
              color="info"
              size="small"
              onClick={() => {
                setInTransitStartedAt('');
                setInTransitOpen(true);
              }}
            >
              <Icon>history</Icon>&nbsp;{t('trips.inTransit.action')}
            </ArgonButton>
          </>
        )}
        {running && (
          <ArgonButton
            variant="outlined"
            color="warning"
            size="small"
            disabled={lifecycle.isPending}
            onClick={() => runLifecycle('pause')}
          >
            <Icon>pause</Icon>&nbsp;{t('trips.actions.pause')}
          </ArgonButton>
        )}
        {detail.trip.status === 'Paused' && (
          <ArgonButton
            variant="outlined"
            color="info"
            size="small"
            disabled={lifecycle.isPending}
            onClick={() => runLifecycle('resume')}
          >
            <Icon>play_arrow</Icon>&nbsp;{t('trips.actions.resume')}
          </ArgonButton>
        )}
        {/* Complete works from Paused too: a dispatcher who took control of
              a finished trip should not have to hand it back to automation
              just to close it. */}
        {(running || detail.trip.status === 'Paused') && (
          <ArgonButton
            variant="outlined"
            color="success"
            size="small"
            onClick={() => {
              setForceComplete(false);
              setCompleteOpen(true);
            }}
          >
            <Icon>flag</Icon>&nbsp;{t('trips.actions.complete')}
          </ArgonButton>
        )}
        {['Created', 'InProgress', 'Paused'].includes(detail.trip.status) && (
          <>
            <ArgonButton
              variant="outlined"
              color="secondary"
              size="small"
              onClick={() => {
                setReason('');
                setReasonAction('cancel');
              }}
            >
              {t('trips.actions.cancel')}
            </ArgonButton>
            {running && (
              <ArgonButton
                variant="outlined"
                color="error"
                size="small"
                onClick={() => {
                  setReason('');
                  setReasonAction('abort');
                }}
              >
                {t('trips.actions.abort')}
              </ArgonButton>
            )}
          </>
        )}
      </ArgonBox>

      <FormDialog
        title={reasonAction === 'abort' ? t('trips.abortTitle') : t('trips.cancelTitle')}
        open={!!reasonAction}
        setOpen={() => setReasonAction(null)}
        handleSave={async () => {
          if (!reasonAction || !reason.trim()) return;
          try {
            await lifecycle.mutateAsync({ action: reasonAction, tripId, reason });
            setReasonAction(null);
          } catch {
            // Surfaced by the global toast; the dialog keeps the reason for a retry.
          }
        }}
      >
        <ArgonTypography variant="caption" color="secondary">
          {reasonAction === 'abort' ? t('trips.abortMessage') : t('trips.cancelMessage')}
        </ArgonTypography>
        <CustomTextField
          autoFocus
          margin="normal"
          name="reason"
          id="reason"
          label={t('trips.reasonTitle')}
          type="text"
          multiline
          rows={2}
          value={reason}
          onChange={(event) => setReason(event.target.value)}
          required
        />
      </FormDialog>

      <FormDialog
        title={t('trips.completeTitle')}
        open={completeOpen}
        setOpen={setCompleteOpen}
        handleSave={async () => {
          try {
            await lifecycle.mutateAsync({ action: 'complete', tripId, force: forceComplete });
            setCompleteOpen(false);
          } catch {
            // Surfaced by the global toast; the dialog stays open for a retry.
          }
        }}
      >
        <ArgonTypography variant="caption" color="secondary">
          {t('trips.completeMessage')}
        </ArgonTypography>
        <CustomCheckbox
          name="forceComplete"
          id="forceComplete"
          value={forceComplete}
          label={t('trips.forceComplete')}
          handleChange={(event) => setForceComplete(!!event.target.checked)}
        />
      </FormDialog>

      {/* The date-time is the FALLBACK, not the input: when Geofencing recorded the
          vehicle leaving the origin zone, those measurements win. Optional so a
          dispatcher never invents a time the system can measure better. */}
      <FormDialog
        title={t('trips.inTransit.title')}
        open={inTransitOpen}
        setOpen={setInTransitOpen}
        handleSave={async () => {
          try {
            await declareInTransit.mutateAsync({ tripId, startedAt: toIso(inTransitStartedAt) });
            setInTransitOpen(false);
          } catch {
            // Surfaced by the global toast; the dialog stays open for a retry.
          }
        }}
      >
        <ArgonTypography variant="caption" color="secondary">
          {t('trips.inTransit.message')}
        </ArgonTypography>
        <CustomTextField
          margin="dense"
          name="startedAt"
          id="startedAt"
          label={t('trips.inTransit.startedAt')}
          type="datetime-local"
          slotProps={{ inputLabel: { shrink: true } }}
          value={inTransitStartedAt}
          onChange={(event) => setInTransitStartedAt(event.target.value)}
        />
      </FormDialog>
    </>
  );
}

export default TripOverrides;
