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

import { CORE_RULE_PACKS, RULE_PACKS } from 'layouts/manageadmin/components/notificationRules/RulePacksDialog';
import { ALERT_EVENT_TYPES } from 'utils/notificationsCatalog';
import { toCamelCase } from 'utils/stringUtils';
import es from 'locales/es.json';

describe('notification rule packs', () => {
  const coreEvents = CORE_RULE_PACKS.flatMap((pack) => pack.events);

  it('only name events the platform can raise', () => {
    expect(coreEvents.filter((event) => !(ALERT_EVENT_TYPES as readonly string[]).includes(event))).toEqual([]);
  });

  it('never put one event in two packs, so switching a pack off cannot silence another', () => {
    const events = RULE_PACKS.flatMap((pack) => pack.events);
    expect(new Set(events).size).toBe(events.length);
  });

  it('have a label for every pack and every event they list', () => {
    const labels = es.alertEventTypes as Record<string, string>;
    expect(coreEvents.filter((event) => !labels[toCamelCase(event)])).toEqual([]);
    expect(CORE_RULE_PACKS.filter((pack) => !(es.rulePacks.packs as Record<string, string>)[pack.key])).toEqual([]);
  });
});
