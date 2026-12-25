/**
* Copyright (c) 2025 Sergio Hernandez. All rights reserved.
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

import { useEffect, useMemo, useState, useContext } from "react";
import type { ReactNode } from "react";
import { useTranslation } from 'react-i18next';
import { NameDetail } from "controls/Tables/components/tableComponents";
import Icon from "@mui/material/Icon";
import ArgonTypography from "components/ArgonTypography";
import ArgonButton from "components/ArgonButton";
import {
  useUsersByAccount,
  useUpdateUser,
  useCreateUserWithAccess,
  useCurrentUser,
  useDeleteUser,
  useUpdatePassword,
  useUnlockUser,
} from "queries/users";
import { isEmailInUseError } from "api/security/users";
import type { AccountUser, CreateUserDtoInput, UpdateUserDtoInput } from "api/security/users";
import { useIssueAccessCode } from "queries/memberships";
import type { Handover } from "controls/Dialogs/HandoverDialog";
import Chip from "@mui/material/Chip";
import type { ListParams } from "api/core/paging";
import { LoadingContext } from 'LoadingContext';
import { useAuth } from "AuthContext";

export interface UserFormValues {
  userId?: string;
  username?: string;
  emailAddress?: string;
  firstName?: string;
  secondName?: string | null;
  lastName?: string;
  secondSurname?: string | null;
  dob?: string | null;
  active?: boolean;
  integrationUser?: boolean;
  password?: string;
  lockedUntil?: string | null;
  // Chosen when the user is created
  roleId?: number | '';
  groupIds?: string;
}

export interface PasswordFormValues {
  userId?: string;
  password?: string;
}

export interface UserTableColumn { name: string; title?: string; align?: "left" | "right" | "center"; width?: string; }
export type UserTableRow = Record<string, ReactNode>;
export interface UserTableData { columns: UserTableColumn[]; rows: UserTableRow[]; }

export interface UserTableCallbacks {
  /** A new access code was issued; it is shown once. */
  onHandover: (handover: Handover) => void;
  /** The address typed in the create form already signs in to TrackHub. */
  onEmailInUse: () => void;
}

