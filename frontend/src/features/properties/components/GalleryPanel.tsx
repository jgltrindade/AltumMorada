import { ArrowDown, ArrowUp, Check, ImagePlus, Loader2, Pencil, Star, Trash2, X } from 'lucide-react'
import { useRef, useState } from 'react'
import { toast } from 'sonner'
import { ConfirmDialog } from '@/components/feedback/ConfirmDialog'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { formatBytes } from '@/lib/format'
import { ApiError } from '@/services/http'
import { useImageActions, useUploadImage } from '../hooks'
import { imageUrl, type PropertyDetail, type PropertyImage } from '../schemas'

const ACCEPT = 'image/jpeg,image/png,image/webp'

export function GalleryPanel({ property, canWrite }: { property: PropertyDetail; canWrite: boolean }) {
  const images = [...property.images].sort((a, b) => a.sortOrder - b.sortOrder)
  const upload = useUploadImage(property.id)
  const actions = useImageActions(property.id)
  const inputRef = useRef<HTMLInputElement>(null)
  const [progress, setProgress] = useState<{ done: number; total: number } | null>(null)
  const [deleting, setDeleting] = useState<PropertyImage | null>(null)
  const [captionOf, setCaptionOf] = useState<number | null>(null)
  const busy = progress !== null || actions.reorder.isPending || actions.setMain.isPending

  // Envio sequencial (um arquivo por requisição): cada falha é reportada sem interromper as demais.
  const onFiles = async (files: FileList | null) => {
    if (!files || files.length === 0) return
    const list = Array.from(files)
    let ok = 0
    setProgress({ done: 0, total: list.length })
    for (const [i, file] of list.entries()) {
      try {
        await upload.mutateAsync(file)
        ok++
      } catch (e) {
        toast.error(`${file.name}: ${e instanceof ApiError ? e.message : 'falha no envio.'}`)
      }
      setProgress({ done: i + 1, total: list.length })
    }
    await actions.invalidate()
    setProgress(null)
    if (inputRef.current) inputRef.current.value = ''
    if (ok > 0) toast.success(ok === 1 ? '1 imagem enviada.' : `${ok} imagens enviadas.`)
  }

  const move = async (index: number, delta: -1 | 1) => {
    const target = index + delta
    if (target < 0 || target >= images.length) return
    const ids = images.map((i) => i.id)
    const [moved] = ids.splice(index, 1)
    if (moved === undefined) return
    ids.splice(target, 0, moved)
    try {
      await actions.reorder.mutateAsync(ids)
    } catch (e) {
      toast.error(e instanceof ApiError ? e.message : 'Não foi possível reordenar.')
    }
  }

  const makeMain = async (image: PropertyImage) => {
    try {
      await actions.setMain.mutateAsync(image.id)
      toast.success('Imagem principal definida.')
    } catch (e) {
      toast.error(e instanceof ApiError ? e.message : 'Não foi possível definir a imagem principal.')
    }
  }

  return (
    <div className="space-y-4">
      {canWrite && (
        <div className="flex flex-wrap items-center justify-between gap-3 rounded-lg border border-dashed p-4">
          <div className="text-sm text-muted-foreground">
            JPEG, PNG ou WebP. O tipo é conferido pelo conteúdo do arquivo; imagens repetidas são recusadas.
          </div>
          <input
            ref={inputRef}
            type="file"
            accept={ACCEPT}
            multiple
            className="sr-only"
            id="gallery-upload"
            onChange={(e) => void onFiles(e.target.files)}
            disabled={busy}
          />
          <Button asChild disabled={busy}>
            <label htmlFor="gallery-upload" className={busy ? 'pointer-events-none opacity-60' : 'cursor-pointer'}>
              {progress ? <Loader2 className="animate-spin" /> : <ImagePlus />}
              {progress ? `Enviando ${progress.done}/${progress.total}…` : 'Adicionar imagens'}
            </label>
          </Button>
        </div>
      )}

      {images.length === 0 ? (
        <p className="rounded-lg border px-4 py-10 text-center text-sm text-muted-foreground">Nenhuma imagem na galeria.</p>
      ) : (
        <ul className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
          {images.map((img, index) => (
            <li key={img.id} className="overflow-hidden rounded-lg border bg-card">
              <div className="relative aspect-[4/3] bg-muted">
                <a href={imageUrl(property.id, img.id)} target="_blank" rel="noreferrer" title="Abrir em tamanho original">
                  <img src={imageUrl(property.id, img.id)} alt={img.caption ?? img.originalFileName} loading="lazy" className="size-full object-cover" />
                </a>
                {img.isMain && (
                  <Badge className="absolute top-2 left-2 bg-primary text-primary-foreground">
                    <Star className="size-3 fill-current" aria-hidden="true" /> Principal
                  </Badge>
                )}
              </div>
              <div className="space-y-2 p-3">
                {captionOf === img.id ? (
                  <CaptionEditor image={img} onSave={(caption) => actions.caption.mutateAsync({ imageId: img.id, caption })} onClose={() => setCaptionOf(null)} />
                ) : (
                  <p className="min-h-5 truncate text-sm" title={img.caption ?? undefined}>
                    {img.caption ?? <span className="text-muted-foreground">Sem legenda</span>}
                  </p>
                )}
                <p className="truncate text-xs text-muted-foreground" title={img.originalFileName}>
                  {img.width}×{img.height} · {formatBytes(img.sizeBytes)} · {img.originalFileName}
                </p>
                {canWrite && captionOf !== img.id && (
                  <div className="flex flex-wrap gap-1">
                    <Button size="icon" variant="ghost" aria-label="Mover para antes" disabled={busy || index === 0} onClick={() => void move(index, -1)}>
                      <ArrowUp />
                    </Button>
                    <Button size="icon" variant="ghost" aria-label="Mover para depois" disabled={busy || index === images.length - 1} onClick={() => void move(index, 1)}>
                      <ArrowDown />
                    </Button>
                    <Button size="icon" variant="ghost" aria-label="Editar legenda" onClick={() => setCaptionOf(img.id)}>
                      <Pencil />
                    </Button>
                    {!img.isMain && (
                      <Button size="sm" variant="ghost" disabled={busy} onClick={() => void makeMain(img)}>
                        <Star /> Principal
                      </Button>
                    )}
                    <Button size="icon" variant="ghost" className="ml-auto text-destructive hover:text-destructive" aria-label="Excluir imagem" onClick={() => setDeleting(img)}>
                      <Trash2 />
                    </Button>
                  </div>
                )}
              </div>
            </li>
          ))}
        </ul>
      )}

      <ConfirmDialog
        open={deleting !== null}
        onOpenChange={(o) => !o && setDeleting(null)}
        title="Excluir imagem?"
        description={
          deleting?.isMain
            ? 'Esta é a imagem principal; a próxima da galeria passará a ser a principal. O arquivo será removido definitivamente.'
            : 'O arquivo será removido definitivamente da galeria.'
        }
        confirmLabel="Excluir"
        destructive
        onConfirm={async () => {
          if (!deleting) return
          await actions.remove.mutateAsync(deleting.id)
          toast.success('Imagem excluída.')
        }}
      />
    </div>
  )
}

function CaptionEditor({ image, onSave, onClose }: { image: PropertyImage; onSave: (caption: string | null) => Promise<unknown>; onClose: () => void }) {
  const [value, setValue] = useState(image.caption ?? '')
  const [pending, setPending] = useState(false)
  const submit = async () => {
    setPending(true)
    try {
      await onSave(value.trim() === '' ? null : value.trim())
      onClose()
    } catch (e) {
      toast.error(e instanceof ApiError ? e.message : 'Não foi possível salvar a legenda.')
    } finally {
      setPending(false)
    }
  }
  return (
    <form
      className="flex items-center gap-1"
      onSubmit={(e) => {
        e.preventDefault()
        void submit()
      }}
    >
      <Input value={value} onChange={(e) => setValue(e.target.value)} maxLength={200} autoFocus aria-label="Legenda" className="h-8" />
      <Button type="submit" size="icon" variant="ghost" aria-label="Salvar legenda" disabled={pending}>
        {pending ? <Loader2 className="animate-spin" /> : <Check />}
      </Button>
      <Button type="button" size="icon" variant="ghost" aria-label="Cancelar" onClick={onClose} disabled={pending}>
        <X />
      </Button>
    </form>
  )
}
