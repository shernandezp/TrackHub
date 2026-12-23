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
import { useTranslation } from 'react-i18next';
import Dialog from '@mui/material/Dialog';
import DialogActions from '@mui/material/DialogActions';
import DialogContent from '@mui/material/DialogContent';
import DialogTitle from '@mui/material/DialogTitle';
import Switch from '@mui/material/Switch';
import ArgonBox from 'components/ArgonBox';
import ArgonButton from 'components/ArgonButton';
import ArgonTypography from 'components/ArgonTypography';
import CustomCheckbox from 'controls/Dialogs/CustomCheckbox';
import { notifyApiError } from 'api/core/errors';
import {
  createNotificationRule,
  disableNotificationRule,
  updateNotificationRule,
  type NotificationRule,
} from 'api/manager/notificationRules';
import { useFeatures } from 'context/features';
import { EDITION_RULE_PACKS, getPackRules } from 'edition/rulePacks';
import { toCamelCase } from 'utils/stringUtils';
import { formValuesToRuleInput, ruleToFormValues } from './NotificationRuleDialog';

export interface RulePack {
  key: string;
  featureKey: string;
  events: readonly string[];
}

/** What a manager wants to hear about from each module, without being told about every event. */
export const CORE_RULE_PACKS: readonly RulePack[] = [
  { key: 'trips', featureKey: 'trip-management', events: ['TripStartDue', 'TripDelayed', 'TripRouteDeviation'] },
  { key: 'gps', featureKey: 'gps.integration', events: ['GpsOperatorOffline', 'GpsOperatorPositionSyncFailed', 'GpsCredentialExpiring', 'CommunicationLoss'] },
  { key: 'documents', featureKey: 'documents', events: ['DocumentExpiring', 'DocumentExpired'] },
  { key: 'staff', featureKey: 'workforce', events: ['StaffQualificationExpiring', 'StaffQualificationExpired'] },
];

export const RULE_PACKS: readonly RulePack[] = [...CORE_RULE_PACKS, ...EDITION_RULE_PACKS];

const ROLES = ['Manager', 'Administrator'] as const;
const PACK_PREFIX = 'pack-';

const ruleKeyOf = (event: string) => PACK_PREFIX + event.replace(/([a-z0-9])([A-Z])/g, '$1-$2').toLowerCase();

interface RulePacksDialogProps {
  accountId: string;
  emailEnabled: boolean;
  whatsAppEnabled: boolean;
  onClose: () => void;
}