function useUserTableData(
  fetchData: boolean,
  handleEditClick: (user: UserFormValues) => void,
  handleUpdatePasswordClick: (user: PasswordFormValues) => void,
  handleDeleteClick: (userId: string) => void,
  listParams: ListParams,
  callbacks: UserTableCallbacks
) {
  const { t } = useTranslation();
  const [open, setOpen] = useState(false);
  const [openPassword, setOpenPassword] = useState(false);
  const [confirmOpen, setConfirmOpen] = useState(false);
  const { setLoading } = useContext(LoadingContext);
  const { isAuthenticated } = useAuth();

  const usersQuery = useUsersByAccount(listParams, {
    enabled: !!fetchData && isAuthenticated,
  });
  const users = usersQuery.data?.items ?? [];
  const totalCount = usersQuery.data?.totalCount ?? 0;
  const createUser = useCreateUserWithAccess(); // role and groups in the same save
  const updateUser = useUpdateUser();
  const deleteUser = useDeleteUser();
  const updatePassword = useUpdatePassword();
  const unlockUser = useUnlockUser();
  const issueAccessCode = useIssueAccessCode();
  const ownUserId = useCurrentUser({ enabled: isAuthenticated }).data?.userId; // nobody deletes their own user

  useEffect(() => {
    setLoading(usersQuery.isFetching);
  }, [usersQuery.isFetching, setLoading]);

  const isLocked = (user: AccountUser) => !!user.lockedUntil && new Date(user.lockedUntil) > new Date();

  const onUnlock = async (userId: string) => {
    setLoading(true);
    try {
      await unlockUser.mutateAsync(userId);
    } catch {
      // Failure is surfaced by the global toast.
    } finally {
      setLoading(false);
    }
  };

  const onNewCode = async (user: AccountUser) => {
    setLoading(true);
    try {
      const accessCode = await issueAccessCode.mutateAsync(user.userId);
      callbacks.onHandover({ added: { accessCode }, emailAddress: user.emailAddress });
    } catch {
      // Failure is surfaced by the global toast.
    } finally {
      setLoading(false);
    }
  };

  const onSave = async (user: UserFormValues) => {
    setLoading(true);
    try {
      if (user.userId) {
        await updateUser.mutateAsync(user as Omit<UpdateUserDtoInput, 'userId'> & { userId: string });
      } else {
        const { roleId, groupIds, ...newUser } = user;
        await createUser.mutateAsync({ user: newUser as CreateUserDtoInput, roleId: roleId || null, groupIds: (groupIds ?? '').split(',').filter(Boolean).map(Number) });
      }
      setOpen(false);
    } catch (error) {
      // Failure is surfaced by the global toast; keep the dialog open.
      if (!user.userId && isEmailInUseError(error)) callbacks.onEmailInUse();
    } finally {
      setLoading(false);
    }
  };

  const onDelete = async (userId: string) => {
    setLoading(true);
    try {
      await deleteUser.mutateAsync(userId);
      setConfirmOpen(false);
    } catch {
      // Failure is surfaced by the global toast.
    } finally {
      setLoading(false);
    }
  };

  const onSavePassword = async (user: PasswordFormValues) => {
    setLoading(true);
    try {
      await updatePassword.mutateAsync({ userId: user.userId as string, password: user.password as string });
      setOpenPassword(false);
    } catch {
      // Failure is surfaced by the global toast; keep the dialog open.
    } finally {
      setLoading(false);
    }
  };

  const handleOpen = (user: AccountUser) => {
    handleEditClick(user);
    setOpen(true);
  };

  const handleOpenPassword = async (userId: string) => {
    const user = { userId };
    handleUpdatePasswordClick(user);
    setOpenPassword(true);
  };

  const handleOpenDelete = (userId: string) => {
    handleDeleteClick(userId);
    setConfirmOpen(true);
  };

  // Until the person enters the access code, this account can neither unlock nor reset their sign-in.
  const statusOf = (user: AccountUser): ReactNode => {
    if (user.linkPending) {
      return (
        <>
          <Chip size="small" color="warning" variant="outlined" label={t('user.accessCodePending')} data-testid="access-code-pending" />
          <ArgonButton variant="text" color="dark" onClick={async () => await onNewCode(user)}>
            <Icon>vpn_key</Icon>&nbsp;{t('user.newCode')}
          </ArgonButton>
        </>
      );
    }
    if (isLocked(user)) {
      return (
        <ArgonButton variant="text" color="warning" onClick={async () => await onUnlock(user.userId)}>
          <Icon>lock_open</Icon>&nbsp;{t('user.unlock')}
        </ArgonButton>
      );
    }
    return (
      <ArgonTypography variant="caption" color="secondary" fontWeight="medium">
        {t('generic.active')}
      </ArgonTypography>
    );
  };

  const buildTableData = (users: AccountUser[]): UserTableData => ({
    columns: [
      { name: "user", title:t('user.username'), align: "left", width: "30%" },
      { name: "firstName", title:t('user.firstName'), align: "left" },
      { name: "lastName", title:t('user.lastName'), align: "left" },
      { name: "status", title:t('user.status'), align: "center" },
      { name: "action", title:t('generic.action'), align: "center" },
      { name: "password", title:t('user.password'), align: "center" },
      { name: "id" }
    ],
    rows: users.map(user => ({
      user: <NameDetail name={user.emailAddress} detail={user.username} />,
      firstName: <NameDetail name={user.firstName} detail={user.secondName || ''} />,
      lastName: <NameDetail name={user.lastName} detail={user.secondSurname || ''} />,
      status: statusOf(user),
      action: (
        <>
            <ArgonButton
                variant="text"
                color="dark"
                onClick={() => handleOpen(user)}>
              <Icon>edit</Icon>&nbsp;{t('generic.edit')}
            </ArgonButton>
            {user.userId !== ownUserId && (
            <ArgonButton
              variant="text"
              color="error"
              onClick={() => handleOpenDelete(user.userId)}>
              <Icon>delete</Icon>&nbsp;{t('generic.delete')}
            </ArgonButton>
            )}
        </>
      ),
      password: !user.linkPending && (
        <ArgonTypography
          component="a"
          href="#"
          variant="caption"
          color="secondary"
          fontWeight="medium"
          onClick={async() => await handleOpenPassword(user.userId)}
        >
          {t('user.password')}
        </ArgonTypography>
      ),
      id: user.userId
    })),
  });

  const data = useMemo(
    () => buildTableData(users),
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [users, t]
  );

  return {
    data,
    totalCount,
    open,
    openPassword,
    confirmOpen,
    onSave,
    onDelete,
    onSavePassword,
    setOpen,
    setOpenPassword,
    setConfirmOpen };
}

export default useUserTableData;
