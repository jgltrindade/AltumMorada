import { z } from 'zod'
import { pagedResultSchema, toQueryString, type PagedResult } from '@/lib/paging'
import { apiRequest } from '@/services/http'
import {
  clientDetailSchema,
  clientDuplicateSchema,
  clientListItemSchema,
  type ClientDetail,
  type ClientDuplicate,
  type ClientListItem,
  type ClientListParams,
  type ClientRequestBody,
} from './schemas'

const clientPageSchema = pagedResultSchema(clientListItemSchema)

export async function listClients(params: ClientListParams, signal?: AbortSignal): Promise<PagedResult<ClientListItem>> {
  const qs = toQueryString({ search: params.search.trim(), role: params.role, page: params.page, pageSize: params.pageSize })
  return clientPageSchema.parse(await apiRequest<unknown>(`/api/clients${qs}`, { signal }))
}

export async function getClient(id: number, signal?: AbortSignal): Promise<ClientDetail> {
  return clientDetailSchema.parse(await apiRequest<unknown>(`/api/clients/${id}`, { signal }))
}

export async function createClient(body: ClientRequestBody): Promise<ClientDetail> {
  return clientDetailSchema.parse(await apiRequest<unknown>('/api/clients', { method: 'POST', body }))
}

export async function updateClient(id: number, body: ClientRequestBody & { version: number }): Promise<ClientDetail> {
  return clientDetailSchema.parse(await apiRequest<unknown>(`/api/clients/${id}`, { method: 'PUT', body }))
}

export async function deleteClient(id: number): Promise<void> {
  await apiRequest<unknown>(`/api/clients/${id}`, { method: 'DELETE' })
}

export async function findDuplicates(
  probe: { document: string; emails: string; phones: string; excludeId: number | null },
  signal?: AbortSignal,
): Promise<ClientDuplicate[]> {
  const qs = toQueryString(probe)
  return z.array(clientDuplicateSchema).parse(await apiRequest<unknown>(`/api/clients/duplicates${qs}`, { signal }))
}
