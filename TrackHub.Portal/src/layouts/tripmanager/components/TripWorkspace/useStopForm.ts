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
import useForm from 'controls/Dialogs/useForm';
import type { RoutePoint } from 'controls/Maps/core/mapTypes';
import { useAddTripStop, useUpdateTripStop } from 'queries/trips';
import type { TripDetail, TripStopDtoInput } from 'api/tripManagement/trips';
import {
  isStopCityWithinLimit,
  normalizeStopActivity,
  normalizeStopCity,
  STOP_CITY_MAX_LENGTH,
  toIso,
  toLocalInput,
} from '../../tripWriteForms';
import type { StopFormValues } from '../StopDialog';

/** Adds or edits a stop; its point may be placed by a click on the planner map. */
export function useStopForm(selectedTripId: string | null, detail: TripDetail | undefined) {
  const { t } = useTranslation();
  const addStop = useAddTripStop();
  const updateStop = useUpdateTripStop();
  const [stopOpen, setStopOpen] = useState(false);
  const [placing, setPlacing] = useState(false);
  const [stopValues, stopChange, setStopValues, setStopErrors, validateStop, stopErrors] = useForm<StopFormValues>({});

  const openStop = (tripStopId?: string) => {
    const existing = detail?.stops.find((stop) => stop.tripStopId === tripStopId);
    setStopValues(
      existing
        ? {
            tripStopId: existing.tripStopId,
            name: existing.name,
            address: existing.address,
            // Seeded from the stored value, NOT left blank for StopDialog to
            // re-resolve: the reverse-geocode effect only fires for a
            // coordinate pair it has not seen yet, so on a second edit of the
            // same stop it correctly stays silent — and a blank seed would then
            // save the locality away as null. `city` is the only place name the
            // anonymous customer snapshot may carry, so losing it
            // costs the customer their delivery's locality.
            city: existing.city ?? '',
            latitude: existing.latitude,
            longitude: existing.longitude,
            geofenceId: existing.geofenceId,
            arrivalRadiusMeters: existing.arrivalRadiusMeters,
            activity: normalizeStopActivity(existing.activity),
            plannedArrivalFrom: toLocalInput(existing.plannedArrivalFrom),
            plannedArrivalTo: toLocalInput(existing.plannedArrivalTo),
            requiresPod: existing.requiresPod,
            priority: existing.priority,
            observations: existing.observations,
          }
        : { arrivalRadiusMeters: 150, activity: 'Unload', priority: 0, requiresPod: false }
    );
    setStopErrors({});
    setPlacing(false);
    setStopOpen(true);
  };

  /** "Place on map" hides the dialog and arms the map's click handler. */
  const startPlacing = () => {
    setStopOpen(false);
    setPlacing(true);
  };

  const handleMapClick = (point: RoutePoint) => {
    setStopValues((previous) => ({
      ...previous,
      latitude: point.lat.toFixed(6),
      longitude: point.lng.toFixed(6),
      geofenceId: null,
      address: '',
    }));
    setPlacing(false);
    setStopOpen(true);
  };

  const saveStop = async () => {
    if (!selectedTripId) return;
    if (!validateStop(['name', 'latitude', 'longitude'])) return;
    // Mirror the backend's 200-char cap so an over-long locality is a field
    // message here rather than a 400 from the server.
    if (!isStopCityWithinLimit(stopValues.city)) {
      setStopErrors({ city: t('tripStops.cityTooLong', { max: STOP_CITY_MAX_LENGTH }) });
      return;
    }
    const payload: TripStopDtoInput = {
      name: stopValues.name as string,
      address: stopValues.address || null,
      city: normalizeStopCity(stopValues.city),
      latitude: Number(stopValues.latitude),
      longitude: Number(stopValues.longitude),
      geofenceId: stopValues.geofenceId || null,
      arrivalRadiusMeters: Number(stopValues.arrivalRadiusMeters) || 150,
      activity: normalizeStopActivity(stopValues.activity),
      plannedArrivalFrom: toIso(stopValues.plannedArrivalFrom),
      plannedArrivalTo: toIso(stopValues.plannedArrivalTo),
      requiresPod: !!stopValues.requiresPod,
      priority: Number(stopValues.priority) || 0,
      observations: stopValues.observations || null,
    };
    try {
      if (stopValues.tripStopId) {
        await updateStop.mutateAsync({ tripStopId: stopValues.tripStopId, stop: payload });
      } else {
        await addStop.mutateAsync({ tripId: selectedTripId, stop: payload });
      }
      setStopOpen(false);
    } catch {
      // Surfaced by the global toast.
    }
  };

  return {
    openStop,
    placing,
    handleMapClick,
    dialogProps: {
      open: stopOpen,
      setOpen: setStopOpen,
      handleSubmit: saveStop,
      handleCancel: () => setPlacing(false),
      values: stopValues,
      handleChange: stopChange,
      errors: stopErrors,
      onPlaceOnMap: startPlacing,
    },
  };
}
