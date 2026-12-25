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
import Grid from '@mui/material/Grid';
import DashboardLayout from 'controls/LayoutContainers/DashboardLayout';
import DashboardNavbar from 'controls/Navbars/DashboardNavbar';
import Footer from 'controls/Footer';
import ArgonBox from 'components/ArgonBox';
import { useFeatures } from 'context/features';
import { useAllGeofences } from 'queries/geofences';
import { usePointOfInterestLookup } from 'queries/pointsOfInterest';
import { useStaffNames } from 'queries/staff';
import { useTransporterLookupByUser } from 'queries/transporters';
import { useTollVehicleClasses, useTripDetail } from 'queries/trips';
import TripBoard from './components/TripBoard';
import TripDialog from './components/TripDialog';
import TripImportDialog from './components/TripImportDialog';
import TripWorkspace from './components/TripWorkspace';
import { useTripBoard } from './useTripBoard';
import { useTripForm } from './useTripForm';

/**
 * The board is SERVER-paged and server-filtered: group visibility, feature gating and paging all
 * stay on the server side.
 */
function TripManager() {
  const board = useTripBoard();
  const { trips } = board;
  const [selectedTripId, setSelectedTripId] = useState<string | null>(null);
  const detail = useTripDetail(selectedTripId).data;
  const [importOpen, setImportOpen] = useState(false);

  // Names the units on the board, the assignment panel and the trip dialog; the unit pickers search the server.
  const transportersQuery = useTransporterLookupByUser();
  const transporters = useMemo(() => transportersQuery.data ?? [], [transportersQuery.data]);
  const poisQuery = usePointOfInterestLookup();
  const pois = useMemo(() => poisQuery.data ?? [], [poisQuery.data]);
  const vehicleClassesQuery = useTollVehicleClasses();
  const vehicleClasses = useMemo(() => vehicleClassesQuery.data ?? [], [vehicleClassesQuery.data]);

  // Names and ids only, under Trips/Read: the ids on the board resolve their names even for staff
  // since deactivated. The pickers search the server.
  const tripStaffIds = useMemo(
    () => Array.from(new Set(trips.map((trip) => trip.staffId).filter((id): id is string => !!id))),
    [trips]
  );
  const staffNamesQuery = useStaffNames(tripStaffIds);
  const staff = useMemo(() => staffNamesQuery.data ?? [], [staffNamesQuery.data]);

  const tripForm = useTripForm({ detail, onCreated: setSelectedTripId });
  const { isFeatureEnabled } = useFeatures();
  const geofencesQuery = useAllGeofences(
    { active: true },
    { enabled: tripForm.dialogProps.open && isFeatureEnabled('geofencing') }
  );
  const geofences = useMemo(() => geofencesQuery.data ?? [], [geofencesQuery.data]);

  return (
    <DashboardLayout>
      <DashboardNavbar
        searchVisibility
        searchQuery={board.searchDraft}
        handleSearch={(event) => board.setSearchDraft(event.target.value)}
      />
      <ArgonBox py={2}>
        <Grid container spacing={2}>
          <TripBoard
            board={board}
            transporters={transporters}
            staff={staff}
            selectedTripId={selectedTripId}
            onSelect={setSelectedTripId}
            onNewTrip={() => tripForm.openTrip(false)}
            onImport={() => setImportOpen(true)}
          />
          <Grid size={{ xs: 12 }}>
            <TripWorkspace
              tripId={selectedTripId}
              detail={detail}
              transporters={transporters}
              staff={staff}
              onEdit={() => tripForm.openTrip(true)}
              onDeleted={() => setSelectedTripId(null)}
            />
          </Grid>
        </Grid>
      </ArgonBox>
      <Footer />

      <TripDialog
        {...tripForm.dialogProps}
        transporters={transporters}
        staff={staff}
        vehicleClasses={vehicleClasses}
        pois={pois}
        geofences={geofences}
      />
      <TripImportDialog open={importOpen} setOpen={setImportOpen} />
    </DashboardLayout>
  );
}

export default TripManager;
