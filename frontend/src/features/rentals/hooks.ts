import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import * as api from './api'
import type {
  AdjustmentListParams,
  AdjustmentProposeBody,
  ChargeExtraBody,
  ChargeItemType,
  ChargeListParams,
  ContractBody,
  ContractListParams,
  ContractPartyBody,
  DeductionType,
  GuaranteeBody,
  GuaranteeStatus,
  MaintenanceBody,
  MaintenanceChargeTo,
  MaintenanceListParams,
  MaintenanceStatus,
  OccurrenceStatus,
  PaymentBody,
  TransferListParams,
  TransferRequestBody,
} from './schemas'

export const rentalKeys = {
  contracts: ['contracts'] as const,
  contractList: (p: ContractListParams) => ['contracts', 'list', p] as const,
  contract: (id: number) => ['contracts', 'detail', id] as const,
  indexes: ['contracts', 'adjustment-indexes'] as const,
  offerOptions: (search: string) => ['contracts', 'offer-options', search] as const,
  prefill: (negotiationId: number | null, offerId: number | null) => ['contracts', 'prefill', negotiationId, offerId] as const,
  occurrences: (contractId: number) => ['contracts', 'occurrences', contractId] as const,
  charges: ['charges'] as const,
  chargeList: (p: ChargeListParams) => ['charges', 'list', p] as const,
  charge: (id: number) => ['charges', 'detail', id] as const,
  paymentPreview: (id: number, date: string) => ['charges', 'payment-preview', id, date] as const,
  adjustments: ['adjustments'] as const,
  adjustmentList: (p: AdjustmentListParams) => ['adjustments', 'list', p] as const,
  adjustmentsDue: ['adjustments', 'due'] as const,
  transfers: ['transfers'] as const,
  transferList: (p: TransferListParams) => ['transfers', 'list', p] as const,
  transfer: (id: number) => ['transfers', 'detail', id] as const,
  maintenance: ['maintenance'] as const,
  maintenanceList: (p: MaintenanceListParams) => ['maintenance', 'list', p] as const,
  maintenanceDetail: (id: number) => ['maintenance', 'detail', id] as const,
}

/**
 * Contrato, cobranças, reajustes, repasses e manutenções se afetam (ativação ocupa a oferta e fecha a negociação;
 * pagamentos alimentam repasses; reajuste muda o aluguel): qualquer alteração invalida todo o módulo.
 */
function useInvalidateRentals() {
  const queryClient = useQueryClient()
  return () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: rentalKeys.contracts }),
      queryClient.invalidateQueries({ queryKey: rentalKeys.charges }),
      queryClient.invalidateQueries({ queryKey: rentalKeys.adjustments }),
      queryClient.invalidateQueries({ queryKey: rentalKeys.transfers }),
      queryClient.invalidateQueries({ queryKey: rentalKeys.maintenance }),
      queryClient.invalidateQueries({ queryKey: ['properties'] }),
      queryClient.invalidateQueries({ queryKey: ['negotiations'] }),
      queryClient.invalidateQueries({ queryKey: ['leads'] }),
    ])
}

// ---------------- Contratos ----------------

export function useContracts(params: ContractListParams, enabled = true) {
  return useQuery({ queryKey: rentalKeys.contractList(params), queryFn: ({ signal }) => api.listContracts(params, signal), placeholderData: keepPreviousData, enabled })
}

export function useContract(id: number) {
  return useQuery({ queryKey: rentalKeys.contract(id), queryFn: ({ signal }) => api.getContract(id, signal), staleTime: 0 })
}

export function useAdjustmentIndexes() {
  return useQuery({ queryKey: rentalKeys.indexes, queryFn: ({ signal }) => api.getAdjustmentIndexes(signal), staleTime: 10 * 60_000 })
}

export function useContractOfferOptions(search: string, enabled: boolean) {
  return useQuery({ queryKey: rentalKeys.offerOptions(search), queryFn: ({ signal }) => api.getContractOfferOptions(search, signal), enabled, placeholderData: keepPreviousData })
}

export function useContractPrefill(negotiationId: number | null, offerId: number | null) {
  return useQuery({
    queryKey: rentalKeys.prefill(negotiationId, offerId),
    queryFn: ({ signal }) => api.getContractPrefill(negotiationId, offerId, signal),
    enabled: negotiationId !== null || offerId !== null,
    staleTime: 0,
    retry: false,
  })
}

export function useSaveContract() {
  const invalidate = useInvalidateRentals()
  return useMutation({
    mutationFn: ({ id, body }: { id: number | null; body: ContractBody }) => (id === null ? api.createContract(body) : api.updateContract(id, body)),
    onSuccess: invalidate,
  })
}

