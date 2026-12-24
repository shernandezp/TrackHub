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
import type { Dispatch, SetStateAction } from 'react';
import { useTranslation } from 'react-i18next';
import { Button, Dialog, DialogActions, DialogContent, DialogTitle, FormControlLabel, Switch } from '@mui/material';
import ArgonBadge from 'components/ArgonBadge';
import ArgonBox from 'components/ArgonBox';
import ArgonTypography from 'components/ArgonTypography';
import { useStopOrderSuggestion } from 'queries/routing';
import type { TripStop } from 'api/tripManagement/trips';

interface StopOrderDialogProps {
  open: boolean;
  setOpen: Dispatch<SetStateAction<boolean>>;
  tripId: string;
  stops: TripStop[];
  onApply: (orderedStopIds: string[]) => Promise<void>;
}

/** Shows the suggested visiting order beside the current one; nothing changes until Apply. */
function StopOrderDialog({ open, setOpen, tripId, stops, onApply }: StopOrderDialogProps) {
  const { t } = useTranslation();
  const [keepLast, setKeepLast] = useState(true);
  const [applying, setApplying] = useState(false);
  const { data: suggestion, isFetching } = useStopOrderSuggestion(tripId, keepLast, { enabled: open });

  const currentOrder = useMemo(
    () => [...stops].sort((a, b) => a.sequence - b.sequence).map((stop) => stop.tripStopId),
    [stops]
  );
  const names = useMemo(() => new Map(stops.map((stop) => [stop.tripStopId, stop.name])), [stops]);
  const minutes = (seconds: number) => t('trips.minutes', { value: Math.round(seconds / 60) });

  const apply = async () => {
    if (!suggestion || applying) return;
    setApplying(true);
    try {
      await onApply(suggestion.orderedStopIds);
      setOpen(false);
    } catch {
      // Surfaced by the global toast; the dialog stays open so the suggestion is not lost.
    } finally {
      setApplying(false);
    }
  };

  return (
    <Dialog open={open} onClose={() => setOpen(false)} fullWidth maxWidth="xs" data-testid="dialog-stop-order">
      <DialogTitle>{t('tripStops.suggest.title')}</DialogTitle>
      <DialogContent>
        <FormControlLabel
          control={<Switch checked={keepLast} onChange={(event) => setKeepLast(event.target.checked)} />}
          label={t('tripStops.suggest.keepLast')}
        />
        {suggestion && !isFetching && !suggestion.improved && (
          <ArgonTypography variant="button" display="block" mt={1}>
            {t('tripStops.suggest.alreadyBest')}
          </ArgonTypography>
        )}
        {suggestion && !isFetching && suggestion.improved && (
          <>
            <ArgonBox display="flex" gap={3} mt={1} mb={1}>
              <ArgonTypography variant="caption" color="text">
                {t('tripStops.suggest.current')}: {minutes(suggestion.currentDurationSeconds)}
              </ArgonTypography>
              <ArgonTypography variant="caption" color="text" fontWeight="bold">
                {t('tripStops.suggest.suggested')}: {minutes(suggestion.suggestedDurationSeconds)}
              </ArgonTypography>
            </ArgonBox>
            {suggestion.orderedStopIds.map((stopId, index) => (
              <ArgonBox key={stopId} display="flex" alignItems="center" gap={1} py={0.5} data-testid={`suggested-stop-${index + 1}`}>
                <ArgonTypography variant="button" fontWeight="bold" sx={{ minWidth: 22 }}>
                  {index + 1}
                </ArgonTypography>
                <ArgonTypography variant="button" fontWeight="regular" sx={{ flexGrow: 1 }} noWrap>
                  {names.get(stopId) ?? stopId}
                </ArgonTypography>
                {currentOrder[index] !== stopId && (
                  <ArgonBadge variant="gradient" color="info" size="xs" container badgeContent={t('tripStops.suggest.moved')} />
                )}
              </ArgonBox>
            ))}
          </>
        )}
        {suggestion?.windowsIgnored && (
          <ArgonTypography variant="caption" color="secondary" display="block" mt={1}>
            {t('tripStops.suggest.windowsIgnored')}
          </ArgonTypography>
        )}
      </DialogContent>
      <DialogActions>
        <Button onClick={() => setOpen(false)} disabled={applying}>
          {t('generic.close')}
        </Button>
        {suggestion?.improved && (
          <Button onClick={apply} disabled={applying || isFetching} autoFocus>
            {t('tripStops.suggest.apply')}
          </Button>
        )}
      </DialogActions>
    </Dialog>
  );
}

export default StopOrderDialog;
