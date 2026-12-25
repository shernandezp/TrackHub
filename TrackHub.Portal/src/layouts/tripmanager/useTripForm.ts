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
import useForm from 'controls/Dialogs/useForm';
import { useAddTripStop, useCreateTrip, useTrips, useUpdateTrip } from 'queries/trips';
import { notifyApiError } from 'api/core/errors';
import { getTripDetail } from 'api/tripManagement/trips';
import type { TripDetail, TripDtoInput, TripListFilters } from 'api/tripManagement/trips';
import {
  buildStopPayloadFromDestination,
  DEFAULT_ARRIVAL_RADIUS_METERS,
  destinationsFromStops,
  returnToOriginStop,
  toIso,
  toLocalInput,
} from './tripWriteForms';
import type { TripDestinationDraft } from './tripWriteForms';
import type { TripFormValues } from './components/TripDialog';

/**
 * A stable reference so the query key never churns; 50 recent trips is plenty for a dispatcher
 * re-running known routes.
 */
const COPY_SOURCE_FILTERS: TripListFilters = { take: 50 };

interface UseTripFormOptions {
  detail: TripDetail | undefined;
  onCreated: (tripId: string) => void;
}

/** Creates or edits a trip: the header and its queued destinations. */
export function useTripForm({ detail, onCreated }: UseTripFormOptions) {
  const { t } = useTranslation();
  const createTrip = useCreateTrip();
  const updateTrip = useUpdateTrip();
  const addStop = useAddTripStop();

  const [tripOpen, setTripOpen] = useState(false);
  const [tripValues, tripChange, setTripValues, setTripErrors, validateTrip, tripErrors] = useForm<TripFormValues>({});
  // Destinations queued in the create dialog; they become stops right after the
  // trip header is created (the create command owns only the header).
  const [tripDestinations, setTripDestinations] = useState<TripDestinationDraft[]>([]);

  // Reusable-route feed for the create dialog, fetched only while it is open.
  const copySourcesQuery = useTrips(COPY_SOURCE_FILTERS, {
    enabled: tripOpen && !tripValues.tripId,
  });
  const copySources = useMemo(() => copySourcesQuery.data?.items ?? [], [copySourcesQuery.data]);

  const applyTripTemplate = async (sourceTripId: string) => {
    try {
      const source = await getTripDetail(sourceTripId);
      const template = destinationsFromStops(source.stops, source.trip.originLatitude, source.trip.originLongitude);
      setTripValues((previous) => ({
        ...previous,
        originName: source.trip.originName,
        originLatitude: source.trip.originLatitude,
        originLongitude: source.trip.originLongitude,
        originGeofenceId: template.originGeofenceId,
        originPoiId: null,
        tollVehicleClass: source.trip.tollVehicleClass ?? previous.tollVehicleClass,
        tripType: template.tripType,
      }));
      setTripDestinations(template.destinations);
    } catch (error) {
      notifyApiError(error);
    }
  };

  const openTrip = (edit = false) => {
    if (edit && detail) {
      setTripValues({
        tripId: detail.trip.tripId,
        lastModified: detail.trip.lastModified,
        code: detail.trip.code,
        transporterId: detail.trip.transporterId,
        staffId: detail.trip.staffId ?? '',
        externalReference: detail.trip.externalReference,
        customerName: detail.trip.customerName,
        originName: detail.trip.originName,
        originLatitude: detail.trip.originLatitude,
        originLongitude: detail.trip.originLongitude,
        // Seeded from the STORED column: leaving it
        // blank would save the trip back with its geofence link dropped, and the
        // origin would silently fall from the plant's real shape to a 150 m circle.
        originGeofenceId: detail.trip.originGeofenceId,
        plannedStartAt: toLocalInput(detail.trip.plannedStartAt),
        plannedEndAt: toLocalInput(detail.trip.plannedEndAt),
        notes: detail.trip.notes,
        tollVehicleClass: detail.trip.tollVehicleClass,
      });
    } else {
      setTripValues({
        plannedStartAt: toLocalInput(new Date().toISOString()),
        tripType: 'single',
      });
    }
    setTripDestinations([]);
    setTripErrors({});
    setTripOpen(true);
  };

  const saveTrip = async () => {
    // A new trip may leave the code empty; the server then assigns the next one.
    const creating = !tripValues.tripId;
    if (!validateTrip([...(creating ? [] : ['code']), 'transporterId', 'originName', 'plannedStartAt'])) {
      return;
    }
    const tripType = tripValues.tripType ?? 'single';
    // Places, not fields: the origin must have been PICKED (geofence or POI),
    // and a new trip is a route — it needs at least one destination. Extra stop
    // detail (arrival windows, POD flags, reordering) belongs to the planner.
    const originLatitude = Number(tripValues.originLatitude);
    const originLongitude = Number(tripValues.originLongitude);
    const hasOrigin =
      Number.isFinite(originLatitude) &&
      Number.isFinite(originLongitude) &&
      (originLatitude !== 0 || originLongitude !== 0);
    const placementErrors: Record<string, string> = {};
    if (!hasOrigin) {
      placementErrors.origin = t('trips.origin.required');
    }
    if (creating && tripDestinations.length === 0) {
      placementErrors.destinations = t('trips.destinations.required');
    }
    if (creating && tripType === 'single' && tripDestinations.length > 1) {
      placementErrors.destinations = t('trips.destinations.singleLimit');
    }
    if (Object.keys(placementErrors).length > 0) {
      setTripErrors(placementErrors);
      return;
    }
    const payload: TripDtoInput = {
      code: (tripValues.code ?? '').trim(),
      transporterId: tripValues.transporterId as string,
      staffId: tripValues.staffId || null,
      serviceOrderId: tripValues.serviceOrderId || null,
      externalReference: tripValues.externalReference || null,
      customerName: tripValues.customerName || null,
      originName: tripValues.originName as string,
      originLatitude: Number(tripValues.originLatitude),
      originLongitude: Number(tripValues.originLongitude),
      originGeofenceId: tripValues.originGeofenceId || null,
      originRadiusMeters: DEFAULT_ARRIVAL_RADIUS_METERS,
      plannedStartAt: toIso(tripValues.plannedStartAt) as string,
      plannedEndAt: toIso(tripValues.plannedEndAt),
      notes: tripValues.notes || null,
      tollVehicleClass: tripValues.tollVehicleClass || null,
    };
    try {
      if (tripValues.tripId) {
        await updateTrip.mutateAsync({
          tripId: tripValues.tripId,
          trip: payload,
          expectedLastModified: tripValues.lastModified,
        });
      } else {
        const created = await createTrip.mutateAsync(payload);
        // The queued destinations become stops one by one, in list order; a
        // round trip closes with an auto-appended return stop at the origin.
        // A failed stop surfaces in the global toast but does not abandon the
        // rest — the trip gets selected either way, so the planner shows
        // exactly what landed.
        const queued = [...tripDestinations];
        if (tripType === 'round') {
          queued.push(
            returnToOriginStop(
              payload.originName,
              payload.originLatitude,
              payload.originLongitude,
              tripValues.originGeofenceId
            )
          );
        }
        for (const destination of queued) {
          await addStop
            .mutateAsync({
              tripId: created.tripId,
              stop: buildStopPayloadFromDestination(destination),
            })
            .catch(() => undefined);
        }
        onCreated(created.tripId);
      }
      setTripOpen(false);
    } catch {
      // A duplicate code (TRIP_DUPLICATE_CODE) or a validation failure is shown
      // in the global toast; keep the dialog open so the entry is not lost.
    }
  };

  return {
    openTrip,
    dialogProps: {
      open: tripOpen,
      setOpen: setTripOpen,
      handleSubmit: saveTrip,
      values: tripValues,
      handleChange: tripChange,
      errors: tripErrors,
      destinations: tripDestinations,
      setDestinations: setTripDestinations,
      copySources,
      onCopyFrom: applyTripTemplate,
    },
  };
}
