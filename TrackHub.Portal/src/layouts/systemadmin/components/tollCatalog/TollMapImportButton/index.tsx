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
import ArgonButton from 'components/ArgonButton';
import ConfirmDialog from 'controls/Dialogs/ConfirmDialog';
import MessageDialog from 'controls/Dialogs/MessageDialog';
import { useImportTollStationsFromMap } from 'queries/routing';

/** Adds the toll plazas found in the road data as stations without prices; existing stations are untouched. */
function TollMapImportButton() {
  const { t } = useTranslation();
  const [confirmOpen, setConfirmOpen] = useState(false);
  const [created, setCreated] = useState<number | null>(null);
  const importFromMap = useImportTollStationsFromMap();

  const load = async () => {
    try {
      setCreated((await importFromMap.mutateAsync()).stationsCreated);
    } catch {
      // Surfaced by the global toast.
    }
    setConfirmOpen(false);
  };

  return (
    <>
      <ArgonButton variant="outlined" color="secondary" size="small" onClick={() => setConfirmOpen(true)}>
        <Icon>map</Icon>&nbsp;{t('tolls.catalog.loadFromMap')}
      </ArgonButton>
      <ConfirmDialog
        title={t('tolls.catalog.loadFromMapTitle')}
        message={t('tolls.catalog.loadFromMapMessage')}
        open={confirmOpen}
        setOpen={setConfirmOpen}
        onConfirm={load}
      />
      <MessageDialog
        title={t('tolls.catalog.loadFromMapTitle')}
        message={
          created ? t('tolls.catalog.loadFromMapCreated', { count: created }) : t('tolls.catalog.loadFromMapNone')
        }
        open={created !== null}
        setOpen={() => setCreated(null)}
      />
    </>
  );
}

export default TollMapImportButton;
