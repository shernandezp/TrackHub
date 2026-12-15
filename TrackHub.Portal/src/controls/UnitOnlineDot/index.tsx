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

import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import type { Theme } from '@mui/material/styles';
import ArgonBox from 'components/ArgonBox';
import { useTransporterConnectivity } from 'queries/connectivity';
import type { UnitConnectivity } from 'queries/connectivity';
import { getRelativeTimeText } from 'controls/Maps/utils/popupUtils';
import { formatDateTime } from 'utils/dateUtils';
import type { SearchOption } from 'edition/SearchSelect';

interface UnitOnlineDotProps {
  transporterId?: string | null;
  children?: ReactNode;
  decorative?: boolean;
}

function useTitle({ status, lastPositionAt }: UnitConnectivity): string {
  const { t } = useTranslation();
  const lastPosition = lastPositionAt ? getRelativeTimeText(lastPositionAt, t) || formatDateTime(lastPositionAt) : null;
  switch (status) {
    case 'online':
      return t('unitConnectivity.online', { lastPosition });
    case 'offline':
      return lastPosition ? t('unitConnectivity.offline', { lastPosition }) : t('unitConnectivity.noPosition');
    case 'notRefreshed':
      return lastPosition
        ? t('unitConnectivity.notRefreshed', { lastPosition })
        : t('unitConnectivity.notRefreshedNoPosition');
    default:
      return t('unitConnectivity.unavailable');
  }
}

function UnitOnlineDot({ transporterId, children, decorative }: UnitOnlineDotProps) {
  const connectivity = useTransporterConnectivity();
  const unit = transporterId ? connectivity.of(transporterId) : null;
  const title = useTitle(unit ?? { status: 'unavailable' });

  if (!unit) {
    return <>{children}</>;
  }

  const known = unit.status === 'online' || unit.status === 'offline';
  const dot = (
    <ArgonBox
      component="span"
      role={decorative ? undefined : 'img'}
      aria-label={decorative ? undefined : title}
      aria-hidden={decorative || undefined}
      title={title}
      sx={({ palette }: Theme) => ({
        display: 'inline-block',
        flex: 'none',
        boxSizing: 'border-box',
        width: '0.5rem',
        height: '0.5rem',
        borderRadius: '50%',
        border: known ? 'none' : `1px solid ${palette.secondary.main}`,
        backgroundColor: !known ? 'transparent' : unit.status === 'online' ? palette.success.main : palette.secondary.main,
      })}
    />
  );

  if (children === undefined) {
    return dot;
  }

  return (
    <ArgonBox component="span" display="inline-flex" alignItems="center" gap={0.75}>
      {dot}
      {children}
    </ArgonBox>
  );
}

export const unitOptionLabel = (option: SearchOption) => (
  <UnitOnlineDot transporterId={option.value} decorative>
    {option.label}
  </UnitOnlineDot>
);

export default UnitOnlineDot;
