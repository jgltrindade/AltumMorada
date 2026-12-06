import { Download, FileImage, FileText, Loader2, Paperclip, Trash2, Upload } from 'lucide-react'
import { useId, useState } from 'react'
import { toast } from 'sonner'
import { ConfirmDialog } from '@/components/feedback/ConfirmDialog'
import { EmptyState, ErrorState, LoadingBlock } from '@/components/feedback/States'
import { FormField } from '@/components/form/FormField'
import { fieldA11y } from '@/components/form/field-a11y'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { hasPermission, useSession } from '@/features/auth/hooks'
import { FormDialog } from '@/features/rentals/components/FormDialog'
import { errorMessage } from '@/lib/errors'
import { formatBytes, formatDateTime } from '@/lib/format'
import { useDeleteDocument, useDocuments, useDownloadDocument, useUploadDocument } from '../hooks'
import {
  DOCUMENT_ACCEPT,
  DOCUMENT_CATEGORIES,
  DOCUMENT_CATEGORY_LABEL,
  documentCategorySchema,
  documentUploadSchema,
  type DocumentCategory,
  type DocumentItem,
  type DocumentTarget,
} from '../schemas'

interface DocumentsProps {
  target: DocumentTarget
  targetId: number
  /** Categoria sugerida no envio (ex.: Apólice para garantias). */
  defaultCategory?: DocumentCategory
  /** Desliga o envio mesmo com documents.write (ex.: registro encerrado). */
  readOnly?: boolean
}

/** Card de documentos de um registro. Some quando o usuário não tem documents.read. */
export function DocumentsCard({ title = 'Documentos', description, ...props }: DocumentsProps & { title?: string; description?: string }) {
  const { data: me } = useSession()
  const [uploading, setUploading] = useState(false)
  if (!hasPermission(me, 'documents.read')) return null
  const canUpload = hasPermission(me, 'documents.write') && !props.readOnly
  return (
    <Card>
      <CardHeader className="flex flex-row items-start justify-between gap-3 space-y-0">
        <div className="space-y-1.5">
          <CardTitle className="flex items-center gap-2 text-base">
            <Paperclip className="size-4 text-primary" /> {title}
          </CardTitle>
          <CardDescription>{description ?? 'PDF ou imagens. O download fica registrado na auditoria.'}</CardDescription>
        </div>
        {canUpload && (
          <Button size="sm" variant="outline" onClick={() => setUploading(true)}>
            <Upload /> Anexar
          </Button>
        )}
      </CardHeader>
      <CardContent>
        <DocumentList target={props.target} targetId={props.targetId} />
      </CardContent>
      {uploading && <UploadDocumentDialog {...props} onClose={() => setUploading(false)} />}
    </Card>
  )
}

/** Botão + diálogo com os documentos de um registro (para listas, como as garantias do contrato). */
export function DocumentsDialogButton({ label, dialogTitle, ...props }: DocumentsProps & { label: string; dialogTitle: string }) {
  const { data: me } = useSession()
  const [open, setOpen] = useState(false)
  if (!hasPermission(me, 'documents.read')) return null
  return (
    <>
      <Button size='sm' variant='ghost' onClick={() => setOpen(true)}>
        <Paperclip /> {label}
      </Button>
      <DocumentsDialog {...props} title={dialogTitle} open={open} onOpenChange={setOpen} />
    </>
  )
}

/** Diálogo controlado com a lista de documentos e o envio (para ações de menus e listas). */
export function DocumentsDialog({
  title,
  open,
  onOpenChange,
  ...props
}: DocumentsProps & { title: string; open: boolean; onOpenChange: (open: boolean) => void }) {
  const { data: me } = useSession()
  const [uploading, setUploading] = useState(false)
  if (!hasPermission(me, 'documents.read')) return null
  const canUpload = hasPermission(me, 'documents.write') && !props.readOnly
  return (
    <>
      <Dialog open={open} onOpenChange={onOpenChange}>
        <DialogContent className='max-h-[92svh] overflow-y-auto sm:max-w-xl'>
          <DialogHeader>
            <DialogTitle>{title}</DialogTitle>
            <DialogDescription>PDF ou imagens. O download fica registrado na auditoria.</DialogDescription>
          </DialogHeader>
          {canUpload && (
            <div>
              <Button size='sm' variant='outline' onClick={() => setUploading(true)}>
                <Upload /> Anexar
              </Button>
            </div>
          )}
          {open && <DocumentList target={props.target} targetId={props.targetId} />}
        </DialogContent>
      </Dialog>
      {uploading && <UploadDocumentDialog {...props} onClose={() => setUploading(false)} />}
    </>
  )
}

