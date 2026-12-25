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

import { useEffect, useState } from 'react';
import { useArgonController } from 'context';
import { getAccountSettings } from 'api/manager/settings';
import { notifyApiError } from 'api/core/errors';
import { MAP_PROVIDERS } from 'controls/Maps/core/MapProviderContext';
import type { MapProvider } from 'controls/Maps/core/MapProviderContext';

export interface MapSettings {
  mapType: MapProvider;
  mapKey: string | null;
  darkMode: boolean;
}

/** The account's map provider and the viewer's theme, in the props every map component takes. */
export function useMapSettings(): MapSettings {
  const [{ darkMode }] = useArgonController();
  const [provider, setProvider] = useState<Omit<MapSettings, 'darkMode'>>({
    mapType: MAP_PROVIDERS.OSM,
    mapKey: null,
  });

  useEffect(() => {
    getAccountSettings()
      .then((settings) =>
        setProvider({
          mapType: settings.maps === MAP_PROVIDERS.GOOGLE ? MAP_PROVIDERS.GOOGLE : MAP_PROVIDERS.OSM,
          mapKey: settings.mapsKey,
        })
      )
      .catch(notifyApiError);
  }, []);

  return { ...provider, darkMode };
}
