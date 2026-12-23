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

import { useEffect, useState, useContext, useRef } from "react";
import type { ReactNode } from "react";
import { useTranslation } from 'react-i18next';
import { NameDetail, Description } from "controls/Tables/components/tableComponents";
import Icon from "@mui/material/Icon";
import ArgonTypography from "components/ArgonTypography";
import ArgonBadge from "components/ArgonBadge";
import ArgonButton from "components/ArgonButton";
import { getCredentialByOperator, createCredential, updateCredential } from "api/manager/credential";
import { getAccountByUser } from "api/manager/accounts";
import { getOperatorSyncRuns } from "api/telemetry/operatorHealth";
import type { Credential, CredentialFormInput } from "api/manager/credential";
import { ApiError, ERROR_CODE_I18N, notifyApiError } from "api/core/errors";
import { pingOperator } from "api/router/router";
import {
  useOperatorsByCurrentAccount,
  useCreateOperator,
  useUpdateOperator,
  useDeleteOperator,
  useSetOperatorEnabled,
  useTriggerOperatorDeviceSync,
} from "queries/operators";
import { useProviderCapabilities } from "queries/router";
import type { Operator, OperatorDtoInput, UpdateOperatorDtoInput } from "api/manager/operators";
import type { ListParams } from 'api/core/paging';
import { formatDateTime } from "utils/dateUtils";
import { handleSaveCredential, handleTestCredential } from "layouts/gpsintegration/actions/credentialActions";
import { LoadingContext } from 'LoadingContext';
import { useAuth } from "AuthContext";
import { notifyGpsIntegrationRefresh } from "layouts/gpsintegration/gpsIntegrationEvents";

const SYNC_RUN_POLL_ATTEMPTS = 10;
const SYNC_RUN_POLL_INTERVAL_MS = 2000;

/** Merges an API {@link Operator} (when editing) with the loose fresh-add shape; required fields are enforced by validate(). */
export interface OperatorFormValues {
  operatorId?: string;
  version?: number;
  name?: string;
  description?: string | null;
  phoneNumber?: string | null;
  emailAddress?: string | null;
  address?: string | null;
  contactName?: string | null;
  protocolTypeId?: number;
  syncIntervalMinutes?: number;
  protocolType?: string;
  enabled?: boolean;
  healthStatus?: string;
  lastSuccessfulSyncAt?: string | null;
  lastModified?: string;
}

export interface CredentialFormValues {
  credentialId?: string;
  operatorId?: string;
  uri?: string;
  username?: string | null;
  password?: string | null;
  key?: string | null;
  key2?: string | null;
  protocolTypeId?: number;
}

export interface OperatorTableColumn { name: string; title?: string; align?: "left" | "right" | "center"; }
export type OperatorTableRow = Record<string, ReactNode>;
export interface OperatorTableData { columns: OperatorTableColumn[]; rows: OperatorTableRow[]; }

type BadgeColor = 'primary' | 'secondary' | 'info' | 'success' | 'warning' | 'error' | 'light' | 'dark';

function healthBadgeColor(status: string): BadgeColor {
  switch ((status || '').toUpperCase()) {
    case 'HEALTHY': return 'success';
    case 'DEGRADED': return 'warning';
    case 'OFFLINE': return 'error';
    case 'DISABLED': return 'secondary';
    default: return 'secondary';
  }
}

