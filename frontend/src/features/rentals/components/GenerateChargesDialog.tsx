import { AlertCircle, CheckCircle2, Eye, Loader2, Receipt } from 'lucide-react'
import { useState } from 'react'
import { toast } from 'sonner'
import { FormField } from '@/components/form/FormField'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Checkbox } from '@/components/ui/checkbox'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { errorMessage } from '@/lib/errors'
import { formatCurrency, formatDate } from '@/lib/format'
import { useGenerateCharges, usePreviewCharges } from '../hooks'
import { CHARGE_ITEM_TYPE_LABEL, CHARGE_PREVIEW_STATE_LABEL, formatCompetence, monthStart, todayCivil, type ChargeGenerationResult, type ChargePreviewItem } from '../schemas'

/**
 * Geração mensal: prévia por contrato (nova / já gerada / fora da vigência), seleção e geração idempotente.
 * Repetir a geração não duplica cobranças: contratos já cobrados na competência são ignorados pelo servidor.
 */
export function GenerateChargesDialog({ onClose }: { onClose: () => void }) {
  const [month, setMonth] = useState(todayCivil().slice(0, 7))
  const [preview, setPreview] = useState<ChargePreviewItem[] | null>(null)
  const [selected, setSelected] = useState<Set<number>>(new Set())
  const [result, setResult] = useState<ChargeGenerationResult | null>(null)
  const [error, setError] = useState<string | null>(null)
  const previewCharges = usePreviewCharges()
  const generate = useGenerateCharges()
  const pending = previewCharges.isPending || generate.isPending
  const competence = month ? monthStart(month) : ''

  const loadPreview = async () => {
    setError(null)
    setResult(null)
    if (!competence) return setError('Informe a competência.')
    try {
      const items = await previewCharges.mutateAsync({ competence, contractIds: null })
      setPreview(items)
      setSelected(new Set(items.filter((i) => i.state === 'Nova').map((i) => i.contractId)))
    } catch (e) {
      setError(errorMessage(e))
    }
  }

  const run = async () => {
    setError(null)
    if (!preview || selected.size === 0) return setError('Selecione ao menos um contrato.')
    try {
      const r = await generate.mutateAsync({ competence, contractIds: [...selected], extras: [] })
      setResult(r)
      toast.success(`${r.created.length} cobrança(s) gerada(s) para ${formatCompetence(r.competence)}.`)
    } catch (e) {
      setError(errorMessage(e))
    }
  }

  const toggle = (id: number) =>
    setSelected((s) => {
      const next = new Set(s)
      if (next.has(id)) next.delete(id)
      else next.add(id)
      return next
    })

  const newItems = preview?.filter((i) => i.state === 'Nova') ?? []
  const selectedTotal = newItems.filter((i) => selected.has(i.contractId)).reduce((sum, i) => sum + Math.round(i.total * 100), 0) / 100

  return (
    <Dialog open onOpenChange={(o) => !o && !pending && onClose()}>
      <DialogContent className="max-h-[92svh] overflow-y-auto sm:max-w-3xl">
        <DialogHeader>
          <DialogTitle>Gerar cobranças</DialogTitle>
          <DialogDescription>Uma cobrança por contrato e competência. Contratos já cobrados no mês são ignorados.</DialogDescription>
        </DialogHeader>
        <div className="space-y-4">
          {error && (
            <Alert variant="destructive">
              <AlertCircle />
              <AlertDescription>{error}</AlertDescription>
            </Alert>
          )}
          <div className="flex flex-wrap items-end gap-3">
            <FormField id="gen-month" label="Competência" required>
              <Input
                id="gen-month"
                type="month"
                value={month}
                onChange={(e) => {
                  setMonth(e.target.value)
                  setPreview(null)
                  setResult(null)
                }}
                className="w-44"
              />
            </FormField>
            <Button type="button" variant="outline" onClick={() => void loadPreview()} disabled={pending}>
              {previewCharges.isPending ? <Loader2 className="animate-spin" /> : <Eye />} Pré-visualizar
            </Button>
          </div>

          {result && (
            <Alert>
              <CheckCircle2 />
              <AlertDescription>
                <span>
                  {result.created.length} cobrança(s) gerada(s) em {formatCompetence(result.competence)}.
                  {result.skipped.length > 0 && ` ${result.skipped.length} ignorada(s):`}
                </span>
                {result.skipped.length > 0 && (
                  <ul className="mt-1 list-disc pl-5 text-xs">
                    {result.skipped.map((s) => (
                      <li key={s.contractId}>
                        {s.contractCode}: {s.reason}
                      </li>
                    ))}
                  </ul>
                )}
              </AlertDescription>
            </Alert>
          )}

          {preview && !result && (
            preview.length === 0 ? (
              <p className="rounded-md border border-dashed px-3 py-4 text-center text-sm text-muted-foreground">Nenhum contrato faturável nesta competência.</p>
            ) : (
              <ul className="divide-y rounded-md border" aria-label="Prévia das cobranças">
                {preview.map((p) => (
                  <li key={p.contractId} className="flex gap-3 px-3 py-2 text-sm">
                    <Checkbox
                      className="mt-1"
                      checked={selected.has(p.contractId)}
                      disabled={p.state !== 'Nova'}
                      onCheckedChange={() => toggle(p.contractId)}
                      aria-label={`Gerar cobrança de ${p.contractCode}`}
                    />
                    <div className="min-w-0 flex-1">
                      <div className="flex flex-wrap items-center gap-2">
                        <span className="font-medium">{p.contractCode}</span>
                        <span className="text-muted-foreground">
                          {p.propertyCode} · {p.tenantName ?? '—'}
                        </span>
                        <Badge className={p.state === 'Nova' ? 'bg-primary/10 text-primary' : 'bg-muted text-muted-foreground'}>{CHARGE_PREVIEW_STATE_LABEL[p.state]}</Badge>
                      </div>
                      {p.state === 'Nova' && (
                        <div className="text-xs text-muted-foreground">
                          Vence {formatDate(p.dueDate)} · {p.items.map((i) => `${CHARGE_ITEM_TYPE_LABEL[i.type]} ${formatCurrency(i.amount)}`).join(' · ')}
                        </div>
                      )}
                    </div>
                    <span className="font-medium tabular-nums">{p.state === 'Nova' ? formatCurrency(p.total) : ''}</span>
                  </li>
                ))}
              </ul>
            )
          )}
        </div>
        <DialogFooter className="items-center">
          {preview && !result && newItems.length > 0 && (
            <span className="mr-auto text-sm text-muted-foreground">
              {selected.size} selecionada(s) · {formatCurrency(selectedTotal)}
            </span>
          )}
          <Button type="button" variant="outline" onClick={onClose} disabled={pending}>
            {result ? 'Fechar' : 'Cancelar'}
          </Button>
          {!result && (
            <Button type="button" onClick={() => void run()} disabled={pending || !preview || selected.size === 0}>
              {generate.isPending ? <Loader2 className="animate-spin" /> : <Receipt />} Gerar cobranças
            </Button>
          )}
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
