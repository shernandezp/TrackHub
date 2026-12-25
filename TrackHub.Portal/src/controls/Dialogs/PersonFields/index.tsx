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

import { useTranslation } from 'react-i18next';
import CustomTextField from 'controls/Dialogs/CustomTextField';
import type { FormChangeHandler } from 'controls/Dialogs/useForm';

export interface PersonValues {
  emailAddress?: string;
  firstName?: string;
  lastName?: string;
}

export const PERSON_FIELDS: (keyof PersonValues)[] = ['emailAddress', 'firstName', 'lastName'];

export const personOf = (values: PersonValues) => ({
  emailAddress: (values.emailAddress ?? '').trim(),
  firstName: (values.firstName ?? '').trim(),
  lastName: (values.lastName ?? '').trim(),
});

interface PersonFieldsProps {
  idPrefix: string;
  values: PersonValues;
  errors: Partial<Record<keyof PersonValues, string>>;
  onChange: FormChangeHandler;
}

// The address and name every "add a person" dialog asks for.
function PersonFields({ idPrefix, values, errors, onChange }: PersonFieldsProps) {
  const { t } = useTranslation();

  return (
    <>
      <CustomTextField
        autoFocus
        name="emailAddress"
        id={`${idPrefix}Email`}
        label={t('user.emailAddress')}
        type="email"
        value={values.emailAddress || ''}
        onChange={onChange}
        errorMsg={errors.emailAddress}
        required
      />
      <CustomTextField
        margin="normal"
        name="firstName"
        id={`${idPrefix}FirstName`}
        label={t('user.firstName')}
        value={values.firstName || ''}
        onChange={onChange}
        errorMsg={errors.firstName}
        required
      />
      <CustomTextField
        margin="normal"
        name="lastName"
        id={`${idPrefix}LastName`}
        label={t('user.lastName')}
        value={values.lastName || ''}
        onChange={onChange}
        errorMsg={errors.lastName}
        required
      />
    </>
  );
}

export default PersonFields;