function useOperatorTableData(
  fetchData: boolean,
  handleEditClick: (operator: OperatorFormValues) => void,
  handleEditCredentialClick: (credential: CredentialFormValues) => void,
  handleDeleteClick: (operatorId: string) => void,
  listParams: ListParams
) {
  const { t } = useTranslation();
  const { data: providers } = useProviderCapabilities({ enabled: fetchData });
  const [open, setOpen] = useState(false);
  const [openCredential, setOpenCredential] = useState(false);
  const [confirmOpen, setConfirmOpen] = useState(false);
  const [testOpen, setTestOpen] = useState(false);
  const [testTitle, setTestTitle] = useState("");
  const [testMessage, setTestMessage] = useState("");
  const [syncingMap, setSyncingMap] = useState<Record<string, boolean>>({});
  const { setLoading } = useContext(LoadingContext);
  const { isAuthenticated } = useAuth();

  const operatorsQuery = useOperatorsByCurrentAccount(listParams, {
    enabled: !!fetchData && isAuthenticated,
  });
  const operators = operatorsQuery.data?.items ?? [];
  const totalCount = operatorsQuery.data?.totalCount ?? 0;
  const createOperator = useCreateOperator();
  const updateOperator = useUpdateOperator();
  const deleteOperator = useDeleteOperator();
  const setOperatorEnabled = useSetOperatorEnabled();
  const triggerOperatorDeviceSync = useTriggerOperatorDeviceSync();

  useEffect(() => {
    setLoading(operatorsQuery.isFetching);
  }, [operatorsQuery.isFetching, setLoading]);

  // Silent op: connectivity failures surface in the test dialog, not the
  // global toast, so call the api function directly and swallow the error.
  const pingFailureKey = useRef<string | undefined>(undefined); // a coded refusal says why the test failed
  const testConnectivity = async (operatorId: string): Promise<boolean> => {
    try {
      return await pingOperator(operatorId);
    } catch (error) {
      pingFailureKey.current = error instanceof ApiError && error.code ? ERROR_CODE_I18N[error.code] : undefined;
      // NOT_FOUND is the expected state of an operator without a credential
      if (process.env.NODE_ENV !== 'production' && (error as { code?: string }).code !== 'NOT_FOUND') console.error(error);
      return false;
    }
  };

  const healthLabel = (status: string | null | undefined): string => {
    const key = (status || 'unknown').toLowerCase();
    return t(`gpsIntegration.health.${key}` as 'gpsIntegration.health.unknown', { defaultValue: status || t('gpsIntegration.health.unknown') });
  };

  const onSave = async (operator: OperatorFormValues) => {
    setLoading(true);
    try {
      // validate(['name','protocolTypeId']) gates this call, so the required
      // create/update input fields are present — assert them at the boundary.
      if (operator.operatorId) {
        await updateOperator.mutateAsync(
          { operatorId: operator.operatorId, ...operator, expectedVersion: operator.version ?? null } as { operatorId: string } & Omit<UpdateOperatorDtoInput, 'operatorId'>
        );
      } else {
        await createOperator.mutateAsync(operator as OperatorDtoInput);
      }
      setOpen(false);
    } catch {
      // Failure is surfaced by the global toast; keep the dialog open so the
      // user can retry without re-entering the values.
    } finally {
      setLoading(false);
    }
  };

  const onDelete = async (operatorId: string) => {
    setLoading(true);
    try {
      await deleteOperator.mutateAsync(operatorId);
      setConfirmOpen(false);
    } catch {
      // Failure is surfaced by the global toast.
    } finally {
      setLoading(false);
    }
  };

  const onSaveCredential = async (credential: CredentialFormValues) => {
    setLoading(true);
    try {
      await handleSaveCredential(
        credential as CredentialFormInput,
        createCredential,
        updateCredential);
      setOpenCredential(false);
      await operatorsQuery.refetch();
      notifyGpsIntegrationRefresh();
    } catch (error) {
      // Keep the credential dialog open on failure so the user can retry.
      notifyApiError(error);
    } finally {
      setLoading(false);
    }
  };

  const handleOpen = (operator: Operator) => {
    handleEditClick(operator);
    setOpen(true);
  };

  const handleOpenCredential = async (operatorId: string, protocolTypeId?: number) => {
    // Silent read: an operator without a stored credential opens an empty form.
    let credential: Credential | undefined;
    try {
      credential = await getCredentialByOperator(operatorId);
    } catch (error) {
      // NOT_FOUND is the expected state of an operator without a credential
      if (process.env.NODE_ENV !== 'production' && (error as { code?: string }).code !== 'NOT_FOUND') console.error(error);
    }
    handleEditCredentialClick({ ...(credential ?? { operatorId }), protocolTypeId });
    setOpenCredential(true);
  };

  const handleOpenDelete = (operatorId: string) => {
    handleDeleteClick(operatorId);
    setConfirmOpen(true);
  };

  const onTestCredential = async (operatorId: string) => {
    setLoading(true);
    pingFailureKey.current = undefined;
    try {
      let result = await handleTestCredential(
        operatorId,
        testConnectivity);
      setTestTitle(t('credential.connectivityTest'));
      setTestMessage(result ? t('credential.testSuccess') : t((pingFailureKey.current ?? 'credential.testError') as 'credential.testError'));
      setTestOpen(true);
    } finally {
      setLoading(false);
    }
  };

  const handleToggleEnabled = async (operator: Operator) => {
    setLoading(true);
    try {
      await setOperatorEnabled.mutateAsync({ operatorId: operator.operatorId, enabled: !operator.enabled });
      notifyGpsIntegrationRefresh();
    } catch {
      // Failure is surfaced by the global toast; the cache is left unchanged.
    } finally {
      setLoading(false);
    }
  };

  // The id of the newest recorded run, or null when there is none yet. Used as the baseline a
  // triggered sync must move past — comparing the run's server timestamp against the browser clock
  // would misreport on any machine whose clock is even slightly behind the server's.
  // undefined means the baseline could not be read; the sync is still triggered, but its result is
  // reported as "started" rather than risking the PREVIOUS run being described as this one.
  const latestSyncRunId = async (operatorId: string): Promise<string | null | undefined> => {
    try {
      const account = await getAccountByUser();
      if (!account?.accountId) return undefined;
      const [run] = await getOperatorSyncRuns(account.accountId, operatorId, 1);
      return run?.operatorSyncRunId ?? null;
    } catch {
      return undefined;
    }
  };

  // The mutation only returns ACCEPTANCE — the sync runs off the request — so poll for the run it
  // produces and describe that. The recorded run is the source of truth for what actually happened.
  const describeCompletedSync = async (operatorId: string, baselineRunId: string | null | undefined): Promise<string> => {
    if (baselineRunId === undefined) {
      return t('gpsIntegration.actions.syncStarted');
    }

    try {
      const account = await getAccountByUser();
      if (account?.accountId) {
        for (let attempt = 0; attempt < SYNC_RUN_POLL_ATTEMPTS; attempt += 1) {
          const [run] = await getOperatorSyncRuns(account.accountId, operatorId, 1);
          if (run && run.operatorSyncRunId !== baselineRunId) {
            // A failed run is reported as such, not as an empty provider account
            if (run.result === 'FAILED') {
              const reason = run.errorCode ? ERROR_CODE_I18N[run.errorCode] : undefined;
              return t((reason ?? 'gpsIntegration.actions.syncNotCompleted') as 'gpsIntegration.actions.syncNotCompleted');
            }
            return (run.devicesSeen ?? 0) === 0
              ? t('gpsIntegration.actions.syncCompletedNoDevices')
              : t('gpsIntegration.actions.syncCompletedCounts', {
                  seen: run.devicesSeen ?? 0,
                  added: run.devicesAdded ?? 0,
                  updated: run.devicesUpdated ?? 0,
                  removed: run.devicesRemoved ?? 0,
                });
          }
          await new Promise(resolve => setTimeout(resolve, SYNC_RUN_POLL_INTERVAL_MS));
        }
        // Still running: accepted is the honest answer, not "completed".
        return t('gpsIntegration.actions.syncStarted');
      }
    } catch {
      // Fall back to the plain confirmation below.
    }
    return t('gpsIntegration.actions.syncCompleted');
  };

  const handleSync = async (operator: Operator, resetDeviceCatalog = false) => {
    setLoading(true);
    try {
      setSyncingMap(prev => ({ ...prev, [operator.operatorId]: true }));
      const baselineRunId = await latestSyncRunId(operator.operatorId);
      const completed = await triggerOperatorDeviceSync.mutateAsync({
        operatorId: operator.operatorId,
        resetDeviceCatalog,
      });
      setTestTitle(t('gpsIntegration.actions.sync'));
      setTestMessage(completed
        ? await describeCompletedSync(operator.operatorId, baselineRunId)
        : t('gpsIntegration.actions.syncNotCompleted'));
      setTestOpen(true);
      notifyGpsIntegrationRefresh();
    } catch {
      // Failure is surfaced by the global toast.
    } finally {
      setSyncingMap(prev => ({ ...prev, [operator.operatorId]: false }));
      setLoading(false);
    }
  };

  const handleResetSync = async (operator: Operator) => {
    if (!window.confirm(t('gpsIntegration.actions.resetSyncConfirm'))) return;
    await handleSync(operator, true);
  };

  const buildTableData = (operators: Operator[]): OperatorTableData => ({
    columns: [
      { name: "name", title:t('operator.name'), align: "left" },
      { name: "description", title:t('operator.description'), align: "left" },
      { name: "contactname", title:t('operator.contactName'), align: "left" },
      { name: "protocoltype", title:t('operator.type'), align: "center" },
      { name: "syncInterval", title:t('gpsIntegration.columns.syncInterval'), align: "center" },
      { name: "enabled", title:t('generic.enabled'), align: "center" },
      { name: "health", title:t('gpsIntegration.columns.health'), align: "center" },
      { name: "lastSuccess", title:t('gpsIntegration.columns.lastSuccess'), align: "center" },
      { name: "modified", title:t('generic.modified'), align: "center" },
      { name: "action", title:t('generic.action'), align: "center" },
      { name: "testcredential", title:t('credential.testCredential'), align: "center" },
      { name: "gpsActions", title:t('gpsIntegration.sections.operators'), align: "center" },
      { name: "id" }
    ],
    rows: operators.map(operator => ({
      name: <NameDetail name={operator.name} detail={operator.emailAddress} />,
      description: <Description description={operator.description} />,
      contactname: <Description description={operator.contactName} />,
      protocoltype: (
        <ArgonBadge variant="gradient" badgeContent={providers?.find((p) => p.protocolTypeId === operator.protocolTypeId)?.displayName ?? operator.protocolType} color="success" size="xs" container />
      ),
      syncInterval: (
        <ArgonTypography variant="caption" color="secondary" fontWeight="medium">
          {operator.syncIntervalMinutes ?? 30}
        </ArgonTypography>
      ),
      enabled: (
        <ArgonBadge
          variant="gradient"
          badgeContent={operator.enabled ? t('generic.yes') : t('generic.no')}
          color={operator.enabled ? 'success' : 'secondary'}
          size="xs"
          container
        />
      ),
      health: (
        <ArgonBadge
          variant="gradient"
          badgeContent={healthLabel(operator.healthStatus)}
          color={healthBadgeColor(operator.healthStatus)}
          size="xs"
          container
        />
      ),
      lastSuccess: (
        <ArgonTypography variant="caption" color="secondary" fontWeight="medium">
          {formatDateTime(operator.lastSuccessfulSyncAt)}
        </ArgonTypography>
      ),
      modified: (
        <ArgonTypography variant="caption" color="secondary" fontWeight="medium">
          {formatDateTime(operator.lastModified)}
        </ArgonTypography>
      ),
      action: (
        <>
            <ArgonButton
                variant="text"
                color="dark"
                onClick={() => handleOpen(operator)}>
              <Icon>edit</Icon>&nbsp;{t('generic.edit')}
            </ArgonButton>
            <ArgonButton variant="text" color="dark" onClick={() => handleToggleEnabled(operator)}>
              <Icon>power_settings_new</Icon>&nbsp;{operator.enabled ? t('generic.disable') : t('generic.enable')}
            </ArgonButton>
            <ArgonButton
              variant="text"
              color="error"
              onClick={() => handleOpenDelete(operator.operatorId)}>
              <Icon>delete</Icon>&nbsp;{t('generic.delete')}
            </ArgonButton>
        </>
      ),
      testcredential: (
        <ArgonButton
            variant="text"
            color="dark"
            iconOnly
            title={t('credential.testCredential')}
            onClick={async() => await onTestCredential(operator.operatorId)}>
          <Icon>check</Icon>
        </ArgonButton>
      ),
      gpsActions: (
        <>
          <ArgonButton variant="text" color="info" onClick={() => handleSync(operator)} disabled={!!syncingMap[operator.operatorId]}>
            <Icon>sync</Icon>&nbsp;{t('gpsIntegration.actions.sync')}
          </ArgonButton>
          <ArgonButton variant="text" color="warning" onClick={async() => await handleOpenCredential(operator.operatorId, operator.protocolTypeId)}>
            <Icon>vpn_key</Icon>&nbsp;{t('credential.title')}
          </ArgonButton>
          <ArgonButton variant="text" color="warning" onClick={() => handleResetSync(operator)} disabled={!!syncingMap[operator.operatorId]}>
            <Icon>restart_alt</Icon>&nbsp;{t('gpsIntegration.actions.resetSync')}
          </ArgonButton>
        </>
      ),
      id: operator.operatorId
    })),
  });

  const data = buildTableData(operators);

  return {
    data,
    totalCount,
    open,
    openCredential,
    confirmOpen,
    testOpen,
    testTitle,
    testMessage,
    onSave,
    onDelete,
    onSaveCredential,
    setOpen,
    setOpenCredential,
    setConfirmOpen,
    setTestOpen
  };
}

export default useOperatorTableData;