function DocumentList({ target, targetId }: { target: DocumentTarget; targetId: number }) {
  const documents = useDocuments(target, targetId)
  const download = useDownloadDocument()
  const remove = useDeleteDocument()
  const [deleting, setDeleting] = useState<DocumentItem | null>(null)

  const onDownload = (doc: DocumentItem) =>
    download.mutate(doc, { onError: (error) => toast.error(errorMessage(error)) })

  if (documents.isPending) return <LoadingBlock rows={2} />
  if (documents.isError) return <ErrorState error={documents.error} onRetry={() => void documents.refetch()} />
  if (documents.data.length === 0) return <EmptyState title="Nenhum documento anexado" />

  return (
    <>
      <ul className="divide-y">
        {documents.data.map((doc) => {
          const Icon = doc.contentType === 'application/pdf' ? FileText : FileImage
          const downloading = download.isPending && download.variables?.id === doc.id
          return (
            <li key={doc.id} className="flex items-center gap-3 py-2.5 first:pt-0 last:pb-0">
              <Icon className="size-5 shrink-0 text-muted-foreground" aria-hidden="true" />
              <div className="min-w-0 flex-1">
                <div className="truncate text-sm font-medium">{doc.title}</div>
                <div className="truncate text-xs text-muted-foreground">
                  {DOCUMENT_CATEGORY_LABEL[doc.category]} · {doc.originalFileName} · {formatBytes(doc.sizeBytes)} · {formatDateTime(doc.createdAt)}
                  {doc.createdByName ? ` · ${doc.createdByName}` : ''}
                </div>
              </div>
              <Button size="icon" variant="ghost" aria-label={`Baixar ${doc.title}`} disabled={downloading} onClick={() => onDownload(doc)}>
                {downloading ? <Loader2 className="animate-spin" /> : <Download />}
              </Button>
              {doc.canDelete && (
                <Button size="icon" variant="ghost" aria-label={`Remover ${doc.title}`} onClick={() => setDeleting(doc)}>
                  <Trash2 />
                </Button>
              )}
            </li>
          )
        })}
      </ul>
      <ConfirmDialog
        open={deleting !== null}
        onOpenChange={(o) => !o && setDeleting(null)}
        title={`Remover "${deleting?.title ?? ''}"?`}
        description="O documento deixa de aparecer no registro. O arquivo é preservado para fins de auditoria."
        confirmLabel="Remover"
        destructive
        onConfirm={async () => {
          if (!deleting) return
          await remove.mutateAsync(deleting)
          toast.success('Documento removido.')
        }}
      />
    </>
  )
}

function UploadDocumentDialog({ target, targetId, defaultCategory = 'Outro', onClose }: DocumentsProps & { onClose: () => void }) {
  const upload = useUploadDocument()
  const id = useId()
  const [file, setFile] = useState<File | null>(null)
  const [title, setTitle] = useState('')
  const [category, setCategory] = useState<DocumentCategory>(defaultCategory)
  const [errors, setErrors] = useState<Record<string, string>>({})

  return (
    <FormDialog
      title="Anexar documento"
      description="Aceita PDF, JPG, PNG ou WebP. O título padrão é o nome do arquivo."
      submitLabel="Enviar"
      onClose={onClose}
      onSubmit={async () => {
        const parsed = documentUploadSchema.safeParse({ title, category })
        const next: Record<string, string> = {}
        if (!file) next.file = 'Selecione um arquivo.'
        if (!parsed.success) next.title = parsed.error.issues[0]?.message ?? 'Título inválido.'
        setErrors(next)
        if (!file || !parsed.success) return false
        await upload.mutateAsync({ target, targetId, category: parsed.data.category, title: parsed.data.title, file })
        toast.success('Documento anexado.')
      }}
    >
      <FormField id={`${id}-file`} label="Arquivo" required error={errors.file}>
        <Input
          {...fieldA11y(`${id}-file`, errors.file)}
          type="file"
          accept={DOCUMENT_ACCEPT}
          onChange={(e) => setFile(e.target.files?.[0] ?? null)}
        />
      </FormField>
      <FormField id={`${id}-title`} label="Título" error={errors.title} hint="Opcional.">
        <Input {...fieldA11y(`${id}-title`, errors.title, true)} value={title} maxLength={150} onChange={(e) => setTitle(e.target.value)} />
      </FormField>
      <FormField id={`${id}-category`} label="Categoria" required>
        <Select value={category} onValueChange={(v) => setCategory(documentCategorySchema.catch(defaultCategory).parse(v))}>
          <SelectTrigger id={`${id}-category`} className="w-full">
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            {DOCUMENT_CATEGORIES.map((c) => (
              <SelectItem key={c} value={c}>
                {DOCUMENT_CATEGORY_LABEL[c]}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
      </FormField>
    </FormDialog>
  )
}
