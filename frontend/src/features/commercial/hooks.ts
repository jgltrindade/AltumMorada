import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import type { OfferPurpose } from '@/features/shared/real-estate'
import * as api from './api'
import type { LeadListParams, LeadNoteKind, LeadRequestBody, LeadStage, NegotiationListParams, NegotiationStatus, ProposalStatus, VisitListParams, VisitStatus } from './schemas'

export const commercialKeys = {
  leads: ['leads'] as const,
  leadList: (p: LeadListParams) => ['leads', 'list', p] as const,
  leadBoard: (p: object) => ['leads', 'board', p] as const,
  lead: (id: number) => ['leads', 'detail', id] as const,
  clientMatches: (id: number) => ['leads', 'client-matches', id] as const,
  presence: ['presence'] as const,
  roulette: ['presence', 'status'] as const,
  myPresence: ['presence', 'me'] as const,
  negotiations: ['negotiations'] as const,
  negotiationList: (p: object) => ['negotiations', 'list', p] as const,
  negotiation: (id: number) => ['negotiations', 'detail', id] as const,
  availableOffers: (search: string, purpose: OfferPurpose | null) => ['negotiations', 'available-offers', search, purpose] as const,
  visits: ['visits'] as const,
  visitList: (p: VisitListParams) => ['visits', 'list', p] as const,
}

/**
 * Leads, negociações e visitas se afetam (etapa do lead avança com visita/proposta/venda; roleta muda responsáveis):
 * qualquer alteração comercial invalida os três conjuntos e a fila.
 */
function useInvalidateCommercial() {
  const queryClient = useQueryClient()
  return () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: commercialKeys.leads }),
      queryClient.invalidateQueries({ queryKey: commercialKeys.negotiations }),
      queryClient.invalidateQueries({ queryKey: commercialKeys.visits }),
      queryClient.invalidateQueries({ queryKey: commercialKeys.presence }),
      queryClient.invalidateQueries({ queryKey: ['clients'] }),
      queryClient.invalidateQueries({ queryKey: ['properties'] }),
    ])
}

// ---------------- Leads ----------------

export function useLeads(params: LeadListParams, enabled = true) {
  return useQuery({ queryKey: commercialKeys.leadList(params), queryFn: ({ signal }) => api.listLeads(params, signal), placeholderData: keepPreviousData, enabled })
}

export function useLeadBoard(params: Pick<LeadListParams, 'search' | 'source' | 'brokerId' | 'unassigned'>, enabled = true) {
  return useQuery({ queryKey: commercialKeys.leadBoard(params), queryFn: ({ signal }) => api.getLeadBoard(params, signal), placeholderData: keepPreviousData, enabled })
}

export function useLead(id: number) {
  return useQuery({ queryKey: commercialKeys.lead(id), queryFn: ({ signal }) => api.getLead(id, signal), staleTime: 0 })
}

export function useClientMatches(id: number, enabled: boolean) {
  return useQuery({ queryKey: commercialKeys.clientMatches(id), queryFn: ({ signal }) => api.getClientMatches(id, signal), enabled })
}

export function useSaveLead() {
  const invalidate = useInvalidateCommercial()
  return useMutation({
    mutationFn: ({ id, body, version }: { id: number | null; body: LeadRequestBody; version?: number }) =>
      id === null ? api.createLead(body) : api.updateLead(id, { ...body, version: version ?? 0 }),
    onSuccess: invalidate,
  })
}

export function useChangeLeadStage() {
  const invalidate = useInvalidateCommercial()
  return useMutation({
    mutationFn: ({ id, stage, lostReason, version }: { id: number; stage: LeadStage; lostReason: string | null; version: number }) =>
      api.changeLeadStage(id, stage, lostReason, version),
    onSuccess: invalidate,
  })
}

export function useAddLeadNote(id: number) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ kind, content }: { kind: LeadNoteKind; content: string }) => api.addLeadNote(id, kind, content),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: commercialKeys.lead(id) }),
  })
}

export function useAssignLead() {
  const invalidate = useInvalidateCommercial()
  return useMutation({
    mutationFn: ({ id, brokerId, version }: { id: number; brokerId: number; version: number }) => api.assignLead(id, brokerId, version),
    onSuccess: invalidate,
  })
}

export function useLinkLeadClient(id: number) {
  const invalidate = useInvalidateCommercial()
  return useMutation({ mutationFn: (clientId: number | null) => api.linkLeadClient(id, clientId), onSuccess: invalidate })
}

export function useDeleteLead() {
  const invalidate = useInvalidateCommercial()
  return useMutation({ mutationFn: (id: number) => api.deleteLead(id), onSuccess: invalidate })
}

export function useDistributePending() {
  const invalidate = useInvalidateCommercial()
  return useMutation({ mutationFn: api.distributePending, onSuccess: invalidate })
}

// ---------------- Presença / roleta ----------------

export function useRouletteStatus() {
  return useQuery({ queryKey: commercialKeys.roulette, queryFn: ({ signal }) => api.getRouletteStatus(signal), refetchInterval: 30_000 })
}

