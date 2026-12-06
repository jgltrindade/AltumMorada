import { z } from 'zod'
import { pagedResultSchema, toQueryString, type PagedResult } from '@/lib/paging'
import { apiRequest } from '@/services/http'
import {
  adjustmentDueItemSchema,
  adjustmentIndexSchema,
  adjustmentSchema,
  chargeDetailSchema,
  chargeGenerationResultSchema,
  chargeListItemSchema,
  chargePreviewItemSchema,
  contractDetailSchema,
  contractListItemSchema,
  contractOfferOptionSchema,
  contractPrefillSchema,
  maintenanceDetailSchema,
  maintenanceListItemSchema,
  occurrenceSchema,
  paymentPreviewSchema,
  transferCalculationResultSchema,
  transferDetailSchema,
  transferListItemSchema,
  transferPreviewItemSchema,
  type Adjustment,
  type AdjustmentDueItem,
  type AdjustmentIndex,
  type AdjustmentListParams,
  type AdjustmentProposeBody,
  type ChargeDetail,
  type ChargeExtraBody,
  type ChargeGenerationResult,
  type ChargeItemType,
  type ChargeListItem,
  type ChargeListParams,
  type ChargePreviewItem,
  type ContractBody,
  type ContractDetail,
  type ContractListItem,
  type ContractListParams,
  type ContractOfferOption,
  type ContractPartyBody,
  type ContractPrefill,
  type ContractStatus,
  type DeductionType,
  type GuaranteeBody,
  type GuaranteeStatus,
  type MaintenanceBody,
  type MaintenanceChargeTo,
  type MaintenanceDetail,
  type MaintenanceListItem,
  type MaintenanceListParams,
  type MaintenanceStatus,
  type Occurrence,
  type OccurrenceStatus,
  type OccurrenceType,
  type PaymentBody,
  type PaymentPreview,
  type TransferCalculationResult,
  type TransferDetail,
  type TransferListItem,
  type TransferListParams,
  type TransferPreviewItem,
  type TransferRequestBody,
} from './schemas'

// ---------------- Contratos ----------------

const contractPageSchema = pagedResultSchema(contractListItemSchema)

export async function listContracts(params: ContractListParams, signal?: AbortSignal): Promise<PagedResult<ContractListItem>> {
  const qs = toQueryString({ search: params.search.trim(), status: params.status, page: params.page, pageSize: params.pageSize })
  return contractPageSchema.parse(await apiRequest<unknown>(`/api/contracts${qs}`, { signal }))
}

export async function getContract(id: number, signal?: AbortSignal): Promise<ContractDetail> {
  return contractDetailSchema.parse(await apiRequest<unknown>(`/api/contracts/${id}`, { signal }))
}

export async function getAdjustmentIndexes(signal?: AbortSignal): Promise<AdjustmentIndex[]> {
  return z.array(adjustmentIndexSchema).parse(await apiRequest<unknown>('/api/contracts/adjustment-indexes', { signal }))
}

export async function getContractOfferOptions(search: string, signal?: AbortSignal): Promise<ContractOfferOption[]> {
  const qs = toQueryString({ search: search.trim() })
  return z.array(contractOfferOptionSchema).parse(await apiRequest<unknown>(`/api/contracts/offer-options${qs}`, { signal }))
}

export async function getContractPrefill(negotiationId: number | null, offerId: number | null, signal?: AbortSignal): Promise<ContractPrefill> {
  const qs = toQueryString({ negotiationId, offerId })
  return contractPrefillSchema.parse(await apiRequest<unknown>(`/api/contracts/prefill${qs}`, { signal }))
}

export async function createContract(body: ContractBody): Promise<ContractDetail> {
  return contractDetailSchema.parse(await apiRequest<unknown>('/api/contracts', { method: 'POST', body }))
}

export async function updateContract(id: number, body: ContractBody): Promise<ContractDetail> {
  return contractDetailSchema.parse(await apiRequest<unknown>(`/api/contracts/${id}`, { method: 'PUT', body }))
}

