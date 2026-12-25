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
import useForm from 'controls/Dialogs/useForm';
import { useAccountByUser } from 'queries/accounts';
import { useRefreshDocument, useUploadDocument } from 'queries/documents';
import { useRecordProofOfDelivery } from 'queries/trips';
import type { TripDetail } from 'api/tripManagement/trips';
import {
  buildPodPayload,
  newClientEventId,
  POD_REQUIRED_FIELDS,
  podDocumentFields,
  toLocalInput,
} from '../../tripWriteForms';
import type { PodAttachment, PodFormValues } from '../../tripWriteForms';

/** Records a proof of delivery with its uploaded evidence. */
export function usePodForm(selectedTripId: string | null, detail: TripDetail | undefined) {
  const accountId = useAccountByUser().data?.accountId;
  const recordPod = useRecordProofOfDelivery();
  const uploadDocument = useUploadDocument();
  const refreshDocument = useRefreshDocument();

  const [podOpen, setPodOpen] = useState(false);
  const [podValues, podChange, setPodValues, setPodErrors, validatePod, podErrors] = useForm<PodFormValues>({});
  const [podAttachments, setPodAttachments] = useState<PodAttachment[]>([]);
  // Same idempotency contract as the outcome command, on (tripStopId, clientEventId).
  const [podEventId, setPodEventId] = useState('');

  const openPod = (tripStopId: string) => {
    setPodValues({
      tripStopId,
      deliveryId: '',
      capturedAt: toLocalInput(new Date().toISOString()),
    });
    setPodErrors({});
    setPodAttachments([]);
    setPodEventId(newClientEventId());
    setPodOpen(true);
  };

  /**
   * POD evidence is uploaded through the existing document endpoint and linked by id. The
   * document is owned by the trip's transporter.
   */
  const uploadPodFiles = async (files: File[]) => {
    if (!accountId || !detail) return;
    for (const file of files) {
      try {
        const uploaded = await uploadDocument.mutateAsync({
          file,
          fields: podDocumentFields(accountId, detail.trip.transporterId, file.name),
        });
        setPodAttachments((previous) => [
          ...previous,
          {
            documentId: uploaded.documentId,
            fileName: uploaded.fileName,
            scanStatus: uploaded.scanStatus,
          },
        ]);
      } catch {
        // Surfaced by the global toast; the remaining files still upload.
      }
    }
  };

  /** Re-reads the scan verdict — an upload starts `Pending` and turns `Clean`. */
  const refreshPodAttachment = async (documentId: string) => {
    try {
      const document = await refreshDocument.mutateAsync(documentId);
      setPodAttachments((previous) =>
        previous.map((attachment) =>
          attachment.documentId === documentId ? { ...attachment, scanStatus: document.scanStatus } : attachment
        )
      );
    } catch {
      // Surfaced by the global toast.
    }
  };

  const savePod = async () => {
    if (!selectedTripId) return;
    if (!validatePod(POD_REQUIRED_FIELDS)) return;
    try {
      await recordPod.mutateAsync({
        tripId: selectedTripId,
        proofOfDelivery: buildPodPayload(podValues, podAttachments, podEventId),
      });
      setPodOpen(false);
    } catch {
      // POD_DOCUMENT_NOT_CLEAN and the rest surface in the global toast. The
      // dialog — and the clientEventId — survive so a retry stays idempotent.
    }
  };

  return {
    openPod,
    dialogProps: {
      open: podOpen,
      setOpen: setPodOpen,
      handleSubmit: savePod,
      values: podValues,
      handleChange: podChange,
      errors: podErrors,
      deliveries: detail?.stops.find((stop) => stop.tripStopId === podValues.tripStopId)?.deliveries ?? [],
      attachments: podAttachments,
      onUploadFiles: uploadPodFiles,
      onRemoveAttachment: (documentId: string) =>
        setPodAttachments((previous) => previous.filter((attachment) => attachment.documentId !== documentId)),
      onRefreshAttachment: refreshPodAttachment,
      uploading: uploadDocument.isPending,
    },
  };
}