export function useMyPresence(enabled = true) {
  return useQuery({ queryKey: commercialKeys.myPresence, queryFn: ({ signal }) => api.getMyPresence(signal), enabled, refetchInterval: 60_000 })
}

/**
 * Token do QR de presença, renovado 30 s antes de expirar. Chave fora de `presence` para que mutações comerciais
 * não forcem reemissão; sem refetch por foco (cada emissão é um token novo).
 */
export function useQrToken() {
  return useQuery({
    queryKey: ['presence-qr'],
    queryFn: () => api.issueQrToken(),
    staleTime: Infinity,
    gcTime: 0,
    refetchOnWindowFocus: false,
    refetchInterval: (q) => (q.state.data ? Math.max(15, q.state.data.ttlSeconds - 30) * 1000 : false),
    refetchIntervalInBackground: true,
  })
}

export function useConfirmPresence() {
  const invalidate = useInvalidateCommercial()
  return useMutation({ mutationFn: (token: string) => api.confirmPresence(token), onSuccess: invalidate })
}

// ---------------- Negociações ----------------

export function useNegotiations(params: NegotiationListParams & { clientId?: number | null; leadId?: number | null }, enabled = true) {
  return useQuery({
    queryKey: commercialKeys.negotiationList(params),
    queryFn: ({ signal }) => api.listNegotiations(params, signal),
    placeholderData: keepPreviousData,
    enabled,
  })
}

export function useNegotiation(id: number) {
  return useQuery({ queryKey: commercialKeys.negotiation(id), queryFn: ({ signal }) => api.getNegotiation(id, signal), staleTime: 0 })
}

export function useAvailableOffers(search: string, purpose: OfferPurpose | null, enabled: boolean) {
  return useQuery({
    queryKey: commercialKeys.availableOffers(search, purpose),
    queryFn: ({ signal }) => api.listAvailableOffers(search, purpose, signal),
    enabled,
    placeholderData: keepPreviousData,
  })
}

export function useCreateNegotiation() {
  const invalidate = useInvalidateCommercial()
  return useMutation({ mutationFn: api.createNegotiation, onSuccess: invalidate })
}

export function useUpdateNegotiation(id: number) {
  const invalidate = useInvalidateCommercial()
  return useMutation({
    mutationFn: (body: { targetAmount: number | null; notes: string | null; brokerId: number | null; version: number }) => api.updateNegotiation(id, body),
    onSuccess: invalidate,
  })
}

export function useChangeNegotiationStatus(id: number) {
  const invalidate = useInvalidateCommercial()
  return useMutation({
    mutationFn: ({ status, reason, version }: { status: NegotiationStatus; reason: string | null; version: number }) =>
      api.changeNegotiationStatus(id, status, reason, version),
    onSuccess: invalidate,
  })
}

export function useConvertSale(id: number) {
  const invalidate = useInvalidateCommercial()
  return useMutation({ mutationFn: (version: number) => api.convertSale(id, version), onSuccess: invalidate })
}

export function useSaveProposal(negotiationId: number) {
  const invalidate = useInvalidateCommercial()
  return useMutation({
    mutationFn: ({ proposalId, body, version }: { proposalId: number | null; body: api.ProposalRequestBody; version?: number }) =>
      proposalId === null ? api.addProposal(negotiationId, body) : api.updateProposal(negotiationId, proposalId, { ...body, version: version ?? 0 }),
    onSuccess: invalidate,
  })
}

export function useChangeProposalStatus(negotiationId: number) {
  const invalidate = useInvalidateCommercial()
  return useMutation({
    mutationFn: ({ proposalId, ...body }: { proposalId: number; status: ProposalStatus; amount: number | null; comment: string | null; version: number }) =>
      api.changeProposalStatus(negotiationId, proposalId, body),
    onSuccess: invalidate,
  })
}

// ---------------- Visitas ----------------

export function useVisits(params: VisitListParams) {
  return useQuery({ queryKey: commercialKeys.visitList(params), queryFn: ({ signal }) => api.listVisits(params, signal), placeholderData: keepPreviousData })
}

export function useCreateVisit() {
  const invalidate = useInvalidateCommercial()
  return useMutation({ mutationFn: api.createVisit, onSuccess: invalidate })
}

export function useRescheduleVisit() {
  const invalidate = useInvalidateCommercial()
  return useMutation({
    mutationFn: ({ id, ...body }: { id: number; brokerId: number | null; scheduledStart: string; scheduledEnd: string; notes: string | null; version: number }) =>
      api.rescheduleVisit(id, body),
    onSuccess: invalidate,
  })
}

export function useChangeVisitStatus() {
  const invalidate = useInvalidateCommercial()
  return useMutation({
    mutationFn: ({ id, ...body }: { id: number; status: VisitStatus; result: string | null; feedback: string | null; version: number }) =>
      api.changeVisitStatus(id, body),
    onSuccess: invalidate,
  })
}
