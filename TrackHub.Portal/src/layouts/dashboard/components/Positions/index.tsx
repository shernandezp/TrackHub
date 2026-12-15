/**
* Copyright (c) 2025 Sergio Hernandez. All rights reserved.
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

import { useState, useEffect, useContext, useMemo, useRef } from 'react';
import Grid from "@mui/material/Grid";
import ToggleButton from '@mui/material/ToggleButton';
import ToggleButtonGroup from '@mui/material/ToggleButtonGroup';
import Icon from "@mui/material/Icon";
import ArgonBox from "components/ArgonBox";
import ArgonButton from "components/ArgonButton";
import ArgonTypography from "components/ArgonTypography";
import FilterNavbar from 'controls/Navbars/FilterNavbar';
import TripList from "layouts/dashboard/components/TripList";
import TripsMap from "layouts/dashboard/components/TripsMap";
import PlaybackControls from "layouts/dashboard/components/Positions/PlaybackControls";
import { useQueryClient } from '@tanstack/react-query';
import { getTripsByTransporter } from 'api/router/router';
import type { Trip, PositionSourceType } from 'api/router/router';
import { routerKeys } from 'queries/router';
import { useTransportersByUser } from 'queries/transporters';
import SearchSelect from 'edition/SearchSelect';
import { useUserTransporterOptions } from 'edition/pickerOptions';
import { unitOptionLabel } from 'controls/UnitOnlineDot';
import { useFeatures } from 'context/features';
import useForm from 'controls/Dialogs/useForm';
import { buildTimeline, usePlayback } from 'layouts/dashboard/utils/playback';
import type { TripPoint } from 'layouts/dashboard/utils/playback';
import { TRIP_TYPE } from 'controls/Maps/core/mapTypes';
import { downloadCsv, sanitizeFileNamePart } from 'utils/csvUtils';
import { LoadingContext } from 'LoadingContext';
import { useTranslation } from 'react-i18next';
import { useAuth } from "AuthContext";
import { useArgonController } from 'context';
import type { AccountSettings } from 'api/manager/settings';
import type { Geofence } from 'api/geofencing/geofencing';

const POSITION_HISTORY_FEATURE_KEY = 'gps.positionHistory';

interface PositionsFormValues {
  selectedItem?: string;
  startDate?: string;
  endDate?: string;
  [key: string]: string | undefined;
}


/** The query parameters of the currently loaded trip set (for CSV export). */
interface LoadedQuery {
  transporterId?: string;
  transporterName?: string;
  from?: string;
  to?: string;
  source: PositionSourceType;
}

interface PositionsProps {
  settings: AccountSettings;
  showGeofence?: boolean;
  geofences: Geofence[];
}

