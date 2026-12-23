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

import { fireEvent, render, screen, within } from '@testing-library/react';
import { vi } from 'vitest';
import CurrencyField from 'controls/Dialogs/CurrencyField';
import { TestWrapper } from '../components/testHelpers';

vi.mock('react-i18next', () => ({
  useTranslation: () => ({ t: (key: string) => key, i18n: { language: 'es' } }),
}));

const openList = () => {
  fireEvent.mouseDown(screen.getByRole('combobox'));
  return within(screen.getByRole('listbox'));
};

describe('CurrencyField', () => {
  it('offers the currency list and reports the chosen code under the field name', () => {
    const onChange = vi.fn();
    render(<CurrencyField id="currency" label="Moneda" value="COP" onChange={onChange} />, { wrapper: TestWrapper });

    fireEvent.click(openList().getByText(/^USD/));

    expect(onChange).toHaveBeenCalledWith({ target: { name: 'currency', value: 'USD' } });
  });

  it('keeps a stored currency that is not in the list selectable', () => {
    render(<CurrencyField id="currency" value="jpy" onChange={vi.fn()} />, { wrapper: TestWrapper });

    expect(screen.getByRole('combobox')).toHaveTextContent(/^JPY/);
    expect(openList().getByText(/^COP/)).toBeInTheDocument();
  });

  it('can be left empty only when optional', () => {
    const { rerender } = render(<CurrencyField id="currency" value="" onChange={vi.fn()} />, { wrapper: TestWrapper });
    expect(openList().getByText('generic.selectItem').closest('li')).toHaveAttribute('aria-disabled', 'true');

    fireEvent.keyDown(screen.getByRole('listbox'), { key: 'Escape' });
    rerender(<CurrencyField id="currency" value="" optional onChange={vi.fn()} />);
    expect(openList().getByText('—').closest('li')).not.toHaveAttribute('aria-disabled');
  });
});
