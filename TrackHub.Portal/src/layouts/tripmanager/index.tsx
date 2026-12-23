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

import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import Grid from '@mui/material/Grid';
import Icon from '@mui/material/Icon';
import Tabs from '@mui/material/Tabs';
import Tab from '@mui/material/Tab';
import DashboardLayout from 'controls/LayoutContainers/DashboardLayout';
import DashboardNavbar from 'controls/Navbars/DashboardNavbar';
import Footer from 'controls/Footer';
import Table from 'controls/Tables/Table';
import { useColumnChoice } from 'controls/Tables/useColumnChoice';
import CompactSelect from 'controls/Selects/CompactSelect';
import ConfirmDialog from 'controls/Dialogs/ConfirmDialog';
import FormDialog from 'controls/Dialogs/FormDialog';
import CustomTextField from 'controls/Dialogs/CustomTextField';
import { filterRowSx } from 'controls/Dialogs/fieldStyles';
import CustomCheckbox from 'controls/Dialogs/CustomCheckbox';
import useForm from 'controls/Dialogs/useForm';
import { Name, Description } from 'controls/Tables/components/tableComponents';
import ArgonBox from 'components/ArgonBox';
import ArgonBadge from 'components/ArgonBadge';
import ArgonButton from 'components/ArgonButton';
import ServerPagination from 'controls/Tables/ServerPagination';
import { useInitialView } from 'utils/useInitialView';
import ArgonTypography from 'components/ArgonTypography';
import { useArgonController } from 'context';
import { usePermissions } from 'context/permissions';
import { PermissionResources, PermissionActions } from 'constants/permissions';
import { useAccountByUser } from 'queries/accounts';
import { useTransporterLookupByUser } from 'queries/transporters';
import { useStaffNames, useStaffSearchOptions } from 'queries/staff';
import SearchSelect from 'edition/SearchSelect';
import type { SearchOption } from 'edition/SearchSelect';
import { useUserTransporterOptions } from 'edition/pickerOptions';
import { usePointOfInterestLookup } from 'queries/pointsOfInterest';
import { useAllGeofences } from 'queries/geofences';
import {
  useTrips,
  useTripDetail,
  useCreateTrip,
  useUpdateTrip,
  useDeleteTrip,
  useAssignTrip,
  usePlanTripRoute,
  useTripLifecycle,
  useAddTripStop,
  useUpdateTripStop,
  useRemoveTripStop,
  useReorderTripStops,
  useStopProgress,
  useTollVehicleClasses,
  useCreateDelivery,
  useUpdateDelivery,
  useUpdateDeliveryOutcome,
  useDeleteDelivery,
  useRecordProofOfDelivery,
  useDeclareTripInTransit,
} from 'queries/trips';
import { useUploadDocument, useRefreshDocument } from 'queries/documents';
import { getAccountSettings } from 'api/manager/settings';
import { useFeatures } from 'context/features';
import { isTransportFailure, notifyApiError } from 'api/core/errors';
import { formatDateTime } from 'utils/dateUtils';
import { formatDateTimeToMinute } from 'utils/dateUtils';
import { MAP_PROVIDERS } from 'controls/Maps/core/MapProviderContext';
import type { MapProvider } from 'controls/Maps/core/MapProviderContext';
import type { RoutePoint } from 'controls/Maps/core/mapTypes';
import { getTripDetail } from 'api/tripManagement/trips';
import type {
  TripListFilters,
  TripStopDtoInput,
  TripDtoInput,
  TripDelivery,
  Trip,
} from 'api/tripManagement/trips';
import {
  toIso,
  toLocalInput,
  newClientEventId,
  buildDeliveryPayload,
  buildPodPayload,
  buildStopPayloadFromDestination,
  DEFAULT_ARRIVAL_RADIUS_METERS,
  deriveTripType,
  destinationsFromStops,
  podDocumentFields,
  normalizeStopCity,
  isStopCityWithinLimit,
  returnToOriginStop,
  normalizeStopActivity,
  STOP_CITY_MAX_LENGTH,
  TRIP_EXCEPTIONS,
  DELIVERY_REQUIRED_FIELDS,
  POD_REQUIRED_FIELDS,
} from './tripWriteForms';
import { useAccountCalendar } from 'context/account';
import type {
  DeliveryFormValues,
  DeliveryStatus,
  PodAttachment,
  PodFormValues,
  TripDestinationDraft,
} from './tripWriteForms';
import TripDialog from './components/TripDialog';
import type { TripFormValues } from './components/TripDialog';
import StopDialog from './components/StopDialog';
import type { StopFormValues } from './components/StopDialog';
import RoutePlanner, { DEFAULT_CORRIDOR_METERS } from './components/RoutePlanner';
import TollPanel from './components/TollPanel';
import AssignmentPanel from './components/AssignmentPanel';
import ShareDialog from './components/ShareDialog';
import TripDetail from './components/TripDetail';
import DeliveryDialog from './components/DeliveryDialog';
import DeliveryOutcomeDialog from './components/DeliveryOutcomeDialog';
import PodDialog from './components/PodDialog';
import TripImportDialog from './components/TripImportDialog';
import { useDebouncedValue } from 'utils/useDebouncedValue';
import UnitOnlineDot, { unitOptionLabel } from 'controls/UnitOnlineDot';
import { usePageSize } from 'controls/Tables/pageSize';
import { useServerSort } from 'controls/Tables/useServerSort';

