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

import { accountSwitcherEntries } from 'utils/accountSwitcher';

const names = { own: 'Own Fleet', second: 'Another Fleet' };
const member = (accountId: string) => ({ accountId });

describe('account switcher entries', () => {
  test('one account has nothing to switch to', () => {
    expect(accountSwitcherEntries([member('own')], names)).toEqual([]);
  });

  test('each account is an entry by name, and the one signed in to is marked', () => {
    const entries = accountSwitcherEntries([member('own'), member('second')], names);

    expect(entries).toEqual([
      { accountId: 'second', name: 'Another Fleet', current: false },
      { accountId: 'own', name: 'Own Fleet', current: true },
    ]);
  });

  test('accounts that share a name keep a stable order', () => {
    const entries = accountSwitcherEntries([member('b'), member('a')], { a: 'Fleet', b: 'Fleet' });

    expect(entries.map((entry) => entry.accountId)).toEqual(['a', 'b']);
  });
});