export async function setContractParties(id: number, parties: ContractPartyBody[], version: number): Promise<ContractDetail> {
  return contractDetailSchema.parse(await apiRequest<unknown>(`/api/contracts/${id}/parties`, { method: 'PUT', body: { parties, version } }))
}

export async function addGuarantee(id: number, body: GuaranteeBody): Promise<ContractDetail> {
  return contractDetailSchema.parse(await apiRequest<unknown>(`/api/contracts/${id}/guarantees`, { method: 'POST', body }))
}

export async function changeGuaranteeStatus(id: number, guaranteeId: number, status: GuaranteeStatus, version: number): Promise<ContractDetail> {
  return contractDetailSchema.parse(
    await apiRequest<unknown>(`/api/contracts/${id}/guarantees/${guaranteeId}/status`, { method: 'POST', body: { status, version } }),
  )
}

export type ContractTransition = 'send-for-signature' | 'back-to-draft' | 'suspend' | 'resume'

export async function transitionContract(id: number, action: ContractTransition, version: number): Promise<ContractDetail> {
  return contractDetailSchema.parse(await apiRequest<unknown>(`/api/contracts/${id}/${action}`, { method: 'POST', body: { version } }))
}

export async function activateContract(id: number, signedAt: string, version: number): Promise<ContractDetail> {
  return contractDetailSchema.parse(await apiRequest<unknown>(`/api/contracts/${id}/activate`, { method: 'POST', body: { signedAt, version } }))
}

export async function terminateContract(
  id: number,
  body: { kind: Extract<ContractStatus, 'Encerrado' | 'Rescindido'>; date: string; reason: string; version: number },
): Promise<ContractDetail> {
  return contractDetailSchema.parse(await apiRequest<unknown>(`/api/contracts/${id}/terminate`, { method: 'POST', body }))
}

export async function deleteContract(id: number): Promise<void> {
  await apiRequest<unknown>(`/api/contracts/${id}`, { method: 'DELETE' })
}

// ---------------- Ocorrências ----------------

export async function listOccurrences(contractId: number, signal?: AbortSignal): Promise<Occurrence[]> {
  return z.array(occurrenceSchema).parse(await apiRequest<unknown>(`/api/contracts/${contractId}/occurrences`, { signal }))
}

export interface OccurrenceBody {
  type: OccurrenceType
  description: string
  occurredOn: string
  responsibleUserId: number | null
  version: number | null
}

export async function createOccurrence(contractId: number, body: OccurrenceBody): Promise<Occurrence> {
  return occurrenceSchema.parse(await apiRequest<unknown>(`/api/contracts/${contractId}/occurrences`, { method: 'POST', body }))
}

export async function updateOccurrence(id: number, body: OccurrenceBody): Promise<Occurrence> {
  return occurrenceSchema.parse(await apiRequest<unknown>(`/api/occurrences/${id}`, { method: 'PUT', body }))
}

export async function closeOccurrence(id: number, status: Extract<OccurrenceStatus, 'Resolvida' | 'Cancelada'>, resolution: string | null, version: number): Promise<Occurrence> {
  return occurrenceSchema.parse(await apiRequest<unknown>(`/api/occurrences/${id}/close`, { method: 'POST', body: { status, resolution, version } }))
}

// ---------------- Cobranças e pagamentos ----------------

const chargePageSchema = pagedResultSchema(chargeListItemSchema)

export async function listCharges(params: ChargeListParams, signal?: AbortSignal): Promise<PagedResult<ChargeListItem>> {
  const qs = toQueryString({
    search: params.search.trim(),
    status: params.status,
    contractId: params.contractId,
    competence: params.competence,
    overdueOnly: params.overdueOnly || null,
    openOnly: params.openOnly || null,
    page: params.page,
    pageSize: params.pageSize,
  })
  return chargePageSchema.parse(await apiRequest<unknown>(`/api/charges${qs}`, { signal }))
}