function Positions({ settings, showGeofence, geofences }: PositionsProps) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const { setLoading } = useContext(LoadingContext);
  const { isAuthenticated } = useAuth();
  const [controller] = useArgonController();
  const { darkMode } = controller;
  const [trips, setTrips] = useState<Trip[]>([]);
  const [selectedTrip, setSelectedTrip] = useState<string | null>(null);
  // Read from the shell's account-context bootstrap: asking Manager for `accountFeatures` here
  // would need AccountFeatures/Read, which the User role does not hold.
  const { isFeatureEnabled } = useFeatures();
  const historyEnabled = isFeatureEnabled(POSITION_HISTORY_FEATURE_KEY);
  const [source, setSource] = useState<PositionSourceType>('PROVIDER');
  const [loadedQuery, setLoadedQuery] = useState<LoadedQuery | null>(null);
  const [values, handleChange, setValues, setErrors, validate, errors] = useForm<PositionsFormValues>({});

  const [selectedLabel, setSelectedLabel] = useState<string | null>(null);
  const firstTransporterQuery = useTransportersByUser({ skip: 0, take: 1 }, { enabled: isAuthenticated });
  const defaultSelectionSetRef = useRef(false);

  useEffect(() => {
    setLoading(firstTransporterQuery.isFetching);
  }, [firstTransporterQuery.isFetching, setLoading]);

  useEffect(() => {
    if (firstTransporterQuery.isSuccess && !defaultSelectionSetRef.current) {
      const first = firstTransporterQuery.data?.items[0];
      setValues({ selectedItem: first?.transporterId ?? '' });
      setSelectedLabel(first?.name ?? null);
      defaultSelectionSetRef.current = true;
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [firstTransporterQuery.isSuccess, firstTransporterQuery.data]);

  const fetchPositions = async () => {
    setLoading(true);
    const usedSource: PositionSourceType = historyEnabled ? source : 'PROVIDER';
    let result: Trip[] = [];
    try {
      // The required-fields validation gate guarantees these are set before we
      // reach here (see handleSearch).
      result = await queryClient.fetchQuery({
        queryKey: routerKeys.trips(values.selectedItem!, values.startDate!, values.endDate!, usedSource),
        queryFn: ({ signal }) =>
          getTripsByTransporter(values.selectedItem!, values.startDate!, values.endDate!, usedSource, { signal }),
        staleTime: 0,
      });
    } catch {
      // Failure is surfaced by the global toast; fall back to an empty result.
      result = [];
    }
    setTrips(result);
    setLoadedQuery({
      transporterId: values.selectedItem,
      transporterName: selectedLabel ?? undefined,
      from: values.startDate,
      to: values.endDate,
      source: usedSource
    });
    setSelectedTrip(null);
    setErrors({});
    setLoading(false);
  };

  const handleSelected = (selected: string | null) => {
    setSelectedTrip(selected);
  };

  const handleSearch = async () => {
    if (validate(['startDate', 'endDate', 'selectedItem'])) {
      await fetchPositions();
    }
  };

  const handleExport = () => {
    if (trips.length === 0 || !loadedQuery) return;
    const transporterName = loadedQuery.transporterName ?? loadedQuery.transporterId;
    const headers = [
      t('replay.exportTransporter'),
      t('replay.exportTrip'),
      t('replay.exportTimestamp'),
      t('replay.exportLatitude'),
      t('replay.exportLongitude'),
      t('replay.exportSpeed')
    ];
    // No Address column: the backend's TripPointVm carries no address (only live positions do).
    // Every segment starts on the point the previous one ended with, and a no-data
    // segment has no points of its own, so both are left out to list each position once.
    const rows = trips.flatMap((trip, index) => (trip.type === TRIP_TYPE.noData ? [] : (trip.points || []).slice(index > 0 && trips[index - 1].type !== TRIP_TYPE.noData ? 1 : 0)).map(point => [
      transporterName,
      trip.tripId,
      point.deviceDateTime,
      point.latitude,
      point.longitude,
      point.speed
    ]));
    const filename = [
      'replay',
      sanitizeFileNamePart(transporterName),
      loadedQuery.source,
      sanitizeFileNamePart(loadedQuery.from),
      sanitizeFileNamePart(loadedQuery.to)
    ].filter(Boolean).join('_');
    downloadCsv(`${filename}.csv`, headers, rows);
  };

  const selectedTripPoints = useMemo<TripPoint[] | null>(() => {
    if (!selectedTrip) return null;
    const trip = trips.find(item => item.tripId === selectedTrip);
    return trip?.type === TRIP_TYPE.moving ? trip.points : null;
  }, [selectedTrip, trips]);

  const playback = usePlayback(selectedTripPoints);
  const timeline = useMemo(() => buildTimeline(selectedTripPoints), [selectedTripPoints]);
  const showPlayback = !!selectedTrip && playback.hasTimeline;
  // The playback card takes its height out of the map so the tab still fits the viewport.
  const mapHeight = showPlayback ? 'max(280px, calc(100vh - 424px))' : 'max(360px, calc(100vh - 200px))';

  return (
    <ArgonBox>
      <FilterNavbar
        picker={
          <SearchSelect
            id="selectedItem"
            label={t('filters.transporter')}
            value={values.selectedItem || null}
            valueLabel={selectedLabel}
            onChange={(option) => {
              setSelectedLabel(option?.label ?? null);
              handleChange({ target: { name: 'selectedItem', value: option?.value ?? '' } });
            }}
            useOptions={useUserTransporterOptions}
            renderOptionLabel={unitOptionLabel}
            errorMsg={errors.selectedItem}
          />
        }
        values={values}
        handleChange={handleChange}
        errors={errors}
        handleSearch={handleSearch}
      >
        {historyEnabled && (
          <>
            <ArgonTypography variant="caption" color="secondary">
              {t('replay.source')}
            </ArgonTypography>
            <ToggleButtonGroup
              size="small"
              exclusive
              value={source}
              aria-label={t('replay.source')}
              onChange={(_event, value: PositionSourceType | null) => value && setSource(value)}
              sx={{ '& .MuiToggleButton-root': { textTransform: 'none', py: 0.75 } }}>
              <ToggleButton value="PROVIDER">{t('replay.sourceProvider')}</ToggleButton>
              <ToggleButton value="STORED">{t('replay.sourceTrackHub')}</ToggleButton>
            </ToggleButtonGroup>
          </>
        )}
        <ArgonButton
          variant="outlined"
          color="dark"
          disabled={trips.length === 0}
          onClick={handleExport}>
          <Icon>download</Icon>&nbsp;{t('replay.export')}
        </ArgonButton>
      </FilterNavbar>
      <Grid container spacing={3}>
        <Grid size={{xs: 12, lg:9}}>
          <TripsMap
            mapType={settings.maps as 'OSM' | 'Google'}
            mapKey={settings.mapsKey}
            trips={trips}
            selectedTrip={selectedTrip}
            geofences={geofences}
            showGeofence={showGeofence}
            handleSelected={handleSelected}
            playbackPosition={selectedTrip ? playback.position : null}
            darkMode={darkMode}
            height={mapHeight}/>
          {showPlayback && (
            <PlaybackControls
              playing={playback.playing}
              toggle={playback.toggle}
              speed={playback.speed}
              setSpeed={playback.setSpeed}
              progress={playback.progress}
              seek={playback.seek}
              timeline={timeline}
            />
          )}
        </Grid>
        <Grid size={{xs:12, lg:3}}>
          <TripList
            trips={trips}
            filters={values}
            selectedTrip={selectedTrip}
            handleSelected={handleSelected}
            maxHeight="calc(100vh - 200px)"/>
        </Grid>
      </Grid>
    </ArgonBox>
  );
}

export default Positions;
