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
import { useCreateDelivery, useDeleteDelivery, useUpdateDelivery, useUpdateDeliveryOutcome } from 'queries/trips';
import type { TripDelivery } from 'api/tripManagement/trips';
import { buildDeliveryPayload, DELIVERY_REQUIRED_FIELDS, newClientEventId } from '../../tripWriteForms';
import type { DeliveryFormValues, DeliveryStatus } from '../../tripWriteForms';

/** The three writes on a delivery: its details, its outcome and its removal. */
export function useDeliveryForms(selectedTripId: string | null) {
  const createDelivery = useCreateDelivery();
  const updateDelivery = useUpdateDelivery();
  const updateDeliveryOutcome = useUpdateDeliveryOutcome();
  const deleteDelivery = useDeleteDelivery();

  const [deliveryOpen, setDeliveryOpen] = useState(false);
  const [deliveryValues, deliveryChange, setDeliveryValues, setDeliveryErrors, validateDelivery, deliveryErrors] =
    useForm<DeliveryFormValues>({});

  const openDelivery = (tripStopId: string, delivery?: TripDelivery) => {
    setDeliveryValues(
      delivery
        ? {
            deliveryId: delivery.deliveryId,
            tripStopId: delivery.tripStopId,
            reference: delivery.reference,
            clientName: delivery.clientName,
            branchName: delivery.branchName,
            productsSummary: delivery.productsSummary,
            observations: delivery.observations,
            sequenceIndex: delivery.sequenceIndex,
          }
        : { tripStopId, sequenceIndex: 0 }
    );
    setDeliveryErrors({});
    setDeliveryOpen(true);
  };

  const saveDelivery = async () => {
    if (!validateDelivery(DELIVERY_REQUIRED_FIELDS)) return;
    const payload = buildDeliveryPayload(deliveryValues);
    try {
      if (deliveryValues.deliveryId) {
        await updateDelivery.mutateAsync({ deliveryId: deliveryValues.deliveryId, delivery: payload });
      } else {
        await createDelivery.mutateAsync({
          tripStopId: deliveryValues.tripStopId as string,
          delivery: payload,
        });
      }
      setDeliveryOpen(false);
    } catch {
      // Surfaced by the global toast; the dialog stays open so nothing is lost.
    }
  };

  const [outcomeDelivery, setOutcomeDelivery] = useState<TripDelivery | null>(null);
  const [outcomeStatus, setOutcomeStatus] = useState<DeliveryStatus>('Delivered');
  const [outcomeObservations, setOutcomeObservations] = useState('');
  // Minted once per outcome attempt and REUSED on retry: the command is
  // idempotent on this id, and a fresh id per attempt would defeat that.
  const [outcomeEventId, setOutcomeEventId] = useState('');

  const openOutcome = (delivery: TripDelivery) => {
    setOutcomeDelivery(delivery);
    setOutcomeStatus((delivery.status as DeliveryStatus) ?? 'Delivered');
    setOutcomeObservations(delivery.observations ?? '');
    setOutcomeEventId(newClientEventId());
  };

  const saveOutcome = async () => {
    if (!selectedTripId || !outcomeDelivery) return;
    try {
      await updateDeliveryOutcome.mutateAsync({
        tripId: selectedTripId,
        deliveryId: outcomeDelivery.deliveryId,
        status: outcomeStatus,
        observations: outcomeObservations.trim() || null,
        clientEventId: outcomeEventId,
      });
      setOutcomeDelivery(null);
    } catch {
      // Keep the dialog — and the SAME clientEventId — open for a retry.
    }
  };

  const [deleteDeliveryTarget, setDeleteDeliveryTarget] = useState<TripDelivery | null>(null);

  const confirmDeleteDelivery = async () => {
    if (deleteDeliveryTarget) {
      await deleteDelivery.mutateAsync(deleteDeliveryTarget.deliveryId).catch(() => undefined);
    }
    setDeleteDeliveryTarget(null);
  };

  return {
    openDelivery,
    openOutcome,
    openDelete: setDeleteDeliveryTarget,
    dialogProps: {
      open: deliveryOpen,
      setOpen: setDeliveryOpen,
      handleSubmit: saveDelivery,
      values: deliveryValues,
      handleChange: deliveryChange,
      errors: deliveryErrors,
    },
    outcomeProps: {
      open: !!outcomeDelivery,
      setOpen: () => setOutcomeDelivery(null),
      handleSubmit: saveOutcome,
      deliveryLabel: outcomeDelivery
        ? [outcomeDelivery.clientName, outcomeDelivery.reference].filter(Boolean).join(' · ')
        : '',
      status: outcomeStatus,
      onStatusChange: setOutcomeStatus,
      observations: outcomeObservations,
      onObservationsChange: setOutcomeObservations,
    },
    deleteProps: {
      open: !!deleteDeliveryTarget,
      setOpen: () => setDeleteDeliveryTarget(null),
      onConfirm: confirmDeleteDelivery,
    },
  };
}
