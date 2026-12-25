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

import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import Icon from '@mui/material/Icon';
import IconButton from '@mui/material/IconButton';
import ListItemIcon from '@mui/material/ListItemIcon';
import Menu from '@mui/material/Menu';
import MenuItem from '@mui/material/MenuItem';
import Tooltip from '@mui/material/Tooltip';
import { useAuth } from 'AuthContext';
import { useAccountContexts, useMemberships } from 'queries/memberships';
import { accountSwitcherEntries } from 'utils/accountSwitcher';
import { navbarIconButton } from 'controls/Navbars/DashboardNavbar/styles';

function AccountSwitcher() {
  const { t } = useTranslation();
  const { isAuthenticated, switchAccount } = useAuth();
  const [anchor, setAnchor] = useState<HTMLElement | null>(null);

  const memberships = useMemberships({ enabled: isAuthenticated }).data ?? [];
  // The names are only read once there is something to switch between.
  const switchable = accountSwitcherEntries(memberships, {}).length > 0;
  const contexts = useAccountContexts(switchable ? memberships.map((membership) => membership.accountId) : []);
  const names = Object.fromEntries(
    contexts.map((context, index) => [memberships[index].accountId, context.data?.branding?.displayName ?? undefined])
  );
  const entries = accountSwitcherEntries(memberships, names).filter((entry) => entry.name);

  if (entries.length < 2) {
    return null;
  }

  return (
    <>
      <Tooltip title={t('accountSwitcher.title')}>
        <IconButton
          sx={navbarIconButton}
          onClick={(event) => setAnchor(event.currentTarget)}
          aria-label={t('accountSwitcher.title')}
          aria-haspopup="menu"
          data-testid="account-switcher"
        >
          <Icon>swap_horiz</Icon>
        </IconButton>
      </Tooltip>
      <Menu
        anchorEl={anchor}
        open={Boolean(anchor)}
        onClose={() => setAnchor(null)}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'right' }}
        transformOrigin={{ vertical: 'top', horizontal: 'right' }}
      >
        {entries.map((entry) => (
          <MenuItem
            key={entry.accountId}
            selected={entry.current}
            disabled={entry.current}
            onClick={() => switchAccount(entry.accountId)}
            data-testid="account-switcher-account"
          >
            <ListItemIcon>
              <Icon fontSize="small">{entry.current ? 'check' : 'business'}</Icon>
            </ListItemIcon>
            {entry.name}
          </MenuItem>
        ))}
      </Menu>
    </>
  );
}

export default AccountSwitcher;
