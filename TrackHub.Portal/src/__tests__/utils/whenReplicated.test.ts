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

import { ApiError } from 'api/core/errors';
import { whenReplicated } from 'utils/whenReplicated';

const notFound = () => new ApiError('not there yet', { code: 'NOT_FOUND' });
const pause = vi.fn(async () => undefined);

describe('whenReplicated', () => {
  beforeEach(() => pause.mockClear());

  test('repeats while the record has not arrived and answers once it has', async () => {
    const action = vi.fn().mockRejectedValueOnce(notFound()).mockRejectedValueOnce(notFound()).mockResolvedValue('linked');

    await expect(whenReplicated(action, { pause })).resolves.toBe('linked');

    expect(action).toHaveBeenCalledTimes(3);
    expect(pause).toHaveBeenCalledTimes(2);
  });

  test('gives up after the wait and reports the last answer', async () => {
    const action = vi.fn().mockRejectedValue(notFound());

    await expect(whenReplicated(action, { timeoutMs: 1000, intervalMs: 500, pause })).rejects.toMatchObject({ code: 'NOT_FOUND' });

    expect(action).toHaveBeenCalledTimes(3);
  });

  test('any other failure is final', async () => {
    const action = vi.fn().mockRejectedValue(new ApiError('refused', { code: 'FORBIDDEN' }));

    await expect(whenReplicated(action, { pause })).rejects.toMatchObject({ code: 'FORBIDDEN' });

    expect(action).toHaveBeenCalledTimes(1);
    expect(pause).not.toHaveBeenCalled();
  });
});