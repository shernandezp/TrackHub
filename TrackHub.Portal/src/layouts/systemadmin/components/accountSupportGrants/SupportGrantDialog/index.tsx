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

import type { Dispatch, SetStateAction } from 'react';
import { useTranslation } from 'react-i18next';
import FormDialog from "controls/Dialogs/FormDialog";
import CustomTextField from 'controls/Dialogs/CustomTextField';
import type { FormChangeHandler } from 'controls/Dialogs/useForm';
import SearchSelect from 'edition/SearchSelect';
import type { SearchOption } from 'edition/SearchSelect';
import { useAccountOptions, useAccountUserOptions } from 'edition/pickerOptions';
import type { SupportGrantFormValues } from 'layouts/systemadmin/components/accountSupportGrants';

interface SupportGrantDialogProps {
  open: boolean;
  setOpen: Dispatch<SetStateAction<boolean>>;
  handleSubmit: () => void | Promise<void>;
  values: SupportGrantFormValues;
  handleChange: FormChangeHandler;
  errors: Record<string, string>;
  labels: Partial<Record<SupportGrantPick, string>>;
  onSelect: (name: SupportGrantPick, option: SearchOption | null) => void;
}

export type SupportGrantPick = 'accountId' | 'supportUserId';

function SupportGrantDialog({ open, setOpen, handleSubmit, values, handleChange, errors, labels, onSelect }: SupportGrantDialogProps) {
  const { t } = useTranslation();

  return (
    <FormDialog
      title={t('supportGrants.request')}
      handleSave={handleSubmit}
      open={open}
      setOpen={setOpen}
      maxWidth="md">
      <form>
        <SearchSelect
          id="accountId"
          label={t('account.title')}
          value={values.accountId || null}
          valueLabel={labels.accountId}
          useOptions={useAccountOptions}
          onChange={(option) => onSelect('accountId', option)}
          errorMsg={errors.accountId}
        />
        <SearchSelect
          id="supportUserId"
          label={t('supportGrants.supportUserId')}
          value={values.supportUserId || null}
          valueLabel={labels.supportUserId}
          useOptions={useAccountUserOptions}
          onChange={(option) => onSelect('supportUserId', option)}
          errorMsg={errors.supportUserId}
        />
        <CustomTextField
          margin="normal"
          name="reason"
          id="reason"
          label={t('supportGrants.reason')}
          type="text"
          fullWidth
          multiline
          minRows={2}
          value={values.reason || ''}
          onChange={handleChange}
          required
          errorMsg={errors.reason}
        />
        <CustomTextField
          margin="normal"
          name="ticketReference"
          id="ticketReference"
          label={t('supportGrants.ticketReference')}
          type="text"
          fullWidth
          value={values.ticketReference || ''}
          onChange={handleChange}
          required
          errorMsg={errors.ticketReference}
        />
        <CustomTextField
          margin="normal"
          name="accessLevel"
          id="accessLevel"
          label={t('supportGrants.accessLevel')}
          type="text"
          fullWidth
          value={values.accessLevel || 'read'}
          onChange={handleChange}
        />
        <CustomTextField
          margin="normal"
          name="startsAt"
          id="startsAt"
          label={t('supportGrants.startsAt')}
          type="datetime-local"
          fullWidth
          slotProps={{ inputLabel: { shrink: true } }}
          value={values.startsAt || ''}
          onChange={handleChange}
          required
          errorMsg={errors.startsAt}
        />
        <CustomTextField
          margin="normal"
          name="endsAt"
          id="endsAt"
          label={t('supportGrants.endsAt')}
          type="datetime-local"
          fullWidth
          slotProps={{ inputLabel: { shrink: true } }}
          value={values.endsAt || ''}
          onChange={handleChange}
          required
          errorMsg={errors.endsAt}
        />
      </form>
    </FormDialog>
  );
}

export default SupportGrantDialog;
