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

import type { Dispatch, SetStateAction } from 'react';
import { useTranslation } from 'react-i18next';
import FormDialog from 'controls/Dialogs/FormDialog';
import CustomSelect from 'controls/Dialogs/CustomSelect';
import PersonFields, { PERSON_FIELDS, personOf, type PersonValues } from 'controls/Dialogs/PersonFields';
import useForm from 'controls/Dialogs/useForm';
import type { Handover } from 'controls/Dialogs/HandoverDialog';
import ArgonTypography from 'components/ArgonTypography';
import { useRoles } from 'queries/roles';
import { useAddUser } from 'queries/memberships';
import { toCamelCase } from 'utils/stringUtils';

interface AddByEmailValues extends PersonValues {
  roleId?: number | '';
}

interface AddByEmailDialogProps {
  open: boolean;
  setOpen: Dispatch<SetStateAction<boolean>>;
  onAdded: (handover: Handover) => void;
}

const REQUIRED: (keyof AddByEmailValues)[] = [...PERSON_FIELDS, 'roleId'];

// Adds a person who may already sign in to TrackHub elsewhere: the server answers with a temporary
// password for a new address and with an access code for a known one.
function AddByEmailDialog({ open, setOpen, onAdded }: AddByEmailDialogProps) {
  const { t } = useTranslation();
  const [values, handleChange, setValues, setErrors, validate, errors] = useForm<AddByEmailValues>({});
  const { data: roles } = useRoles({ enabled: open });
  const addUser = useAddUser();
  const roleOptions = (roles ?? []).map((role) => ({
    value: role.roleId,
    label: t(`roles.${toCamelCase(role.name)}` as 'roles.manager', { defaultValue: role.name }),
  }));

  const reset = () => {
    setValues({});
    setErrors({});
  };

  const save = async () => {
    if (!validate(REQUIRED)) return;
    const person = personOf(values);
    try {
      const added = await addUser.mutateAsync({ ...person, roleId: Number(values.roleId) });
      reset();
      setOpen(false);
      onAdded({ added, emailAddress: person.emailAddress });
    } catch {
      // Failure is surfaced by the global toast; keep the dialog open.
    }
  };

  return (
    <FormDialog title={t('user.addByEmail')} handleSave={save} handleCancel={reset} open={open} setOpen={setOpen}>
      <form>
        <ArgonTypography component="p" variant="caption" color="secondary">
          {t('user.addByEmailHint')}
        </ArgonTypography>
        <PersonFields idPrefix="addByEmail" values={values} errors={errors} onChange={handleChange} />
        <CustomSelect
          list={roleOptions}
          name="roleId"
          id="addByEmailRoleId"
          label={t('user.role')}
          value={values.roleId ?? ''}
          handleChange={handleChange}
          numericValue
          required
          errorMsg={errors.roleId}
        />
      </form>
    </FormDialog>
  );
}

export default AddByEmailDialog;
