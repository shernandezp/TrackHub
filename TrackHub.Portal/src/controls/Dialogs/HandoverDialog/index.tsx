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
import { Button, Dialog, DialogActions, DialogContent, DialogTitle } from '@mui/material';
import HandoverResult from 'controls/Dialogs/HandoverResult';
import type { AddedSecrets } from 'utils/userHandover';

export interface Handover {
  added: AddedSecrets;
  emailAddress: string;
  warning?: string;
}

interface HandoverDialogProps {
  /** Null closes the dialog; the secrets leave with it, so it cannot be reopened. */
  handover: Handover | null;
  onClose: () => void;
}

function HandoverDialog({ handover, onClose }: HandoverDialogProps) {
  const { t } = useTranslation();

  return (
    <Dialog open={handover !== null} onClose={(_event, reason) => reason !== 'backdropClick' && onClose()} maxWidth="sm" fullWidth>
      <DialogTitle>{t('userHandover.dialogTitle')}</DialogTitle>
      <DialogContent dividers>
        {handover && <HandoverResult added={handover.added} emailAddress={handover.emailAddress} warning={handover.warning} />}
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} autoFocus data-testid="handover-close">
          {t('generic.close')}
        </Button>
      </DialogActions>
    </Dialog>
  );
}

export default HandoverDialog;
