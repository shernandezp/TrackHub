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
import type { FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import Alert from '@mui/material/Alert';
import Card from '@mui/material/Card';
import ArgonBox from 'components/ArgonBox';
import ArgonButton from 'components/ArgonButton';
import ArgonTypography from 'components/ArgonTypography';
import CustomTextField from 'controls/Dialogs/CustomTextField';
import { useRedeemAccessCode } from 'queries/memberships';

function AccessCodeCard() {
  const { t } = useTranslation();
  const [code, setCode] = useState('');
  const [added, setAdded] = useState<{ name?: string } | null>(null);
  const redeem = useRedeemAccessCode();

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    if (!code.trim() || redeem.isPending) return;

    setAdded(null);
    try {
      const { accountName } = await redeem.mutateAsync(code.trim());
      setCode('');
      setAdded({ name: accountName });
    } catch {
      // The refusal is one message, shown by the global toast.
    }
  };

  return (
    <Card data-testid="card-access-code" sx={{ height: '100%' }}>
      <ArgonBox pt={2} px={2}>
        <ArgonTypography variant="h6" fontWeight="medium">
          {t('accessCode.cardTitle')}
        </ArgonTypography>
        <ArgonTypography component="p" variant="caption" color="secondary">
          {t('accessCode.cardHint')}
        </ArgonTypography>
      </ArgonBox>
      <ArgonBox component="form" p={2} onSubmit={submit}>
        <CustomTextField
          name="accessCode"
          id="accessCode"
          label={t('accessCode.field')}
          value={code}
          onChange={(event) => setCode(String(event.target.value ?? ''))}
          autoComplete="one-time-code"
        />
        {added && (
          <Alert severity="success" sx={{ my: 1 }} data-testid="access-code-added">
            {added.name ? t('accessCode.added', { name: added.name }) : t('accessCode.addedUnnamed')}
          </Alert>
        )}
        <ArgonButton type="submit" variant="outlined" color="dark" size="small" disabled={redeem.isPending || !code.trim()}>
          {t('accessCode.redeem')}
        </ArgonButton>
      </ArgonBox>
    </Card>
  );
}

export default AccessCodeCard;