export async function getCharge(id: number, signal?: AbortSignal): Promise<ChargeDetail> {
  return chargeDetailSchema.parse(await apiRequest<unknown>(`/api/charges/${id}`, { signal }))
}

export async function previewCharges(competence: string, contractIds: number[] | null): Promise<ChargePreviewItem[]> {
  return z.array(chargePreviewItemSchema).parse(await apiRequest<unknown>('/api/charges/preview', { method: 'POST', body: { competence, contractIds } }))
}

export async function generateCharges(competence: string, contractIds: number[] | null, extras: ChargeExtraBody[]): Promise<ChargeGenerationResult> {
  return chargeGenerationResultSchema.parse(
    await apiRequest<unknown>('/api/charges/generate', { method: 'POST', body: { competence, contractIds, extras } }),
  )
}

export async function addChargeItem(id: number, body: { type: ChargeItemType; description: string; amount: number; version: number }): Promise<ChargeDetail> {
  return chargeDetailSchema.parse(await apiRequest<unknown>(`/api/charges/${id}/items`, { method: 'POST', body }))
}

export async function cancelCharge(id: number, reason: string, version: number): Promise<ChargeDetail> {
  return chargeDetailSchema.parse(await apiRequest<unknown>(`/api/charges/${id}/cancel`, { method: 'POST', body: { reason, version } }))
}

export async function previewPayment(id: number, paymentDate: string, signal?: AbortSignal): Promise<PaymentPreview> {
  return paymentPreviewSchema.parse(await apiRequest<unknown>(`/api/charges/${id}/payments/preview`, { method: 'POST', body: { paymentDate }, signal }))
}

export async function registerPayment(id: number, body: PaymentBody): Promise<ChargeDetail> {
  return chargeDetailSchema.parse(await apiRequest<unknown>(`/api/charges/${id}/payments`, { method: 'POST', body }))
}

export async function reversePayment(id: number, paymentId: number, reason: string): Promise<ChargeDetail> {
  return chargeDetailSchema.parse(await apiRequest<unknown>(`/api/charges/${id}/payments/${paymentId}/reverse`, { method: 'POST', body: { reason } }))
}

// ---------------- Reajustes ----------------

const adjustmentPageSchema = pagedResultSchema(adjustmentSchema)

export async function listAdjustments(params: AdjustmentListParams, signal?: AbortSignal): Promise<PagedResult<Adjustment>> {
  const qs = toQueryString({ contractId: params.contractId, status: params.status, page: params.page, pageSize: params.pageSize })
  return adjustmentPageSchema.parse(await apiRequest<unknown>(`/api/adjustments${qs}`, { signal }))
}

export async function getDueAdjustments(signal?: AbortSignal): Promise<AdjustmentDueItem[]> {
  return z.array(adjustmentDueItemSchema).parse(await apiRequest<unknown>('/api/adjustments/due', { signal }))
}

export async function proposeAdjustment(body: AdjustmentProposeBody): Promise<Adjustment> {
  return adjustmentSchema.parse(await apiRequest<unknown>('/api/adjustments', { method: 'POST', body }))
}

export type AdjustmentDecision = 'approve' | 'reject' | 'cancel' | 'apply'

export async function decideAdjustment(id: number, decision: AdjustmentDecision, reason: string | null, version: number): Promise<Adjustment> {
  return adjustmentSchema.parse(await apiRequest<unknown>(`/api/adjustments/${id}/${decision}`, { method: 'POST', body: { reason, version } }))
}

// ---------------- Repasses ----------------

const transferPageSchema = pagedResultSchema(transferListItemSchema)

export async function listTransfers(params: TransferListParams, signal?: AbortSignal): Promise<PagedResult<TransferListItem>> {
  const qs = toQueryString({ status: params.status, contractId: params.contractId, page: params.page, pageSize: params.pageSize })
  return transferPageSchema.parse(await apiRequest<unknown>(`/api/transfers${qs}`, { signal }))
}

