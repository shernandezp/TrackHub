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

/**
 * The `getAll*` drains really exhaust the server, and a PICKER never binds a single page.
 */

import { executeGraphQL } from 'api/core/graphqlClient';
import { MAX_PAGE_SIZE } from 'api/core/paging';
import { getAllTransportersByGroup } from 'api/manager/transporters';
import { getGroups, getAllUsersByGroup, getAllStaffByGroup } from 'api/manager/groups';

vi.mock('api/core/graphqlClient', () => ({ executeGraphQL: vi.fn() }));

const mockExecute = vi.mocked(executeGraphQL);

const varsOf = (index = 0) => mockExecute.mock.calls[index][2] as Record<string, unknown>;

beforeEach(() => {
  mockExecute.mockReset();
});

describe('paged list readers', () => {
  test('an omitted filter travels as an explicit null, never undefined', async () => {
    mockExecute.mockResolvedValue({ groupsByAccount: { items: [], totalCount: 0 } } as never);

    await getGroups();

    expect(varsOf()).toEqual({ skip: null, take: null, search: null });
  });
});

describe('exhaustive drains', () => {
  /** Serves `total` rows from `field`, honouring skip/take like the backends. */
  const pagedServer = (field: string, total: number) => {
    const rows = Array.from({ length: total }, (_, index) => ({ id: `${field}-${index}` }));
    mockExecute.mockImplementation(async (_backend, _doc, variables) => {
      const { skip = 0, take = MAX_PAGE_SIZE } = (variables ?? {}) as {
        skip?: number;
        take?: number;
      };
      return { [field]: { items: rows.slice(skip, skip + take), totalCount: total } } as never;
    });
    return rows;
  };

  test('a group membership drain returns rows past the first page', async () => {
    pagedServer('usersByGroup', 620);

    const users = await getAllUsersByGroup(3);

    // The exact set-difference bug: member 501 must not be missing, or the
    // allocator offers an already-assigned user again.
    expect(users).toHaveLength(620);
    expect(mockExecute).toHaveBeenCalledTimes(2);
  });

  test('the group transporter drain exhausts every page', async () => {
    pagedServer('transportersByGroup', 501);
    expect(await getAllTransportersByGroup(9)).toHaveLength(501);
  });

  test('the group staff drain exhausts every page', async () => {
    pagedServer('staffMembersByGroup', 501);
    expect(await getAllStaffByGroup(9)).toHaveLength(501);
  });
});
