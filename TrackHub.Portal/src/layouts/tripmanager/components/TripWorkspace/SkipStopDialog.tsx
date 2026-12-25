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
import FormDialog from 'controls/Dialogs/FormDialog';
import CustomTextField from 'controls/Dialogs/CustomTextField';
import ArgonTypography from 'components/ArgonTypography';

interface SkipStopDialogProps {
  open: boolean;
  setOpen: () => void;
  handleSave: () => Promise<void>;
  reason: string;
  onReasonChange: (reason: string) => void;
}

function SkipStopDialog({ open, setOpen, handleSave, reason, onReasonChange }: SkipStopDialogProps) {
  const { t } = useTranslation();

  return (
    <FormDialog title={t('tripStops.skipTitle')} open={open} setOpen={setOpen} handleSave={handleSave}>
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
        value={reason}
        onChange={(event) => onReasonChange(event.target.value)}
        required
      />
    </FormDialog>
  );
}

export default SkipStopDialog;
