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

import type { TFunction } from 'i18next';
import { validateEmail, validatePassword } from 'utils/validationUtils';

export interface FirstPasswordValues {
  emailAddress: string;
  temporaryPassword: string;
  newPassword: string;
  confirmPassword: string;
}

export type FirstPasswordErrors = Partial<Record<keyof FirstPasswordValues, string>>;

// The same rules the server applies, so a person fixes them before the request is counted.
export function firstPasswordErrors(values: FirstPasswordValues, t: TFunction): FirstPasswordErrors {
  const errors: FirstPasswordErrors = {};
  if (!validateEmail(values.emailAddress.trim())) {
    errors.emailAddress = t('validation.invalidEmail');
  }
  if (!values.temporaryPassword) {
    errors.temporaryPassword = t('validation.requiredField');
  }
  if (!validatePassword(values.newPassword)) {
    errors.newPassword = t('validation.passwordComplexity');
  } else if (values.newPassword === values.temporaryPassword) {
    errors.newPassword = t('firstPassword.samePassword');
  }
  if (values.confirmPassword !== values.newPassword) {
    errors.confirmPassword = t('validation.fieldsMustMatch');
  }
  return errors;
}