function RulePacksDialog({ accountId, emailEnabled, whatsAppEnabled, onClose }: RulePacksDialogProps) {
  const { t } = useTranslation();
  const { isFeatureEnabled } = useFeatures();
  const [rules, setRules] = useState<NotificationRule[]>([]);
  const [roles, setRoles] = useState<string[]>(['Manager']);
  const [channels, setChannels] = useState<string[]>(['InApp']);
  const [busy, setBusy] = useState<string | null>(null);

  const load = async () => setRules(await getPackRules(accountId));

  useEffect(() => {
    load().catch(notifyApiError);
    // eslint-disable-next-line react-hooks/exhaustive-deps -- once per account
  }, [accountId]);

  // A rule the account already wrote for an event counts: a pack never adds a second one for it.
  const rulesFor = (event: string) => rules.filter((rule) => rule.triggerEvent === event);
  const isOn = (events: readonly string[]) => events.every((event) => rulesFor(event).some((rule) => rule.enabled));

  const toggle = async (packKey: string, events: readonly string[]) => {
    setBusy(packKey);
    try {
      if (isOn(events)) {
        for (const rule of events.flatMap(rulesFor).filter((item) => item.enabled)) await disableNotificationRule(rule.notificationRuleId);
      } else {
        for (const event of events.filter((item) => !rulesFor(item).some((rule) => rule.enabled))) {
          const existing = rulesFor(event)[0];
          // A rule the account wrote itself comes back as it was; only a pack's own rule takes this dialog's choices.
          const own = existing && !existing.ruleKey.startsWith(PACK_PREFIX);
          const values = {
            ...(existing ? ruleToFormValues(existing) : { dedupeWindowMinutes: '60', maxPerHour: '20', digest: 'None' }),
            ruleKey: existing?.ruleKey ?? ruleKeyOf(event),
            triggerEvent: event,
            enabled: true,
            ...(own ? {} : { subscribers: true, roles, channels }),
          };
          const input = formValuesToRuleInput(values, accountId);
          if (existing) await updateNotificationRule(existing.notificationRuleId, input);
          else await createNotificationRule(input);
        }
      }
      await load();
    } catch (error) {
      notifyApiError(error);
    } finally {
      setBusy(null);
    }
  };

  const flip = (list: string[], value: string) => (list.includes(value) ? list.filter((item) => item !== value) : [...list, value]);
  const offered = ['InApp', ...(emailEnabled ? ['Email'] : []), ...(whatsAppEnabled ? ['WhatsApp'] : [])];

  return (
    <Dialog open onClose={onClose} maxWidth="md" fullWidth data-testid="rule-packs">
      <DialogTitle>{t('rulePacks.title')}</DialogTitle>
      <DialogContent dividers>
        <ArgonTypography variant="caption" color="secondary" display="block" mb={1}>
          {t('rulePacks.intro')}
        </ArgonTypography>
        <ArgonBox display="flex" gap={4} flexWrap="wrap" mb={1}>
          <ArgonBox>
            <ArgonTypography variant="button" fontWeight="medium" display="block">
              {t('rulePacks.who')}
            </ArgonTypography>
            {ROLES.map((role) => (
              <CustomCheckbox
                key={role}
                name={`pack-role-${role}`}
                id={`pack-role-${role}`}
                label={t(`rulePacks.roles.${role}`)}
                value={roles.includes(role)}
                handleChange={() => setRoles((current) => flip(current, role))}
              />
            ))}
          </ArgonBox>
          <ArgonBox>
            <ArgonTypography variant="button" fontWeight="medium" display="block">
              {t('rulePacks.how')}
            </ArgonTypography>
            {offered.map((channel) => (
              <CustomCheckbox
                key={channel}
                name={`pack-channel-${channel}`}
                id={`pack-channel-${channel}`}
                label={t(`notificationChannels.${toCamelCase(channel)}` as 'notificationChannels.inApp')}
                value={channels.includes(channel)}
                handleChange={() => setChannels((current) => flip(current, channel))}
              />
            ))}
          </ArgonBox>
        </ArgonBox>

        {RULE_PACKS.filter((pack) => isFeatureEnabled(pack.featureKey)).map((pack) => (
          <ArgonBox key={pack.key} display="flex" alignItems="center" gap={1} py={0.75} borderTop="1px solid" borderColor="grey.300">
            <Switch
              checked={isOn(pack.events)}
              disabled={busy !== null || roles.length === 0 || channels.length === 0}
              onChange={() => void toggle(pack.key, pack.events)}
              slotProps={{ input: { 'aria-label': t(`rulePacks.packs.${pack.key}` as 'rulePacks.packs.trips') } }}
              data-testid={`rule-pack-${pack.key}`}
            />
            <ArgonBox>
              <ArgonTypography variant="button" fontWeight="medium" display="block">
                {t(`rulePacks.packs.${pack.key}` as 'rulePacks.packs.trips')}
              </ArgonTypography>
              <ArgonTypography variant="caption" color="secondary">
                {pack.events.map((event) => t(`alertEventTypes.${toCamelCase(event)}` as 'alertEventTypes.tripDelayed')).join(' · ')}
              </ArgonTypography>
            </ArgonBox>
          </ArgonBox>
        ))}
      </DialogContent>
      <DialogActions>
        <ArgonButton variant="outlined" color="dark" size="small" onClick={onClose}>
          {t('generic.close')}
        </ArgonButton>
      </DialogActions>
    </Dialog>
  );
}

export default RulePacksDialog;
