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

import coreEn from 'locales/en.json';
import coreEs from 'locales/es.json';
import editionEn from 'edition/locales/en.json';
import editionEs from 'edition/locales/es.json';

// t(key, options) reads these from the same object as the placeholders: a placeholder named lng
// switches the lookup language and silently falls back to English.
const RESERVED = ['lng', 'lngs', 'ns', 'context', 'defaultValue', 'fallbackLng', 'replace', 'returnObjects', 'postProcess', 'interpolation'];

function placeholders(node: unknown, path: string, out: Array<[string, string]>): Array<[string, string]> {
  if (typeof node === 'string') {
    for (const match of node.matchAll(/{{\s*([\w.]+)/g)) out.push([path, match[1]]);
  } else if (node && typeof node === 'object') {
    for (const [key, value] of Object.entries(node)) placeholders(value, path ? `${path}.${key}` : key, out);
  }
  return out;
}

test.each([
  ['locales/en.json', coreEn],
  ['locales/es.json', coreEs],
  ['edition/locales/en.json', editionEn],
  ['edition/locales/es.json', editionEs],
])('%s uses no reserved i18next option as a placeholder', (_, bundle) => {
  const clashes = placeholders(bundle, '', []).filter(([, name]) => RESERVED.includes(name));
  expect(clashes).toEqual([]);
});
