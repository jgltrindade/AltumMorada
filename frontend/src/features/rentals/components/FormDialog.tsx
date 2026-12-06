import { AlertCircle, Loader2 } from 'lucide-react'
import { useState, type ReactNode } from 'react'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { detailedErrorMessage } from '@/lib/errors'
import { cn } from '@/lib/utils'

/**
 * Diálogo de formulário das telas de locação: fica aberto enquanto `onSubmit` executa, mostra o erro da API
 * e fecha no sucesso. `onSubmit` devolve `false` quando a validação local barrou o envio.
 */
export function FormDialog({
  title,
  description,
  submitLabel,
  destructive = false,
  wide = false,
  onClose,
  onSubmit,
  children,
}: {
  title: string
  description?: ReactNode
  submitLabel: string
  destructive?: boolean
  wide?: boolean
  onClose: () => void
  onSubmit: () => Promise<boolean | void>
  children: ReactNode
}) {
  const [pending, setPending] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const submit = async () => {
    setPending(true)
    setError(null)
    try {
      const ok = await onSubmit()
      if (ok !== false) onClose()
    } catch (e) {
      setError(detailedErrorMessage(e))
    } finally {
      setPending(false)
    }
  }

  return (
    <Dialog open onOpenChange={(o) => !o && !pending && onClose()}>
      <DialogContent className={cn('max-h-[92svh] overflow-y-auto', wide ? 'sm:max-w-2xl' : 'sm:max-w-lg')}>
        <form
          className="space-y-4"
          noValidate
          onSubmit={(e) => {
            e.preventDefault()
            void submit()
          }}
        >
          <DialogHeader>
            <DialogTitle>{title}</DialogTitle>
            {description && <DialogDescription>{description}</DialogDescription>}
          </DialogHeader>
          {error && (
            <Alert variant="destructive">
              <AlertCircle />
              <AlertDescription>{error}</AlertDescription>
            </Alert>
          )}
          {children}
          <DialogFooter>
            <Button type="button" variant="outline" onClick={onClose} disabled={pending}>
              Cancelar
            </Button>
            <Button type="submit" variant={destructive ? 'destructive' : 'default'} disabled={pending}>
              {pending && <Loader2 className="animate-spin" />} {submitLabel}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}

