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

import { useTranslation } from 'react-i18next';
import ArgonTypography from 'components/ArgonTypography';
import OSMRouteMap from 'controls/Maps/OSM/OSMRouteMap';
import GoogleRouteMap from 'controls/Maps/Google/GoogleRouteMap';
import { MAP_PROVIDERS } from 'controls/Maps/core/MapProviderContext';
import type { MapProvider } from 'controls/Maps/core/MapProviderContext';
import type { RouteMapProps } from './routeMapProps';

export type { RouteMapProps };

export interface RouteMapDispatcherProps extends RouteMapProps {
  mapType?: MapProvider;
}

/** Consumers render this, never a host directly: the provider choice is account configuration. */
// A drawn planned route carries the attribution its road data requires, on either map provider
const RouteMap = ({ mapType = MAP_PROVIDERS.OSM, ...props }: RouteMapDispatcherProps) => {
  const { t } = useTranslation();
  return (
    <>
      {mapType === MAP_PROVIDERS.GOOGLE ? <GoogleRouteMap {...props} /> : <OSMRouteMap {...props} />}
      {(props.route?.length ?? 0) > 1 && (
        <ArgonTypography variant="caption" color="secondary" display="block" data-testid="route-attribution">
          {t('trips.routePlan.attribution')}
        </ArgonTypography>
      )}
    </>
  );
};

export default RouteMap;
