import { pagedResultSchema, toQueryString, type PagedResult } from '@/lib/paging'
import { apiRequest } from '@/services/http'
import { auditDetailSchema, auditListItemSchema, auditOptionsSchema, type AuditDetail, type AuditListItem, type AuditListParams, type AuditOptions } from './schemas'

const auditPageSchema = pagedResultSchema(auditListItemSchema)

export async function listAudit(params: AuditListParams, signal?: AbortSignal): Promise<PagedResult<AuditListItem>> {
  const qs = toQueryString({
    from: params.from,
    to: params.to,
    userId: params.userId,
    entityType: params.entityType,
    entityId: params.entityId,
    action: params.action,
    search: params.search.trim(),
    page: params.page,
    pageSize: params.pageSize,
  })
  return auditPageSchema.parse(await apiRequest<unknown>(`/api/audit${qs}`, { signal }))
}

export async function getAudit(id: number, signal?: AbortSignal): Promise<AuditDetail> {
  return auditDetailSchema.parse(await apiRequest<unknown>(`/api/audit/${id}`, { signal }))
}

export async function getAuditOptions(signal?: AbortSignal): Promise<AuditOptions> {
  return auditOptionsSchema.parse(await apiRequest<unknown>('/api/audit/options', { signal }))
}
