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
import ArgonBox from 'components/ArgonBox';
import ArgonButton from 'components/ArgonButton';
import ArgonTypography from 'components/ArgonTypography';
import CustomTextField from 'controls/Dialogs/CustomTextField';
import { ApiError } from 'api/core/errors';
import { searchAddress, type AddressMatch } from 'api/router/router';
import { useAccountRegion } from 'context/account';

interface AddressSearchFieldProps {
  id: string;
  onPick: (match: AddressMatch) => void;
}

type SearchState = 'idle' | 'searching' | 'empty' | 'unavailable';

/** Finds a place from a typed address so its coordinates never have to be typed. */
function AddressSearchField({ id, onPick }: AddressSearchFieldProps) {
  const { t } = useTranslation();
  const { countryCode } = useAccountRegion();
  const [text, setText] = useState('');
  const [matches, setMatches] = useState<AddressMatch[]>([]);
  const [state, setState] = useState<SearchState>('idle');

  const search = async () => {
    if (text.trim().length < 3 || state === 'searching') return;
    setState('searching');
    setMatches([]);
    try {
      const found = await searchAddress(text.trim(), countryCode);
      setMatches(found);
      setState(found.length === 0 ? 'empty' : 'idle');
    } catch (error) {
      if (!(error instanceof ApiError)) throw error;
      setState('unavailable');
    }
  };

  return (
    <ArgonBox data-testid={`${id}-address-search`}>
      <ArgonBox display="flex" alignItems="flex-end" gap={1}>
        <ArgonBox flex={1}>
          <CustomTextField
            margin="dense"
            name={id}
            id={id}
            label={t('addressSearch.label')}
            placeholder={t('addressSearch.placeholder')}
            type="search"
            fullWidth
            value={text}
            onChange={(event) => setText(String(event.target.value ?? ''))}
            onKeyDown={(event) => {
              if (event.key !== 'Enter') return;
              event.preventDefault();
              void search();
            }}
          />
        </ArgonBox>
        <ArgonBox mb={1}>
          <ArgonButton variant="outlined" color="info" size="small" disabled={text.trim().length < 3 || state === 'searching'} onClick={() => void search()}>
            <Icon>search</Icon>&nbsp;{t('addressSearch.search')}
          </ArgonButton>
        </ArgonBox>
      </ArgonBox>
      {state !== 'idle' && (
        <ArgonTypography variant="caption" color={state === 'unavailable' ? 'warning' : 'secondary'} display="block">
          {t(`addressSearch.${state}`)}
        </ArgonTypography>
      )}
      {matches.map((match) => (
        <ArgonButton
          key={match.label}
          variant="text"
          color="info"
          size="small"
          fullWidth
          sx={{ justifyContent: 'flex-start', textAlign: 'left', textTransform: 'none' }}
          onClick={() => {
            onPick(match);
            setMatches([]);
            setText(match.label);
          }}
        >
          <Icon>place</Icon>&nbsp;{match.label}
        </ArgonButton>
      ))}
    </ArgonBox>
  );
}

export default AddressSearchField;