export function useSetContractParties(id: number) {
  const invalidate = useInvalidateRentals()
  return useMutation({
    mutationFn: ({ parties, version }: { parties: ContractPartyBody[]; version: number }) => api.setContractParties(id, parties, version),
    onSuccess: invalidate,
  })
}

export function useAddGuarantee(id: number) {
  const invalidate = useInvalidateRentals()
  return useMutation({ mutationFn: (body: GuaranteeBody) => api.addGuarantee(id, body), onSuccess: invalidate })
}

export function useChangeGuaranteeStatus(id: number) {
  const invalidate = useInvalidateRentals()
  return useMutation({
    mutationFn: ({ guaranteeId, status, version }: { guaranteeId: number; status: GuaranteeStatus; version: number }) =>
      api.changeGuaranteeStatus(id, guaranteeId, status, version),
    onSuccess: invalidate,
  })
}

export function useTransitionContract(id: number) {
  const invalidate = useInvalidateRentals()
  return useMutation({
    mutationFn: ({ action, version }: { action: api.ContractTransition; version: number }) => api.transitionContract(id, action, version),
    onSuccess: invalidate,
  })
}

export function useActivateContract(id: number) {
  const invalidate = useInvalidateRentals()
  return useMutation({
    mutationFn: ({ signedAt, version }: { signedAt: string; version: number }) => api.activateContract(id, signedAt, version),
    onSuccess: invalidate,
  })
}

export function useTerminateContract(id: number) {
  const invalidate = useInvalidateRentals()
  return useMutation({ mutationFn: (body: Parameters<typeof api.terminateContract>[1]) => api.terminateContract(id, body), onSuccess: invalidate })
}

export function useDeleteContract() {
  const invalidate = useInvalidateRentals()
  return useMutation({ mutationFn: (id: number) => api.deleteContract(id), onSuccess: invalidate })
}

// ---------------- Ocorrências ----------------

export function useOccurrences(contractId: number, enabled = true) {
  return useQuery({ queryKey: rentalKeys.occurrences(contractId), queryFn: ({ signal }) => api.listOccurrences(contractId, signal), enabled })
}

export function useSaveOccurrence(contractId: number) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, body }: { id: number | null; body: api.OccurrenceBody }) =>
      id === null ? api.createOccurrence(contractId, body) : api.updateOccurrence(id, body),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: rentalKeys.occurrences(contractId) }),
  })
}

export function useCloseOccurrence(contractId: number) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, status, resolution, version }: { id: number; status: Extract<OccurrenceStatus, 'Resolvida' | 'Cancelada'>; resolution: string | null; version: number }) =>
      api.closeOccurrence(id, status, resolution, version),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: rentalKeys.occurrences(contractId) }),
  })
}

// ---------------- Cobranças e pagamentos ----------------

export function useCharges(params: ChargeListParams, enabled = true) {
  return useQuery({ queryKey: rentalKeys.chargeList(params), queryFn: ({ signal }) => api.listCharges(params, signal), placeholderData: keepPreviousData, enabled })
}

export function useCharge(id: number) {
  return useQuery({ queryKey: rentalKeys.charge(id), queryFn: ({ signal }) => api.getCharge(id, signal), staleTime: 0 })
}

export function usePreviewCharges() {
  return useMutation({ mutationFn: ({ competence, contractIds }: { competence: string; contractIds: number[] | null }) => api.previewCharges(competence, contractIds) })
}

export function useGenerateCharges() {
  const invalidate = useInvalidateRentals()
  return useMutation({
    mutationFn: ({ competence, contractIds, extras }: { competence: string; contractIds: number[] | null; extras: ChargeExtraBody[] }) =>
      api.generateCharges(competence, contractIds, extras),
    onSuccess: invalidate,
  })
}

export function useAddChargeItem(id: number) {
  const invalidate = useInvalidateRentals()
  return useMutation({
    mutationFn: (body: { type: ChargeItemType; description: string; amount: number; version: number }) => api.addChargeItem(id, body),
    onSuccess: invalidate,
  })
}

export function useCancelCharge(id: number) {
  const invalidate = useInvalidateRentals()
  return useMutation({ mutationFn: ({ reason, version }: { reason: string; version: number }) => api.cancelCharge(id, reason, version), onSuccess: invalidate })
}

export function usePaymentPreview(id: number, paymentDate: string, enabled: boolean) {
  return useQuery({
    queryKey: rentalKeys.paymentPreview(id, paymentDate),
    queryFn: ({ signal }) => api.previewPayment(id, paymentDate, signal),
    enabled,
    staleTime: 0,
    retry: false,
  })
}

