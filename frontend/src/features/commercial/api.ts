import { z } from 'zod'
import { pagedResultSchema, toQueryString, type PagedResult } from '@/lib/paging'
import { apiRequest } from '@/services/http'
import type { OfferPurpose } from '@/features/shared/real-estate'
import {
  availableOfferSchema,
  clientMatchSchema,
  distributionResultSchema,
  leadBoardSchema,
  leadDetailSchema,
  leadListItemSchema,
  leadNoteSchema,
  myPresenceSchema,
  negotiationDetailSchema,
  negotiationListItemSchema,
  presenceConfirmResultSchema,
  qrTokenSchema,
  rouletteStatusSchema,
  visitResultSchema,
  visitSchema,
  type AvailableOffer,
  type ClientMatch,
  type DistributionResult,
  type LeadBoard,
  type LeadDetail,
  type LeadListItem,
  type LeadListParams,
  type LeadNote,
  type LeadNoteKind,
  type LeadRequestBody,
  type LeadStage,
  type MyPresence,
  type NegotiationDetail,
  type NegotiationListItem,
  type NegotiationListParams,
  type NegotiationStatus,
  type NegotiationType,
  type PaymentMethod,
  type PresenceConfirmResult,
  type ProposalStatus,
  type QrTokenResult,
  type RouletteStatus,
  type Visit,
  type VisitListParams,
  type VisitResult,
  type VisitStatus,
} from './schemas'

// ---------------- Leads ----------------

const leadPageSchema = pagedResultSchema(leadListItemSchema)

export async function listLeads(params: LeadListParams, signal?: AbortSignal): Promise<PagedResult<LeadListItem>> {
  const qs = toQueryString({
    search: params.search.trim(),
    stage: params.stage,
    source: params.source,
    brokerId: params.brokerId,
    unassigned: params.unassigned || null,
    page: params.page,
    pageSize: params.pageSize,
  })
  return leadPageSchema.parse(await apiRequest<unknown>(`/api/leads${qs}`, { signal }))
}

export async function getLeadBoard(
  params: Pick<LeadListParams, 'search' | 'source' | 'brokerId' | 'unassigned'>,
  signal?: AbortSignal,
): Promise<LeadBoard> {
  const qs = toQueryString({ search: params.search.trim(), source: params.source, brokerId: params.brokerId, unassigned: params.unassigned || null })
  return leadBoardSchema.parse(await apiRequest<unknown>(`/api/leads/board${qs}`, { signal }))
}

export async function getLead(id: number, signal?: AbortSignal): Promise<LeadDetail> {
  return leadDetailSchema.parse(await apiRequest<unknown>(`/api/leads/${id}`, { signal }))
}

export async function createLead(body: LeadRequestBody): Promise<LeadDetail> {
  return leadDetailSchema.parse(await apiRequest<unknown>('/api/leads', { method: 'POST', body }))
}

export async function updateLead(id: number, body: LeadRequestBody & { version: number }): Promise<LeadDetail> {
  return leadDetailSchema.parse(await apiRequest<unknown>(`/api/leads/${id}`, { method: 'PUT', body }))
}

export async function changeLeadStage(id: number, stage: LeadStage, lostReason: string | null, version: number): Promise<LeadDetail> {
  return leadDetailSchema.parse(await apiRequest<unknown>(`/api/leads/${id}/stage`, { method: 'POST', body: { stage, lostReason, version } }))
}

export async function addLeadNote(id: number, kind: LeadNoteKind, content: string): Promise<LeadNote> {
  return leadNoteSchema.parse(await apiRequest<unknown>(`/api/leads/${id}/notes`, { method: 'POST', body: { kind, content } }))
}

export async function assignLead(id: number, brokerId: number, version: number): Promise<LeadDetail> {
  return leadDetailSchema.parse(await apiRequest<unknown>(`/api/leads/${id}/assign`, { method: 'POST', body: { brokerId, version } }))
}

export async function getClientMatches(id: number, signal?: AbortSignal): Promise<ClientMatch[]> {
  return z.array(clientMatchSchema).parse(await apiRequest<unknown>(`/api/leads/${id}/client-matches`, { signal }))
}

export async function linkLeadClient(id: number, clientId: number | null): Promise<LeadDetail> {
  return leadDetailSchema.parse(await apiRequest<unknown>(`/api/leads/${id}/client`, { method: 'POST', body: { clientId } }))
}

export async function deleteLead(id: number): Promise<void> {
  await apiRequest<unknown>(`/api/leads/${id}`, { method: 'DELETE' })
}

export async function distributePending(): Promise<DistributionResult> {
  return distributionResultSchema.parse(await apiRequest<unknown>('/api/leads/distribute', { method: 'POST' }))
}

// ---------------- Presença / roleta ----------------

export async function getRouletteStatus(signal?: AbortSignal): Promise<RouletteStatus> {
  return rouletteStatusSchema.parse(await apiRequest<unknown>('/api/presence', { signal }))
}

export async function getMyPresence(signal?: AbortSignal): Promise<MyPresence> {
  return myPresenceSchema.parse(await apiRequest<unknown>('/api/presence/me', { signal }))
}

export async function issueQrToken(): Promise<QrTokenResult> {
  return qrTokenSchema.parse(await apiRequest<unknown>('/api/presence/qr', { method: 'POST' }))
}

