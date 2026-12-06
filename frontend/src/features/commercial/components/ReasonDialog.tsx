import { AlertCircle, Loader2 } from 'lucide-react'
import { useState } from 'react'
import { FormField } from '@/components/form/FormField'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Textarea } from '@/components/ui/textarea'
import { errorMessage } from '@/lib/errors'

/**
 * Confirmação com texto (motivo da perda, comentário). Fica aberto enquanto `onConfirm` executa e mostra o erro da API.
 */
export function ReasonDialog({
  open,
  onOpenChange,
  title,
  description,
  label,
  required = false,
  maxLength = 500,
  confirmLabel,
  destructive = false,
  onConfirm,
}: {
  open: boolean
  onOpenChange: (open: boolean) => void
  title: string
  description?: string
  label: string
  required?: boolean
  maxLength?: number
  confirmLabel: string
  destructive?: boolean
  onConfirm: (text: string | null) => Promise<unknown>
}) {
  const [text, setText] = useState('')
  const [pending, setPending] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [fieldError, setFieldError] = useState<string | null>(null)

  const close = (next: boolean) => {
    if (pending) return
    if (!next) {
      setText('')
      setError(null)
      setFieldError(null)
    }
    onOpenChange(next)
  }

  const submit = async () => {
    const value = text.trim()
    if (required && !value) {
      setFieldError('Campo obrigatório.')
      return
    }
    setPending(true)
    setError(null)
    try {
      await onConfirm(value || null)
      setText('')
      onOpenChange(false)
    } catch (e) {
      setError(errorMessage(e))
    } finally {
      setPending(false)
    }
  }

  return (
    <Dialog open={open} onOpenChange={close}>
      <DialogContent className="sm:max-w-md">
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
        <FormField id="reason-text" label={label} required={required} error={fieldError ?? undefined}>
          <Textarea
            id="reason-text"
            rows={3}
            maxLength={maxLength}
            value={text}
            autoFocus
            aria-invalid={fieldError ? true : undefined}
            aria-describedby={fieldError ? 'reason-text-error' : undefined}
            onChange={(e) => {
              setText(e.target.value)
              setFieldError(null)
            }}
          />
        </FormField>
        <DialogFooter>
          <Button variant="outline" onClick={() => close(false)} disabled={pending}>
            Cancelar
          </Button>
          <Button variant={destructive ? 'destructive' : 'default'} onClick={() => void submit()} disabled={pending}>
            {pending && <Loader2 className="animate-spin" />}
            {confirmLabel}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
