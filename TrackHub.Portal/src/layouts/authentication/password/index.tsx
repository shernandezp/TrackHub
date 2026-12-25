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
import { useSearchParams } from 'react-router';
import { useTranslation } from 'react-i18next';
import Alert from '@mui/material/Alert';
import Card from '@mui/material/Card';
import Container from '@mui/material/Container';
import ArgonBox from 'components/ArgonBox';
import ArgonButton from 'components/ArgonButton';
import ArgonTypography from 'components/ArgonTypography';
import CustomPasswordField from 'controls/Dialogs/CustomPasswordField';
import CustomTextField from 'controls/Dialogs/CustomTextField';
import { replaceTemporaryPassword } from 'api/security/logins';
import { firstPasswordErrors, type FirstPasswordValues } from './validation';

type Outcome = 'editing' | 'refused' | 'failed' | 'replaced';

// Reached from the sign-in page and from the message an administrator sends, always signed out.
function FirstPasswordPage() {
  const { t } = useTranslation();
  const [searchParams] = useSearchParams();
  const [values, setValues] = useState<FirstPasswordValues>({
    emailAddress: searchParams.get('email') ?? '',
    temporaryPassword: '',
    newPassword: '',
    confirmPassword: '',
  });
  const [errors, setErrors] = useState<Partial<Record<keyof FirstPasswordValues, string>>>({});
  const [outcome, setOutcome] = useState<Outcome>('editing');
  const [saving, setSaving] = useState(false);

  const change = (event: { target: { name: string; value: string } }) =>
    setValues((previous) => ({ ...previous, [event.target.name]: event.target.value }));

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    const found = firstPasswordErrors(values, t);
    setErrors(found);
    if (Object.keys(found).length > 0 || saving) return;

    setSaving(true);
    try {
      const result = await replaceTemporaryPassword(values.emailAddress.trim(), values.temporaryPassword, values.newPassword);
      if (result.outcome === 'invalid') {
        setErrors({ newPassword: t('firstPassword.policy') });
        setOutcome('editing');
      } else {
        setOutcome(result.outcome);
      }
    } catch {
      setOutcome('failed');
    } finally {
      setSaving(false);
    }
  };

  return (
    <ArgonBox
      minHeight="100vh"
      py={3}
      sx={{ display: 'flex', alignItems: 'center', backgroundColor: ({ palette }) => palette.background.default }}
    >
      <Container maxWidth="xs">
        <Card>
          <ArgonBox p={3}>
            <ArgonTypography variant="h4" fontWeight="bold" mb={1}>
              {t('firstPassword.title')}
            </ArgonTypography>
            {outcome === 'replaced' ? (
              <ArgonBox data-testid="first-password-done">
                <Alert severity="success" sx={{ my: 2 }}>
                  {t('firstPassword.done')}
                </Alert>
                {/* A full navigation: the sign-in that follows starts from the landing page. */}
                <ArgonButton variant="gradient" color="info" fullWidth onClick={() => window.location.assign('/')}>
                  {t('firstPassword.signIn')}
                </ArgonButton>
              </ArgonBox>
            ) : (
              <form onSubmit={submit} noValidate>
                <ArgonTypography variant="body2" color="text" mb={1}>
                  {t('firstPassword.intro')}
                </ArgonTypography>
                {outcome !== 'editing' && (
                  <Alert severity="error" sx={{ my: 1 }} data-testid="first-password-error">
                    {t(outcome === 'refused' ? 'firstPassword.refused' : 'errors.unexpected')}
                  </Alert>
                )}
                <CustomTextField
                  name="emailAddress"
                  id="emailAddress"
                  type="email"
                  label={t('firstPassword.emailAddress')}
                  value={values.emailAddress}
                  onChange={change}
                  errorMsg={errors.emailAddress}
                  required
                />
                <CustomPasswordField
                  name="temporaryPassword"
                  id="temporaryPassword"
                  label={t('firstPassword.temporaryPassword')}
                  validationRule="text"
                  value={values.temporaryPassword}
                  onChange={change}
                  errorMsg={errors.temporaryPassword}
                  required
                />
                <CustomPasswordField
                  name="newPassword"
                  id="newPassword"
                  label={t('firstPassword.newPassword')}
                  value={values.newPassword}
                  onChange={change}
                  errorMsg={errors.newPassword}
                  required
                />
                <CustomPasswordField
                  name="confirmPassword"
                  id="confirmPassword"
                  label={t('firstPassword.confirmPassword')}
                  value={values.confirmPassword}
                  onChange={change}
                  errorMsg={errors.confirmPassword}
                  required
                />
                <ArgonTypography component="p" variant="caption" color="secondary" my={1}>
                  {t('firstPassword.policy')}
                </ArgonTypography>
                <ArgonButton type="submit" variant="gradient" color="info" fullWidth disabled={saving}>
                  {t('firstPassword.submit')}
                </ArgonButton>
              </form>
            )}
          </ArgonBox>
        </Card>
      </Container>
    </ArgonBox>
  );
}

export default FirstPasswordPage;
