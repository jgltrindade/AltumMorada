import { z } from 'zod'
import { toQueryString } from '@/lib/paging'
import { apiDownload, apiRequest, saveBlob } from '@/services/http'
import { documentSchema, type DocumentItem, type DocumentTarget, type DocumentUploadBody } from './schemas'

export async function listDocuments(target: DocumentTarget, targetId: number, signal?: AbortSignal): Promise<DocumentItem[]> {
  return z.array(documentSchema).parse(await apiRequest<unknown>(`/api/documents${toQueryString({ target, targetId })}`, { signal }))
}

export async function uploadDocument(body: DocumentUploadBody): Promise<DocumentItem> {
  const form = new FormData()
  form.append('file', body.file)
  form.append('target', body.target)
  form.append('targetId', String(body.targetId))
  form.append('category', body.category)
  if (body.title.trim()) form.append('title', body.title.trim())
  return documentSchema.parse(await apiRequest<unknown>('/api/documents', { method: 'POST', body: form }))
}

export async function deleteDocument(id: number): Promise<void> {
  await apiRequest<unknown>(`/api/documents/${id}`, { method: 'DELETE' })
}

/** Download autenticado (o backend registra a consulta na auditoria). */
export async function downloadDocument(document: DocumentItem): Promise<void> {
  const file = await apiDownload(`/api/documents/${document.id}/content`)
  saveBlob(file.blob, file.fileName ?? document.originalFileName)
}
