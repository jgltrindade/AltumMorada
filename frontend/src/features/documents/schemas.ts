import { z } from 'zod'

/** Espelha Domain/Documents/Document.cs e Application/Documents/DocumentService.cs. */

export const DOCUMENT_TARGETS = ['Imovel', 'Proprietario', 'Cliente', 'Contrato', 'Negociacao', 'Garantia', 'Manutencao'] as const
export const documentTargetSchema = z.enum(DOCUMENT_TARGETS)
export type DocumentTarget = z.infer<typeof documentTargetSchema>

export const DOCUMENT_CATEGORIES = ['Contrato', 'Identificacao', 'Comprovante', 'Matricula', 'Laudo', 'Vistoria', 'Apolice', 'Outro'] as const
export const documentCategorySchema = z.enum(DOCUMENT_CATEGORIES)
export type DocumentCategory = z.infer<typeof documentCategorySchema>
export const DOCUMENT_CATEGORY_LABEL: Record<DocumentCategory, string> = {
  Contrato: 'Contrato',
  Identificacao: 'Identificação',
  Comprovante: 'Comprovante',
  Matricula: 'Matrícula',
  Laudo: 'Laudo',
  Vistoria: 'Vistoria',
  Apolice: 'Apólice',
  Outro: 'Outro',
}

export const documentSchema = z.object({
  id: z.number().int(),
  target: documentTargetSchema,
  targetId: z.number().int(),
  title: z.string(),
  category: documentCategorySchema,
  originalFileName: z.string(),
  contentType: z.string(),
  sizeBytes: z.number().int(),
  createdAt: z.string(),
  createdById: z.number().int().nullable(),
  createdByName: z.string().nullable(),
  canDelete: z.boolean(),
})
export type DocumentItem = z.infer<typeof documentSchema>

/** Extensões aceitas pelo backend (a assinatura do conteúdo também é conferida lá). */
export const DOCUMENT_ACCEPT = '.pdf,.jpg,.jpeg,.png,.webp,application/pdf,image/jpeg,image/png,image/webp'

export const documentUploadSchema = z.object({
  title: z.string().trim().max(150, 'O título aceita até 150 caracteres.'),
  category: documentCategorySchema,
})
export type DocumentUploadForm = z.infer<typeof documentUploadSchema>

export interface DocumentUploadBody {
  target: DocumentTarget
  targetId: number
  category: DocumentCategory
  title: string
  file: File
}