export function useRegisterPayment(id: number) {
  const invalidate = useInvalidateRentals()
  return useMutation({ mutationFn: (body: PaymentBody) => api.registerPayment(id, body), onSuccess: invalidate })
}

export function useReversePayment(id: number) {
  const invalidate = useInvalidateRentals()
  return useMutation({ mutationFn: ({ paymentId, reason }: { paymentId: number; reason: string }) => api.reversePayment(id, paymentId, reason), onSuccess: invalidate })
}

// ---------------- Reajustes ----------------

export function useAdjustments(params: AdjustmentListParams, enabled = true) {
  return useQuery({ queryKey: rentalKeys.adjustmentList(params), queryFn: ({ signal }) => api.listAdjustments(params, signal), placeholderData: keepPreviousData, enabled })
}

export function useDueAdjustments(enabled = true) {
  return useQuery({ queryKey: rentalKeys.adjustmentsDue, queryFn: ({ signal }) => api.getDueAdjustments(signal), enabled })
}

export function useProposeAdjustment() {
  const invalidate = useInvalidateRentals()
  return useMutation({ mutationFn: (body: AdjustmentProposeBody) => api.proposeAdjustment(body), onSuccess: invalidate })
}

export function useDecideAdjustment() {
  const invalidate = useInvalidateRentals()
  return useMutation({
    mutationFn: ({ id, decision, reason, version }: { id: number; decision: api.AdjustmentDecision; reason: string | null; version: number }) =>
      api.decideAdjustment(id, decision, reason, version),
    onSuccess: invalidate,
  })
}

// ---------------- Repasses ----------------

export function useTransfers(params: TransferListParams, enabled = true) {
  return useQuery({ queryKey: rentalKeys.transferList(params), queryFn: ({ signal }) => api.listTransfers(params, signal), placeholderData: keepPreviousData, enabled })
}

export function useTransfer(id: number) {
  return useQuery({ queryKey: rentalKeys.transfer(id), queryFn: ({ signal }) => api.getTransfer(id, signal), staleTime: 0 })
}

export function usePreviewTransfers() {
  return useMutation({ mutationFn: (body: TransferRequestBody) => api.previewTransfers(body) })
}

export function useCalculateTransfers() {
  const invalidate = useInvalidateRentals()
  return useMutation({ mutationFn: (body: TransferRequestBody) => api.calculateTransfers(body), onSuccess: invalidate })
}

export function useTransferActions(id: number) {
  const invalidate = useInvalidateRentals()
  const addDeduction = useMutation({
    mutationFn: (body: { type: DeductionType; description: string; amount: number; maintenanceRequestId: number | null; version: number }) =>
      api.addDeduction(id, body),
    onSuccess: invalidate,
  })
  const removeDeduction = useMutation({ mutationFn: (deductionId: number) => api.removeDeduction(id, deductionId), onSuccess: invalidate })
  const approve = useMutation({ mutationFn: (version: number) => api.approveTransfer(id, version), onSuccess: invalidate })
  const markPaid = useMutation({
    mutationFn: ({ paidAt, reference, version }: { paidAt: string; reference: string; version: number }) => api.markTransferPaid(id, paidAt, reference, version),
    onSuccess: invalidate,
  })
  const cancel = useMutation({ mutationFn: ({ reason, version }: { reason: string; version: number }) => api.cancelTransfer(id, reason, version), onSuccess: invalidate })
  return { addDeduction, removeDeduction, approve, markPaid, cancel }
}

// ---------------- Manutenções ----------------

export function useMaintenanceList(params: MaintenanceListParams, enabled = true) {
  return useQuery({ queryKey: rentalKeys.maintenanceList(params), queryFn: ({ signal }) => api.listMaintenance(params, signal), placeholderData: keepPreviousData, enabled })
}

export function useMaintenance(id: number) {
  return useQuery({ queryKey: rentalKeys.maintenanceDetail(id), queryFn: ({ signal }) => api.getMaintenance(id, signal), staleTime: 0 })
}

export function useSaveMaintenance() {
  const invalidate = useInvalidateRentals()
  return useMutation({
    mutationFn: ({ id, body }: { id: number | null; body: MaintenanceBody }) => (id === null ? api.createMaintenance(body) : api.updateMaintenance(id, body)),
    onSuccess: invalidate,
  })
}

export function useChangeMaintenanceStatus(id: number) {
  const invalidate = useInvalidateRentals()
  return useMutation({
    mutationFn: (body: { status: MaintenanceStatus; comment: string | null; costAmount: number | null; chargeTo: MaintenanceChargeTo | null; version: number }) =>
      api.changeMaintenanceStatus(id, body),
    onSuccess: invalidate,
  })
}