export async function confirmPresence(token: string): Promise<PresenceConfirmResult> {
  return presenceConfirmResultSchema.parse(await apiRequest<unknown>('/api/presence/confirm', { method: 'POST', body: { token } }))
}

// ---------------- Negociações e propostas ----------------

const negotiationPageSchema = pagedResultSchema(negotiationListItemSchema)

export async function listNegotiations(
  params: NegotiationListParams & { clientId?: number | null; leadId?: number | null },
  signal?: AbortSignal,
): Promise<PagedResult<NegotiationListItem>> {
  const qs = toQueryString({
    search: params.search.trim(),
    status: params.status,
    openOnly: params.openOnly || null,
    clientId: params.clientId,
    leadId: params.leadId,
    page: params.page,
    pageSize: params.pageSize,
  })
  return negotiationPageSchema.parse(await apiRequest<unknown>(`/api/negotiations${qs}`, { signal }))
}

export async function getNegotiation(id: number, signal?: AbortSignal): Promise<NegotiationDetail> {
  return negotiationDetailSchema.parse(await apiRequest<unknown>(`/api/negotiations/${id}`, { signal }))
}

export async function listAvailableOffers(search: string, purpose: OfferPurpose | null, signal?: AbortSignal): Promise<AvailableOffer[]> {
  const qs = toQueryString({ search: search.trim(), purpose })
  return z.array(availableOfferSchema).parse(await apiRequest<unknown>(`/api/negotiations/available-offers${qs}`, { signal }))
}

export interface NegotiationRequestBody {
  clientId: number
  offerId: number
  type: NegotiationType
  brokerId: number | null
  leadId: number | null
  targetAmount: number | null
  notes: string | null
}

export async function createNegotiation(body: NegotiationRequestBody): Promise<NegotiationDetail> {
  return negotiationDetailSchema.parse(await apiRequest<unknown>('/api/negotiations', { method: 'POST', body }))
}

export async function updateNegotiation(
  id: number,
  body: { targetAmount: number | null; notes: string | null; brokerId: number | null; version: number },
): Promise<NegotiationDetail> {
  return negotiationDetailSchema.parse(await apiRequest<unknown>(`/api/negotiations/${id}`, { method: 'PUT', body }))
}

export async function changeNegotiationStatus(id: number, status: NegotiationStatus, reason: string | null, version: number): Promise<NegotiationDetail> {
  return negotiationDetailSchema.parse(await apiRequest<unknown>(`/api/negotiations/${id}/status`, { method: 'POST', body: { status, reason, version } }))
}

export async function convertSale(id: number, version: number): Promise<NegotiationDetail> {
  return negotiationDetailSchema.parse(await apiRequest<unknown>(`/api/negotiations/${id}/convert-sale`, { method: 'POST', body: { version } }))
}

export interface ProposalRequestBody {
  amount: number
  conditions: string | null
  paymentMethod: PaymentMethod
  validUntil: string
  send: boolean
}

export async function addProposal(negotiationId: number, body: ProposalRequestBody): Promise<NegotiationDetail> {
  return negotiationDetailSchema.parse(await apiRequest<unknown>(`/api/negotiations/${negotiationId}/proposals`, { method: 'POST', body }))
}

export async function updateProposal(negotiationId: number, proposalId: number, body: ProposalRequestBody & { version: number }): Promise<NegotiationDetail> {
  return negotiationDetailSchema.parse(
    await apiRequest<unknown>(`/api/negotiations/${negotiationId}/proposals/${proposalId}`, { method: 'PUT', body }),
  )
}

export async function changeProposalStatus(
  negotiationId: number,
  proposalId: number,
  body: { status: ProposalStatus; amount: number | null; comment: string | null; version: number },
): Promise<NegotiationDetail> {
  return negotiationDetailSchema.parse(
    await apiRequest<unknown>(`/api/negotiations/${negotiationId}/proposals/${proposalId}/status`, { method: 'POST', body }),
  )
}

// ---------------- Visitas ----------------

const visitPageSchema = pagedResultSchema(visitSchema)

export async function listVisits(params: VisitListParams, signal?: AbortSignal): Promise<PagedResult<Visit>> {
  const qs = toQueryString({ from: params.from, to: params.to, status: params.status, brokerId: params.brokerId, page: params.page, pageSize: params.pageSize })
  return visitPageSchema.parse(await apiRequest<unknown>(`/api/visits${qs}`, { signal }))
}

export interface VisitRequestBody {
  propertyId: number
  clientId: number
  brokerId: number | null
  negotiationId: number | null
  leadId: number | null
  scheduledStart: string
  scheduledEnd: string
  notes: string | null
}

export async function createVisit(body: VisitRequestBody): Promise<VisitResult> {
  return visitResultSchema.parse(await apiRequest<unknown>('/api/visits', { method: 'POST', body }))
}

export async function rescheduleVisit(
  id: number,
  body: { brokerId: number | null; scheduledStart: string; scheduledEnd: string; notes: string | null; version: number },
): Promise<VisitResult> {
  return visitResultSchema.parse(await apiRequest<unknown>(`/api/visits/${id}`, { method: 'PUT', body }))
}

export async function changeVisitStatus(
  id: number,
  body: { status: VisitStatus; result: string | null; feedback: string | null; version: number },
): Promise<Visit> {
  return visitSchema.parse(await apiRequest<unknown>(`/api/visits/${id}/status`, { method: 'POST', body }))
}
