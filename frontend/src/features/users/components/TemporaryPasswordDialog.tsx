import { Check, Copy, KeyRound } from 'lucide-react'
import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'

/**
 * Exibe uma senha temporária UMA única vez. O valor vive apenas no estado do componente que abriu o diálogo
 * e é descartado ao fechar (não fica no cache de consultas nem é registrado).
 */
export function TemporaryPasswordDialog({
  value,
  onClose,
}: {
  value: { title: string; userName: string; email: string; password: string } | null
  onClose: () => void
}) {
  const [copied, setCopied] = useState(false)

  const copy = async () => {
    if (!value) return
    try {
      await navigator.clipboard.writeText(value.password)
      setCopied(true)
      setTimeout(() => setCopied(false), 2000)
    } catch {
      setCopied(false)
    }
  }

  return (
    <Dialog
      open={value !== null}
      onOpenChange={(open) => {
        if (!open) {
          setCopied(false)
          onClose()
        }
      }}
    >
      <DialogContent className="sm:max-w-md" onInteractOutside={(e) => e.preventDefault()}>
        <DialogHeader>
          <DialogTitle className="flex items-center gap-2">
            <KeyRound className="size-4 text-primary" /> {value?.title}
          </DialogTitle>
          <DialogDescription>
            Entregue a senha a <strong className="text-foreground">{value?.userName}</strong> ({value?.email}) por um canal seguro.
            Ela não será exibida novamente e deverá ser trocada no primeiro acesso.
          </DialogDescription>
        </DialogHeader>
        <div className="flex items-center gap-2 rounded-lg border bg-muted/40 p-3">
          <code className="flex-1 font-mono text-lg tracking-wider select-all" aria-label="Senha temporária">
            {value?.password}
          </code>
          <Button variant="outline" size="sm" onClick={() => void copy()}>
            {copied ? <Check className="text-success" /> : <Copy />}
            {copied ? 'Copiada' : 'Copiar'}
          </Button>
        </div>
        <DialogFooter>
          <Button onClick={onClose}>Concluir</Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