export async function getTransfer(id: number, signal?: AbortSignal): Promise<TransferDetail> {
  return transferDetailSchema.parse(await apiRequest<unknown>(`/api/transfers/${id}`, { signal }))
}

export async function previewTransfers(body: TransferRequestBody): Promise<TransferPreviewItem[]> {
  return z.array(transferPreviewItemSchema).parse(await apiRequest<unknown>('/api/transfers/preview', { method: 'POST', body }))
}

export async function calculateTransfers(body: TransferRequestBody): Promise<TransferCalculationResult> {
  return transferCalculationResultSchema.parse(await apiRequest<unknown>('/api/transfers/calculate', { method: 'POST', body }))
}

export async function addDeduction(
  id: number,
  body: { type: DeductionType; description: string; amount: number; maintenanceRequestId: number | null; version: number },
): Promise<TransferDetail> {
  return transferDetailSchema.parse(await apiRequest<unknown>(`/api/transfers/${id}/deductions`, { method: 'POST', body }))
}

export async function removeDeduction(id: number, deductionId: number): Promise<TransferDetail> {
  return transferDetailSchema.parse(await apiRequest<unknown>(`/api/transfers/${id}/deductions/${deductionId}`, { method: 'DELETE' }))
}

export async function approveTransfer(id: number, version: number): Promise<TransferDetail> {
  return transferDetailSchema.parse(await apiRequest<unknown>(`/api/transfers/${id}/approve`, { method: 'POST', body: { version } }))
}

export async function markTransferPaid(id: number, paidAt: string, reference: string, version: number): Promise<TransferDetail> {
  return transferDetailSchema.parse(await apiRequest<unknown>(`/api/transfers/${id}/mark-paid`, { method: 'POST', body: { paidAt, reference, version } }))
}

export async function cancelTransfer(id: number, reason: string, version: number): Promise<TransferDetail> {
  return transferDetailSchema.parse(await apiRequest<unknown>(`/api/transfers/${id}/cancel`, { method: 'POST', body: { reason, version } }))
}

// ---------------- Manutenções ----------------

const maintenancePageSchema = pagedResultSchema(maintenanceListItemSchema)

export async function listMaintenance(params: MaintenanceListParams, signal?: AbortSignal): Promise<PagedResult<MaintenanceListItem>> {
  const qs = toQueryString({
    search: params.search.trim(),
    status: params.status,
    priority: params.priority,
    contractId: params.contractId,
    openOnly: params.openOnly || null,
    page: params.page,
    pageSize: params.pageSize,
  })
  return maintenancePageSchema.parse(await apiRequest<unknown>(`/api/maintenance${qs}`, { signal }))
}

export async function getMaintenance(id: number, signal?: AbortSignal): Promise<MaintenanceDetail> {
  return maintenanceDetailSchema.parse(await apiRequest<unknown>(`/api/maintenance/${id}`, { signal }))
}

export async function createMaintenance(body: MaintenanceBody): Promise<MaintenanceDetail> {
  return maintenanceDetailSchema.parse(await apiRequest<unknown>('/api/maintenance', { method: 'POST', body }))
}

export async function updateMaintenance(id: number, body: MaintenanceBody): Promise<MaintenanceDetail> {
  return maintenanceDetailSchema.parse(await apiRequest<unknown>(`/api/maintenance/${id}`, { method: 'PUT', body }))
}

export async function changeMaintenanceStatus(
  id: number,
  body: { status: MaintenanceStatus; comment: string | null; costAmount: number | null; chargeTo: MaintenanceChargeTo | null; version: number },
): Promise<MaintenanceDetail> {
  return maintenanceDetailSchema.parse(await apiRequest<unknown>(`/api/maintenance/${id}/status`, { method: 'POST', body }))
}