const PAGE_SIZE = 10;
const ALL = 'all';

/**
 * A stable reference so the query key never churns; 50 recent trips is plenty for a dispatcher
 * re-running known routes.
 */
const COPY_SOURCE_FILTERS: TripListFilters = { take: 50 };
const TRIP_STATUSES = ['Created', 'InProgress', 'Paused', 'Completed', 'Cancelled', 'Aborted'] as const;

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

/**
 * The board is SERVER-paged and server-filtered: group visibility, feature gating and paging all
 * stay on the server side.
 */
function TripManager() {
  const pageSize = usePageSize(PAGE_SIZE);
  const { t } = useTranslation();
  const [controller] = useArgonController();
  const { darkMode } = controller;

  const [mapSettings, setMapSettings] = useState<{ maps: MapProvider; mapsKey: string | null }>({
    maps: MAP_PROVIDERS.OSM,
    mapsKey: null,
  });
  useEffect(() => {
    getAccountSettings()
      .then((settings) =>
        setMapSettings({
          maps: settings.maps === MAP_PROVIDERS.GOOGLE ? MAP_PROVIDERS.GOOGLE : MAP_PROVIDERS.OSM,
          mapsKey: settings.mapsKey,
        })
      )
      .catch(notifyApiError);
  }, []);

  const [page, setPage] = useState(0);
  const [status, setStatus] = useState<string>(ALL);
  const [exception, setException] = useState<string>(useInitialView(TRIP_EXCEPTIONS) ?? ALL); // a link can open on one exception
  const [transporterFilter, setTransporterFilter] = useState<SearchOption | null>(null);
  const [staffFilter, setStaffFilter] = useState<SearchOption | null>(null);
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  // The query waits for typing to stop; wired straight through, each keystroke issued a full-page read.
  const [searchDraft, setSearchDraft] = useState('');
  const search = useDebouncedValue(searchDraft);

  // A narrower search can leave the current page past the end of the new result set.
  useEffect(() => { setPage(0); }, [search]);

  const calendar = useAccountCalendar();
  const resetToFirstPage = useCallback(() => setPage(0), []);
  const sort = useServerSort(resetToFirstPage);
  const filters = useMemo<TripListFilters>(
    () => ({
      statuses: status === ALL ? null : [status],
      from: calendar.dayStartIso(from),
      to: calendar.dayEndIso(to),
      transporterId: transporterFilter?.value ?? null,
      staffId: staffFilter?.value ?? null,
      search: search.trim() || null,
      exception: exception === ALL ? null : exception,
      skip: page * pageSize,
      take: pageSize,
      sortBy: sort.by,
      sortDescending: sort.descending,
    }),
    [calendar, status, from, to, transporterFilter, staffFilter, search, page, pageSize, exception, sort.by, sort.descending]
  );

  const accountQuery = useAccountByUser();
  const accountId = accountQuery.data?.accountId;
  // Names the units on the board, the assignment panel and the trip dialog; the unit pickers search the server.
  const transportersQuery = useTransporterLookupByUser();
  const transporters = useMemo(() => transportersQuery.data ?? [], [transportersQuery.data]);
  // The POI lookup carries the pin colour and the popup's type/description/address
  // that RoutePlanner renders, so the picker feed is enough — no full drain.
  const poisQuery = usePointOfInterestLookup();
  const pois = useMemo(() => poisQuery.data ?? [], [poisQuery.data]);
  const vehicleClassesQuery = useTollVehicleClasses();
  const vehicleClasses = useMemo(
    () => vehicleClassesQuery.data ?? [],
    [vehicleClassesQuery.data]
  );

  const tripsQuery = useTrips(filters);
  const trips = useMemo(() => tripsQuery.data?.items ?? [], [tripsQuery.data]);
  const totalCount = tripsQuery.data?.totalCount ?? 0;

  // Names and ids only, under Trips/Read: the ids on the board resolve their names even for staff
  // since deactivated. The pickers search the server.
  const tripStaffIds = useMemo(
    () => Array.from(new Set(trips.map((trip) => trip.staffId).filter((id): id is string => !!id))),
    [trips]
  );
  const staffNamesQuery = useStaffNames(tripStaffIds);
  const staff = useMemo(() => staffNamesQuery.data ?? [], [staffNamesQuery.data]);

  const [selectedTripId, setSelectedTripId] = useState<string | null>(null);

  // Reset to the first tab when the dispatcher picks a different trip: leaving it
  // on, say, POD would open the next trip on a panel that is usually empty and
  // says nothing about why that trip was selected.
  const [workspaceTab, setWorkspaceTab] = useState<WorkspaceTab>('route');
  useEffect(() => setWorkspaceTab('route'), [selectedTripId]);
  const detailQuery = useTripDetail(selectedTripId);
  const detail = detailQuery.data;

  // Trips/Delete is NOT in the default User role matrix (the dispatcher creates and
  // runs trips; retiring one is a Manager action), so the three destructive controls
  // on this screen are permission-gated rather than always rendered. A user elevated
  // by a policy that grants Trips/Delete sees them.
  const { can } = usePermissions();
  const canDeleteTrips = can(PermissionResources.Trips, PermissionActions.Delete);

  const createTrip = useCreateTrip();
  const updateTrip = useUpdateTrip();
  const deleteTrip = useDeleteTrip();
  const assignTrip = useAssignTrip();
  const planRoute = usePlanTripRoute();
  const lifecycle = useTripLifecycle();
  const addStop = useAddTripStop();
  const updateStop = useUpdateTripStop();
  const removeStop = useRemoveTripStop();
  const reorderStops = useReorderTripStops();
  const stopProgress = useStopProgress();
  const createDelivery = useCreateDelivery();
  const updateDelivery = useUpdateDelivery();
  const updateDeliveryOutcome = useUpdateDeliveryOutcome();
  const deleteDelivery = useDeleteDelivery();
  const recordPod = useRecordProofOfDelivery();
  const uploadDocument = useUploadDocument();
  const refreshDocument = useRefreshDocument();

  const [tripOpen, setTripOpen] = useState(false);
  const [tripValues, tripChange, setTripValues, setTripErrors, validateTrip, tripErrors] =
    useForm<TripFormValues>({});
  // Destinations queued in the create dialog; they become stops right after the
  // trip header is created (the create command owns only the header).
  const [tripDestinations, setTripDestinations] = useState<TripDestinationDraft[]>([]);

  // Reusable-route feed for the create dialog, fetched only while it is open.
  const copySourcesQuery = useTrips(COPY_SOURCE_FILTERS, {
    enabled: tripOpen && !tripValues.tripId,
  });
  const copySources = useMemo(
    () => copySourcesQuery.data?.items ?? [],
    [copySourcesQuery.data]
  );

  const applyTripTemplate = async (sourceTripId: string) => {
    try {
      const source = await getTripDetail(sourceTripId);
      const template = destinationsFromStops(
        source.stops,
        source.trip.originLatitude,
        source.trip.originLongitude
      );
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
        setSelectedTripId(created.tripId);
      }
      setTripOpen(false);
    } catch {
      // A duplicate code (TRIP_DUPLICATE_CODE) or a validation failure is shown
      // in the global toast; keep the dialog open so the entry is not lost.
    }
  };

  const [stopOpen, setStopOpen] = useState(false);
  const { isFeatureEnabled } = useFeatures();
  const geofencesQuery = useAllGeofences(
    { active: true },
    { enabled: (tripOpen || stopOpen) && isFeatureEnabled('geofencing') }
  );
  const geofences = useMemo(() => geofencesQuery.data ?? [], [geofencesQuery.data]);
  const [placing, setPlacing] = useState(false);
  const [stopValues, stopChange, setStopValues, setStopErrors, validateStop, stopErrors] =
    useForm<StopFormValues>({});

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

  const stopLabel = (tripStopId?: string | null): string => {
    const stop = detail?.stops.find((candidate) => candidate.tripStopId === tripStopId);
    return stop ? `${stop.sequence}. ${stop.name}` : '';
  };

  const [deliveryOpen, setDeliveryOpen] = useState(false);
  const [
    deliveryValues,
    deliveryChange,
    setDeliveryValues,
    setDeliveryErrors,
    validateDelivery,
    deliveryErrors,
  ] = useForm<DeliveryFormValues>({});

  const openDelivery = (tripStopId: string, delivery?: TripDelivery) => {
    setDeliveryValues(
      delivery
        ? {
            deliveryId: delivery.deliveryId,
            tripStopId: delivery.tripStopId,
            reference: delivery.reference,
            clientName: delivery.clientName,
            branchName: delivery.branchName,
            productsSummary: delivery.productsSummary,
            observations: delivery.observations,
            sequenceIndex: delivery.sequenceIndex,
          }
        : { tripStopId, sequenceIndex: 0 }
    );
    setDeliveryErrors({});
    setDeliveryOpen(true);
  };

  const saveDelivery = async () => {
    if (!validateDelivery(DELIVERY_REQUIRED_FIELDS)) return;
    const payload = buildDeliveryPayload(deliveryValues);
    try {
      if (deliveryValues.deliveryId) {
        await updateDelivery.mutateAsync({ deliveryId: deliveryValues.deliveryId, delivery: payload });
      } else {
        await createDelivery.mutateAsync({
          tripStopId: deliveryValues.tripStopId as string,
          delivery: payload,
        });
      }
      setDeliveryOpen(false);
    } catch {
      // Surfaced by the global toast; the dialog stays open so nothing is lost.
    }
  };

  const [outcomeDelivery, setOutcomeDelivery] = useState<TripDelivery | null>(null);
  const [outcomeStatus, setOutcomeStatus] = useState<DeliveryStatus>('Delivered');
  const [outcomeObservations, setOutcomeObservations] = useState('');
  // Minted once per outcome attempt and REUSED on retry: the command is
  // idempotent on this id, and a fresh id per attempt would defeat that.
  const [outcomeEventId, setOutcomeEventId] = useState('');

  const openOutcome = (delivery: TripDelivery) => {
    setOutcomeDelivery(delivery);
    setOutcomeStatus((delivery.status as DeliveryStatus) ?? 'Delivered');
    setOutcomeObservations(delivery.observations ?? '');
    setOutcomeEventId(newClientEventId());
  };

  const saveOutcome = async () => {
    if (!selectedTripId || !outcomeDelivery) return;
    try {
      await updateDeliveryOutcome.mutateAsync({
        tripId: selectedTripId,
        deliveryId: outcomeDelivery.deliveryId,
        status: outcomeStatus,
        observations: outcomeObservations.trim() || null,
        clientEventId: outcomeEventId,
      });
      setOutcomeDelivery(null);
    } catch {
      // Keep the dialog — and the SAME clientEventId — open for a retry.
    }
  };

  const [deleteDeliveryTarget, setDeleteDeliveryTarget] = useState<TripDelivery | null>(null);

  const [podOpen, setPodOpen] = useState(false);
  const [podValues, podChange, setPodValues, setPodErrors, validatePod, podErrors] =
    useForm<PodFormValues>({});
  const [podAttachments, setPodAttachments] = useState<PodAttachment[]>([]);
  // Same idempotency contract as the outcome command, on (tripStopId, clientEventId).
  const [podEventId, setPodEventId] = useState('');

  const openPod = (tripStopId: string) => {
    setPodValues({
      tripStopId,
      deliveryId: '',
      capturedAt: toLocalInput(new Date().toISOString()),
    });
    setPodErrors({});
    setPodAttachments([]);
    setPodEventId(newClientEventId());
    setPodOpen(true);
  };

  /**
   * POD evidence is uploaded through the existing document endpoint and linked by id. The
   * document is owned by the trip's transporter.
   */
  const uploadPodFiles = async (files: File[]) => {
    if (!accountId || !detail) return;
    for (const file of files) {
      try {
        const uploaded = await uploadDocument.mutateAsync({
          file,
          fields: podDocumentFields(accountId, detail.trip.transporterId, file.name),
        });
        setPodAttachments((previous) => [
          ...previous,
          {
            documentId: uploaded.documentId,
            fileName: uploaded.fileName,
            scanStatus: uploaded.scanStatus,
          },
        ]);
      } catch {
        // Surfaced by the global toast; the remaining files still upload.
      }
    }
  };

  /** Re-reads the scan verdict — an upload starts `Pending` and turns `Clean`. */
  const refreshPodAttachment = async (documentId: string) => {
    try {
      const document = await refreshDocument.mutateAsync(documentId);
      setPodAttachments((previous) =>
        previous.map((attachment) =>
          attachment.documentId === documentId
            ? { ...attachment, scanStatus: document.scanStatus }
            : attachment
        )
      );
    } catch {
      // Surfaced by the global toast.
    }
  };

  const savePod = async () => {
    if (!selectedTripId) return;
    if (!validatePod(POD_REQUIRED_FIELDS)) return;
    try {
      await recordPod.mutateAsync({
        tripId: selectedTripId,
        proofOfDelivery: buildPodPayload(podValues, podAttachments, podEventId),
      });
      setPodOpen(false);
    } catch {
      // POD_DOCUMENT_NOT_CLEAN and the rest surface in the global toast. The
      // dialog — and the clientEventId — survive so a retry stays idempotent.
    }
  };

  const [importOpen, setImportOpen] = useState(false);

  const [confirmDelete, setConfirmDelete] = useState(false);
  const [reasonAction, setReasonAction] = useState<'cancel' | 'abort' | null>(null);
  const [reason, setReason] = useState('');
  const [completeOpen, setCompleteOpen] = useState(false);
  const [forceComplete, setForceComplete] = useState(false);
  const [overrideOpen, setOverrideOpen] = useState(false);
  const [inTransitOpen, setInTransitOpen] = useState(false);
  const [inTransitStartedAt, setInTransitStartedAt] = useState('');
  const declareInTransit = useDeclareTripInTransit();
  const [skipStopId, setSkipStopId] = useState<string | null>(null);
  const [skipReason, setSkipReason] = useState('');
  const [skipEventId, setSkipEventId] = useState('');
  // Arrive and depart reuse one clientEventId until the attempt succeeds, so a retry stays idempotent.
  const stopAttempt = useRef<{ key: string; clientEventId: string; occurredAt: string } | null>(null);
  const [shareOpen, setShareOpen] = useState(false);

  const runLifecycle = (action: 'start' | 'pause' | 'resume') => {
    if (!selectedTripId || lifecycle.isPending) return;
    lifecycle.mutate({ action, tripId: selectedTripId });
  };

  const handleStopAction = (action: 'arrive' | 'depart' | 'skip', tripStopId: string) => {
    if (!selectedTripId) return;
    if (action === 'skip') {
      setSkipStopId(tripStopId);
      setSkipReason('');
      setSkipEventId(newClientEventId());
      return;
    }
    if (stopProgress.isPending) return;
    const key = `${action}:${tripStopId}`;
    if (stopAttempt.current?.key !== key) {
      stopAttempt.current = { key, clientEventId: newClientEventId(), occurredAt: new Date().toISOString() };
    }
    const { clientEventId, occurredAt } = stopAttempt.current;
    stopProgress.mutate(
      { action, tripId: selectedTripId, tripStopId, occurredAt, clientEventId },
      {
        // Only a lost request is retried with the same id and time; an answered one starts afresh.
        onSettled: (_data, error) => {
          if (!error || !isTransportFailure(error)) stopAttempt.current = null;
        },
      }
    );
  };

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

  const statusColor = (value: string) =>
    value === 'InProgress'
      ? 'info'
      : value === 'Completed'
        ? 'success'
        : value === 'Paused'
          ? 'warning'
          : value === 'Created'
            ? 'primary'
            : 'secondary';

  /**
   * The backend hands over the phase plus the stop it concerns; the sentence ("Loading at
   * Plant 3", "In transit → Client X (ETA 11:05)") is built here because it is a UI reading of
   * those facts, not a stored string.
   */
  const phaseLabel = (trip: Trip): string => {
    const phase = t(`trips.phases.${trip.phase}` as 'trips.phases.Scheduled');
    if (!trip.phaseStopName) return phase;
    const eta = trip.phaseEtaAt ? ` (${t('trips.eta')} ${formatDateTime(trip.phaseEtaAt)})` : '';
    return `${phase} · ${trip.phaseStopName}${eta}`;
  };

  const phaseColor = (phase: string) =>
    phase === 'Overdue'
      ? 'error'
      : phase === 'InTransit'
        ? 'info'
        : phase === 'AtOrigin' || phase === 'AtStop'
          ? 'warning'
          : phase === 'Completed'
            ? 'success'
            : 'secondary';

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
            transporters.find((transporter) => transporter.transporterId === trip.transporterId)?.name ??
            '-'
          }
        />
      </UnitOnlineDot>
    ),
    staff: (
      <Description
        description={staff.find((staff) => staff.staffId === trip.staffId)?.name ?? '-'}
      />
    ),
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
          <ArgonBadge
            variant="gradient"
            color="error"
            size="xs"
            container
            badgeContent={t('trips.deviation')}
          />
        )}
      </ArgonBox>
    ),
    id: trip.tripId,
  }));

  const rowTotal = totalCount;

  // Deleting the last row of a page shrinks the total below the page start.
  useEffect(() => {
    if (page > 0 && page * pageSize >= rowTotal) {
      setPage(Math.max(0, Math.ceil(rowTotal / pageSize) - 1));
    }
  }, [rowTotal, page, pageSize]);


  const editable = !!detail && EDITABLE_STATUSES.has(detail.trip.status);
  const running = detail?.trip.status === 'InProgress';
  // Deliveries and POD follow the backend rule ("not terminal"), not the
  // planning-only EDITABLE_STATUSES set: evidence is captured while running.
  const canWriteDeliveries = !!detail && !TERMINAL_STATUSES.has(detail.trip.status);

  return (
    <DashboardLayout>
      <DashboardNavbar
        searchVisibility
        searchQuery={searchDraft}
        handleSearch={(event) => {
          setSearchDraft(event.target.value);
        }}
      />
      <ArgonBox py={2}>
        <Grid container spacing={2}>
          <Grid size={{ xs: 12 }}>
            <ArgonBox display="flex" gap={1} flexWrap="wrap" sx={filterRowSx}>
              <CompactSelect
                name="status"
                value={status}
                options={statusOptions}
                label={t('trips.filterStatus')}
                onChange={(_, value) => {
                  setPage(0);
                  setStatus(String(value));
                }}
              />
              {/* Exception-driven attention: the system runs the ordinary lifecycle, so
                  what a dispatcher needs on screen is the short list of trips
                  that are NOT going to plan. */}
              <CompactSelect
                name="exception"
                value={exception}
                options={exceptionOptions}
                label={t('trips.exceptions.label')}
                onChange={(_, value) => {
                  setPage(0);
                  setException(String(value));
                }}
              />
              <ArgonBox flex="1 1 170px" maxWidth="220px">
                <SearchSelect
                  id="transporterFilter"
                  label={t('trips.filterTransporter')}
                  value={transporterFilter?.value ?? null}
                  valueLabel={transporterFilter?.label}
                  onChange={(option) => {
                    setPage(0);
                    setTransporterFilter(option);
                  }}
                  useOptions={useUserTransporterOptions}
                  renderOptionLabel={unitOptionLabel}
                  placeholder={t('trips.allTransporters')}
                />
              </ArgonBox>
              <ArgonBox flex="1 1 170px" maxWidth="220px">
                <SearchSelect
                  id="staffFilter"
                  label={t('trips.filterStaff')}
                  value={staffFilter?.value ?? null}
                  valueLabel={staffFilter?.label}
                  onChange={(option) => {
                    setPage(0);
                    setStaffFilter(option);
                  }}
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
                  value={from}
                  onChange={(event) => {
                    setPage(0);
                    setFrom(event.target.value);
                  }}
                />
              </ArgonBox>
              <ArgonBox flex="1 1 150px" maxWidth="190px">
                <CustomTextField
                  margin="none"
                  name="to"
                  id="to"
                  label={t('trips.filterTo')}
                  type="date"
                  value={to}
                  onChange={(event) => {
                    setPage(0);
                    setTo(event.target.value);
                  }}
                />
              </ArgonBox>
              <ArgonButton variant="gradient" color="info" size="small" onClick={() => openTrip(false)}>
                <Icon>add</Icon>&nbsp;{t('trips.newTrip')}
              </ArgonButton>
              <ArgonButton
                variant="outlined"
                color="info"
                size="small"
                onClick={() => setImportOpen(true)}
              >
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
                handleSelected={(code) =>
                  setSelectedTripId(trips.find((trip) => trip.code === code)?.tripId ?? null)
                }
              />
            )}
            <ServerPagination page={page} pageSize={PAGE_SIZE} totalCount={rowTotal} onPageChange={setPage} />

          </Grid>

          <Grid size={{ xs: 12 }}>
            {!detail ? (
              <ArgonTypography variant="caption" color="secondary">
                {t('trips.selectTripHint')}
              </ArgonTypography>
            ) : (
              <ArgonBox>
                <ArgonBox display="flex" alignItems="center" gap={1} flexWrap="wrap" mb={1}>
                  <ArgonTypography variant="h5" fontWeight="medium">
                    {detail.trip.code}
                  </ArgonTypography>
                  <ArgonBadge
                    variant="gradient"
                    color={statusColor(detail.trip.status)}
                    size="sm"
                    container
                    badgeContent={t(
                      `trips.statuses.${detail.trip.status}` as 'trips.statuses.Created'
                    )}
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
                  <ArgonButton variant="outlined" color="dark" size="small" onClick={() => openTrip(true)}>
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
                    onClick={() => setOverrideOpen((open) => !open)}
                  >
                    <Icon>build</Icon>&nbsp;{t('trips.override.action')}
                  </ArgonButton>
                  {detail.trip.status === 'Created' && canDeleteTrips && (
                    <ArgonButton variant="text" color="error" size="small" onClick={() => setConfirmDelete(true)}>
                      <Icon>delete</Icon>&nbsp;{t('trips.actions.delete')}
                    </ArgonButton>
                  )}
                </ArgonBox>

                {overrideOpen && (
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
                        <ArgonButton variant="outlined" color="success" size="small" disabled={lifecycle.isPending} onClick={() => runLifecycle('start')}>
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
                      <ArgonButton variant="outlined" color="warning" size="small" disabled={lifecycle.isPending} onClick={() => runLifecycle('pause')}>
                        <Icon>pause</Icon>&nbsp;{t('trips.actions.pause')}
                      </ArgonButton>
                    )}
                    {detail.trip.status === 'Paused' && (
                      <ArgonButton variant="outlined" color="info" size="small" disabled={lifecycle.isPending} onClick={() => runLifecycle('resume')}>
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
                )}

                <Tabs
                  value={workspaceTab}
                  onChange={(_, value: WorkspaceTab) => setWorkspaceTab(value)}
                  variant="scrollable"
                  scrollButtons="auto"
                  sx={{ mb: 2 }}
                >
                  {WORKSPACE_TABS.map((tab) => (
                    <Tab
                      key={tab}
                      value={tab}
                      label={t(`trips.workspace.${tab}` as 'trips.workspace.route')}
                    />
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
                    mapType={mapSettings.maps}
                    mapKey={mapSettings.mapsKey}
                    darkMode={darkMode}
                    placing={placing}
                    onMapClick={handleMapClick}
                    onAddStop={() => openStop()}
                    onEditStop={openStop}
                    onRemoveStop={(tripStopId) => removeStop.mutate(tripStopId)}
                    onReorder={(orderedStopIds) =>
                      reorderStops.mutate({ tripId: detail.trip.tripId, orderedStopIds })
                    }
                    onPlanRoute={(corridorMeters) =>
                      planRoute.mutate({
                        tripId: detail.trip.tripId,
                        corridorMeters: corridorMeters || DEFAULT_CORRIDOR_METERS,
                        tollVehicleClass: detail.trip.tollVehicleClass,
                      })
                    }
                    planning={planRoute.isPending}
                    editable={editable}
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
                    mapType={mapSettings.maps}
                    mapKey={mapSettings.mapsKey}
                    darkMode={darkMode}
                    onStopAction={handleStopAction}
                    stopActionPending={stopProgress.isPending}
                    canRecordProgress={!!running}
                    onRecordPod={openPod}
                    onAddDelivery={(tripStopId) => openDelivery(tripStopId)}
                    onEditDelivery={(delivery) => openDelivery(delivery.tripStopId, delivery)}
                    onDeliveryOutcome={openOutcome}
                    onDeleteDelivery={setDeleteDeliveryTarget}
                    canWriteDeliveries={canWriteDeliveries}
                  />
                )}
              </ArgonBox>
            )}
          </Grid>

        </Grid>
      </ArgonBox>
      <Footer />

      <TripDialog
        open={tripOpen}
        setOpen={setTripOpen}
        handleSubmit={saveTrip}
        values={tripValues}
        handleChange={tripChange}
        errors={tripErrors}
        transporters={transporters}
        staff={staff}
        vehicleClasses={vehicleClasses}
        pois={pois}
        geofences={geofences}
        destinations={tripDestinations}
        setDestinations={setTripDestinations}
        copySources={copySources}
        onCopyFrom={applyTripTemplate}
      />

      <StopDialog
        open={stopOpen}
        setOpen={setStopOpen}
        handleSubmit={saveStop}
        handleCancel={() => setPlacing(false)}
        values={stopValues}
        handleChange={stopChange}
        errors={stopErrors}
        pois={pois}
        geofences={geofences}
        onPlaceOnMap={startPlacing}
      />

      {detail && <ShareDialog open={shareOpen} setOpen={setShareOpen} detail={detail} />}

      <DeliveryDialog
        open={deliveryOpen}
        setOpen={setDeliveryOpen}
        handleSubmit={saveDelivery}
        values={deliveryValues}
        handleChange={deliveryChange}
        errors={deliveryErrors}
        stopLabel={stopLabel(deliveryValues.tripStopId)}
      />

      <DeliveryOutcomeDialog
        open={!!outcomeDelivery}
        setOpen={() => setOutcomeDelivery(null)}
        handleSubmit={saveOutcome}
        deliveryLabel={
          outcomeDelivery
            ? [outcomeDelivery.clientName, outcomeDelivery.reference].filter(Boolean).join(' · ')
            : ''
        }
        status={outcomeStatus}
        onStatusChange={setOutcomeStatus}
        observations={outcomeObservations}
        onObservationsChange={setOutcomeObservations}
      />

      <ConfirmDialog
        title={t('trips.deliveries.deleteTitle')}
        message={t('trips.deliveries.deleteMessage')}
        open={!!deleteDeliveryTarget}
        setOpen={() => setDeleteDeliveryTarget(null)}
        onConfirm={async () => {
          if (deleteDeliveryTarget) {
            await deleteDelivery
              .mutateAsync(deleteDeliveryTarget.deliveryId)
              .catch(() => undefined);
          }
          setDeleteDeliveryTarget(null);
        }}
      />

      <PodDialog
        open={podOpen}
        setOpen={setPodOpen}
        handleSubmit={savePod}
        values={podValues}
        handleChange={podChange}
        errors={podErrors}
        stopLabel={stopLabel(podValues.tripStopId)}
        deliveries={
          detail?.stops.find((stop) => stop.tripStopId === podValues.tripStopId)?.deliveries ?? []
        }
        attachments={podAttachments}
        onUploadFiles={uploadPodFiles}
        onRemoveAttachment={(documentId) =>
          setPodAttachments((previous) =>
            previous.filter((attachment) => attachment.documentId !== documentId)
          )
        }
        onRefreshAttachment={refreshPodAttachment}
        uploading={uploadDocument.isPending}
      />

      <TripImportDialog open={importOpen} setOpen={setImportOpen} />

      <ConfirmDialog
        title={t('trips.deleteTitle')}
        message={t('trips.deleteMessage')}
        open={confirmDelete}
        setOpen={setConfirmDelete}
        onConfirm={async () => {
          if (selectedTripId) {
            await deleteTrip.mutateAsync(selectedTripId).catch(() => undefined);
            setSelectedTripId(null);
          }
          setConfirmDelete(false);
        }}
      />

      <FormDialog
        title={reasonAction === 'abort' ? t('trips.abortTitle') : t('trips.cancelTitle')}
        open={!!reasonAction}
        setOpen={() => setReasonAction(null)}
        handleSave={async () => {
          if (!selectedTripId || !reasonAction || !reason.trim()) return;
          try {
            await lifecycle.mutateAsync({ action: reasonAction, tripId: selectedTripId, reason });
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
          if (!selectedTripId) return;
          try {
            await lifecycle.mutateAsync({ action: 'complete', tripId: selectedTripId, force: forceComplete });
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
          if (!selectedTripId) return;
          try {
            await declareInTransit.mutateAsync({ tripId: selectedTripId, startedAt: toIso(inTransitStartedAt) });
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

      <FormDialog
        title={t('tripStops.skipTitle')}
        open={!!skipStopId}
        setOpen={() => setSkipStopId(null)}
        handleSave={async () => {
          if (!selectedTripId || !skipStopId || !skipReason.trim()) return;
          try {
            await stopProgress.mutateAsync({
              action: 'skip',
              tripId: selectedTripId,
              tripStopId: skipStopId,
              occurredAt: new Date().toISOString(),
              clientEventId: skipEventId,
              reason: skipReason,
            });
            setSkipStopId(null);
          } catch {
            // Surfaced by the global toast; the same clientEventId is reused on retry.
          }
        }}
      >
        <ArgonTypography variant="caption" color="secondary">
          {t('tripStops.skipMessage')}
        </ArgonTypography>
        <CustomTextField
          autoFocus
          margin="normal"
          name="skipReason"
          id="skipReason"
          label={t('tripStops.skipReason')}
          type="text"
          value={skipReason}
          onChange={(event) => setSkipReason(event.target.value)}
          required
        />
      </FormDialog>
    </DashboardLayout>
  );
}

export default TripManager;
