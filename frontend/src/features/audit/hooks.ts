import { keepPreviousData, useQuery } from '@tanstack/react-query'
import * as api from './api'
import type { AuditListParams } from './schemas'

export const auditKeys = {
  all: ['audit'] as const,
  list: (p: AuditListParams) => ['audit', 'list', p] as const,
  detail: (id: number) => ['audit', 'detail', id] as const,
  options: ['audit', 'options'] as const,
}

export function useAuditLog(params: AuditListParams) {
  return useQuery({ queryKey: auditKeys.list(params), queryFn: ({ signal }) => api.listAudit(params, signal), placeholderData: keepPreviousData })
}

export function useAuditEntry(id: number | null) {
  return useQuery({ queryKey: auditKeys.detail(id ?? 0), queryFn: ({ signal }) => api.getAudit(id ?? 0, signal), enabled: id !== null })
}

export function useAuditOptions() {
  return useQuery({ queryKey: auditKeys.options, queryFn: ({ signal }) => api.getAuditOptions(signal), staleTime: 60_000 })
}
