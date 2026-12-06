import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import * as api from './api'
import type { DocumentItem, DocumentTarget, DocumentUploadBody } from './schemas'

export const documentKeys = {
  all: ['documents'] as const,
  list: (target: DocumentTarget, targetId: number) => ['documents', target, targetId] as const,
}

export function useDocuments(target: DocumentTarget, targetId: number, enabled = true) {
  return useQuery({
    queryKey: documentKeys.list(target, targetId),
    queryFn: ({ signal }) => api.listDocuments(target, targetId, signal),
    enabled: enabled && targetId > 0,
  })
}

export function useUploadDocument() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (body: DocumentUploadBody) => api.uploadDocument(body),
    onSuccess: (doc) => queryClient.invalidateQueries({ queryKey: documentKeys.list(doc.target, doc.targetId) }),
  })
}

export function useDeleteDocument() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (doc: DocumentItem) => api.deleteDocument(doc.id),
    onSuccess: (_, doc) => queryClient.invalidateQueries({ queryKey: documentKeys.list(doc.target, doc.targetId) }),
  })
}

export function useDownloadDocument() {
  return useMutation({ mutationFn: (doc: DocumentItem) => api.downloadDocument(doc) })
}
