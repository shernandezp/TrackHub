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

import { useMemo, useState, useSyncExternalStore } from 'react';
import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import Checkbox from '@mui/material/Checkbox';
import Icon from '@mui/material/Icon';
import Menu from '@mui/material/Menu';
import MenuItem from '@mui/material/MenuItem';
import ArgonBox from 'components/ArgonBox';
import ArgonButton from 'components/ArgonButton';
import ArgonTypography from 'components/ArgonTypography';
import type { TableColumn } from 'controls/Tables/Table';

const STORAGE_PREFIX = 'trackhub.columns.';
const listeners = new Set<() => void>();

const subscribe = (listener: () => void): (() => void) => {
  listeners.add(listener);
  return () => listeners.delete(listener);
};

const read = (viewKey: string): string => window.localStorage.getItem(STORAGE_PREFIX + viewKey) ?? '[]';

const write = (viewKey: string, hidden: string[]): void => {
  window.localStorage.setItem(STORAGE_PREFIX + viewKey, JSON.stringify(hidden));
  listeners.forEach((listener) => listener());
};

const parse = (stored: string): string[] => {
  try {
    const value: unknown = JSON.parse(stored);
    return Array.isArray(value) ? value.filter((item): item is string => typeof item === 'string') : [];
  } catch {
    return [];
  }
};

/**
 * Lets a person hide the columns of a list they do not use; the choice is kept on this device per
 * list. Columns with no title (the row id, a checkbox, the actions) are never offered.
 */
export function useColumnChoice<T extends TableColumn>(viewKey: string, columns: T[]): { columns: T[]; chooser: ReactNode } {
  const { t } = useTranslation();
  const stored = useSyncExternalStore(subscribe, () => read(viewKey), () => '[]');
  const hidden = useMemo(() => parse(stored), [stored]);
  const [anchor, setAnchor] = useState<HTMLElement | null>(null);

  const optional = columns.filter((column) => column.title && column.name !== 'id');
  const shown = optional.filter((column) => !hidden.includes(column.name));
  const toggle = (name: string) => {
    const next = hidden.includes(name) ? hidden.filter((other) => other !== name) : [...hidden, name];
    write(viewKey, next);
  };

  const chooser = (
    <ArgonBox display="flex" justifyContent="flex-end">
      <ArgonButton
        variant="text"
        color="dark"
        size="small"
        data-testid={`columns-${viewKey}`}
        sx={{ fontWeight: 400, textTransform: 'none' }}
        onClick={(event: React.MouseEvent<HTMLElement>) => setAnchor(event.currentTarget)}
      >
        <Icon>view_column</Icon>&nbsp;{t('table.columns')}
        {hidden.length > 0 ? ` (${shown.length}/${optional.length})` : ''}
      </ArgonButton>
      <Menu anchorEl={anchor} open={Boolean(anchor)} onClose={() => setAnchor(null)}>
        {optional.map((column) => {
          const visible = !hidden.includes(column.name);
          return (
            // The last visible column cannot be hidden: an empty table reads as "no data".
            <MenuItem key={column.name} dense disabled={visible && shown.length === 1} onClick={() => toggle(column.name)}>
              <Checkbox size="small" checked={visible} tabIndex={-1} disableRipple />
              <ArgonTypography variant="button" fontWeight="regular">
                {column.title}
              </ArgonTypography>
            </MenuItem>
          );
        })}
      </Menu>
    </ArgonBox>
  );

  return { columns: columns.filter((column) => !hidden.includes(column.name)), chooser };
}
