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
import CustomCheckbox from 'controls/Dialogs/CustomCheckbox';
import CustomSelect from 'controls/Dialogs/CustomSelect';
import CustomTextField from 'controls/Dialogs/CustomTextField';
import type { FormChangeHandler } from 'controls/Dialogs/useForm';
import SearchSelect from 'edition/SearchSelect';
import { useAccountUserOptions } from 'edition/pickerOptions';
import { useStaffSearchOptions } from 'queries/staff';
import { ALERT_EVENT_TYPES, SUBSCRIPTION_CHANNELS } from 'utils/notificationsCatalog';
import { toCamelCase } from 'utils/stringUtils';

export const ALL_EVENTS = 'all';

export interface AlertSubscriptionFormValues {
  alertSubscriptionId?: string;
  principalType?: string;
  principalId?: string;
  eventTypeFilter?: string;
  channel?: string;
  contact?: string;
  enabled?: boolean;
}

interface AlertSubscriptionDialogProps {
  open: boolean;
  setOpen: Dispatch<SetStateAction<boolean>>;
  handleSubmit: () => void | Promise<void>;
  values: AlertSubscriptionFormValues;
  handleChange: FormChangeHandler;
  errors: Record<string, string>;
  emailEnabled: boolean;
  whatsAppEnabled: boolean;
  principalLabel?: string | null;
  onPrincipalLabelChange: (label: string | null) => void;
}

function AlertSubscriptionDialog({
  open,
  setOpen,
  handleSubmit,
  values,
  handleChange,
  errors,
  emailEnabled,
  whatsAppEnabled,
  principalLabel,
  onPrincipalLabelChange,
}: AlertSubscriptionDialogProps) {
  const { t } = useTranslation();

  const channelOptions = SUBSCRIPTION_CHANNELS
    .filter(channel => {
      if (channel === 'Email') return emailEnabled;
      if (channel === 'WhatsApp') return whatsAppEnabled;
      return true;
    })
    .map(channel => ({
      value: channel,
      label: t(`notificationChannels.${toCamelCase(channel)}` as 'notificationChannels.inApp', {
        defaultValue: channel,
      }),
    }));

  const eventOptions = [
    { value: ALL_EVENTS, label: t('alertSubscriptions.allEvents') },
    ...ALERT_EVENT_TYPES.map(type => ({
      value: type,
      label: t(`alertEventTypes.${toCamelCase(type)}` as 'alertEventTypes.geofenceEntered', {
        defaultValue: type,
      }),
    })),
  ];

  const principalOptions = [
    { value: 'User', label: t('alertSubscriptions.user') },
    { value: 'Staff', label: t('alertSubscriptions.staff') },
  ];

  return (
    <FormDialog
      title={values.alertSubscriptionId ? t('alertSubscriptions.update') : t('alertSubscriptions.create')}
      handleSave={handleSubmit}
      open={open}
      setOpen={setOpen}
      maxWidth="sm">
      <form>
        <CustomSelect
          list={principalOptions}
          name="principalType"
          id="principalType"
          label={t('alertSubscriptions.principalType')}
          value={values.principalType || ''}
          handleChange={(event) => {
            handleChange(event);
            handleChange({ target: { name: 'principalId', value: '' } });
            onPrincipalLabelChange(null);
          }}
          numericValue={false}
          required
          errorMsg={errors.principalType}
        />
        <SearchSelect
          key={values.principalType || 'none'}
          id="principalId"
          label={t('alertSubscriptions.principalId')}
          value={values.principalId || null}
          valueLabel={principalLabel}
          disabled={!values.principalType}
          useOptions={values.principalType === 'Staff' ? useStaffSearchOptions : useAccountUserOptions}
          onChange={(option) => {
            handleChange({ target: { name: 'principalId', value: option?.value ?? '' } });
            onPrincipalLabelChange(option?.label ?? null);
          }}
          errorMsg={errors.principalId}
        />
        <CustomSelect
          list={eventOptions}
          name="eventTypeFilter"
          id="eventTypeFilter"
          label={t('alertSubscriptions.eventType')}
          value={values.eventTypeFilter || ALL_EVENTS}
          handleChange={handleChange}
          numericValue={false}
        />
        <CustomSelect
          list={channelOptions}
          name="channel"
          id="channel"
          label={t('alertSubscriptions.channel')}
          value={values.channel || ''}
          handleChange={handleChange}
          numericValue={false}
          required
          errorMsg={errors.channel}
        />
        <CustomTextField
          margin="normal"
          name="contact"
          id="contact"
          label={t('alertSubscriptions.contact')}
          type="text"
          fullWidth
          value={values.contact || ''}
          onChange={handleChange}
          errorMsg={errors.contact}
        />
        <CustomCheckbox
          name="enabled"
          id="enabled"
          value={values.enabled}
          handleChange={handleChange}
          label={t('alertSubscriptions.enabled')} />
      </form>
    </FormDialog>
  );
}

export default AlertSubscriptionDialog;
