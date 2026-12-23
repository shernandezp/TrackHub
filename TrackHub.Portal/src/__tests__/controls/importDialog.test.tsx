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

import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import '@testing-library/jest-dom';
import ImportDialog from 'controls/Import/ImportDialog';
import type { ImportDefinition } from 'controls/Import/types';
import { TestWrapper } from '../components/testHelpers';

vi.mock('react-i18next', () => ({
  useTranslation: () => ({ t: (key: string, options?: object) => (options ? `${key} ${JSON.stringify(options)}` : key) }),
}));

interface Row {
  name: string;
}

const save = vi.fn(async (row: Row) => {
  if (row.name === 'Refused') throw new Error('the server said no');
  return row.name === 'Half' ? 'created, group missing' : undefined;
});

const definition: ImportDefinition<Row> = {
  key: 'things',
  title: 'Things',
  fields: [
    { key: 'name', label: 'Name', required: true, example: 'One' },
    { key: 'group', label: 'Group', example: 'A' },
  ],
  read: (values) => (values.group === 'Z' ? 'group Z is closed' : { name: values.name }),
  identity: (row) => row.name,
  save,
};

describe('ImportDialog', () => {
  test('creates what it can, and keeps apart what was refused and what was created with a remark', async () => {
    const onImported = vi.fn();
    render(
      <TestWrapper>
        <ImportDialog definition={definition} onClose={() => {}} onImported={onImported} />
      </TestWrapper>
    );

    fireEvent.change(screen.getByLabelText('import.paste'), {
      target: { value: 'name;group\nOne;A\nRefused;A\nHalf;A\n;A\none;B\nLate;Z' },
    });

    expect(screen.getByTestId('import-summary')).toHaveTextContent('"valid":3,"rejected":3');
    expect(screen.getByText('import.missing {"field":"Name"}')).toBeInTheDocument();
    expect(screen.getByText('import.repeated')).toBeInTheDocument();
    expect(screen.getByText('group Z is closed')).toBeInTheDocument();

    fireEvent.click(screen.getByTestId('import-commit'));

    await waitFor(() => expect(screen.getByTestId('import-result')).toHaveTextContent('"created":2,"rejected":4'));
    expect(save).toHaveBeenCalledTimes(3);
    expect(onImported).toHaveBeenCalledTimes(1);
    expect(screen.getByText('the server said no')).toBeInTheDocument();
    expect(screen.getByTestId('import-noted')).toHaveTextContent('"count":1');
    expect(screen.getByText('created, group missing')).toBeInTheDocument();
  });
});
