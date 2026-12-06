import { pagedResultSchema, toQueryString, type PagedResult } from '@/lib/paging'
import { apiRequest } from '@/services/http'
import { ownerDetailSchema, ownerListItemSchema, type OwnerDetail, type OwnerListItem, type OwnerListParams, type OwnerRequestBody } from './schemas'

const ownerPageSchema = pagedResultSchema(ownerListItemSchema)

export async function listOwners(params: OwnerListParams, signal?: AbortSignal): Promise<PagedResult<OwnerListItem>> {
  const qs = toQueryString({ search: params.search.trim(), page: params.page, pageSize: params.pageSize })
  return ownerPageSchema.parse(await apiRequest<unknown>(`/api/owners${qs}`, { signal }))
}

export async function getOwner(id: number, signal?: AbortSignal): Promise<OwnerDetail> {
  return ownerDetailSchema.parse(await apiRequest<unknown>(`/api/owners/${id}`, { signal }))
}

export async function createOwner(body: OwnerRequestBody): Promise<OwnerDetail> {
  return ownerDetailSchema.parse(await apiRequest<unknown>('/api/owners', { method: 'POST', body }))
}

export async function updateOwner(id: number, body: OwnerRequestBody & { version: number }): Promise<OwnerDetail> {
  return ownerDetailSchema.parse(await apiRequest<unknown>(`/api/owners/${id}`, { method: 'PUT', body }))
}

export async function deleteOwner(id: number): Promise<void> {
  await apiRequest<unknown>(`/api/owners/${id}`, { method: 'DELETE' })
}
