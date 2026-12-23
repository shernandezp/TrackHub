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

import { getNotificationRules, type NotificationRule } from 'api/manager/notificationRules';
import type { RulePack } from 'layouts/manageadmin/components/notificationRules/RulePacksDialog';

/** Packs for the modules an edition adds. */
export const EDITION_RULE_PACKS: readonly RulePack[] = [];

/** The rules a pack may count as its own or the account's. */
export const getPackRules = async (accountId: string): Promise<NotificationRule[]> =>
  (await getNotificationRules(accountId, 0, 500)).items;
