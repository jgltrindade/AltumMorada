import { AlertCircle, Calculator, CheckCircle2, Eye, Loader2 } from 'lucide-react'
import { useState } from 'react'
import { toast } from 'sonner'
import { FormField } from '@/components/form/FormField'
import { fieldA11y } from '@/components/form/field-a11y'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { hasPermission, useSession } from '@/features/auth/hooks'
import { errorMessage } from '@/lib/errors'
import { formatCurrency, formatDate } from '@/lib/format'
import { useCalculateTransfers, useMaintenanceList, usePreviewTransfers, useTransferActions } from '../hooks'
import { DEDUCTION_TYPE_LABEL, DEDUCTION_TYPES, todayCivil, type DeductionType, type TransferCalculationResult, type TransferDetail, type TransferPreviewItem } from '../schemas'
import { readMoney } from '../forms'
import { FormDialog } from './FormDialog'

/** Prévia e cálculo dos repasses: recebimentos ainda não repassados até a data, por proprietário e contrato. */
export function CalculateTransfersDialog({ onClose }: { onClose: () => void }) {
  const [periodEnd, setPeriodEnd] = useState(todayCivil())
  const [preview, setPreview] = useState<TransferPreviewItem[] | null>(null)
  const [result, setResult] = useState<TransferCalculationResult | null>(null)
  const [error, setError] = useState<string | null>(null)
  const previewTransfers = usePreviewTransfers()
  const calculate = useCalculateTransfers()
  const pending = previewTransfers.isPending || calculate.isPending
  const body = { periodEnd, ownerId: null, contractId: null }

  const loadPreview = async () => {
    setError(null)
    setResult(null)
    if (!periodEnd || periodEnd > todayCivil()) return setError('Informe uma data até hoje.')
    try {
      setPreview(await previewTransfers.mutateAsync(body))
    } catch (e) {
      setError(errorMessage(e))
    }
  }

  const run = async () => {
    setError(null)
    try {
      const r = await calculate.mutateAsync(body)
      setResult(r)
      toast.success(`${r.created.length} repasse(s) calculado(s).`)
    } catch (e) {
      setError(errorMessage(e))
    }
  }

  const total = (preview ?? []).reduce((s, p) => s + Math.round(p.netAmount * 100), 0) / 100

  return (
    <Dialog open onOpenChange={(o) => !o && !pending && onClose()}>
      <DialogContent className="max-h-[92svh] overflow-y-auto sm:max-w-3xl">
        <DialogHeader>
          <DialogTitle>Calcular repasses</DialogTitle>
          <DialogDescription>
            Considera os recebimentos ainda não repassados até a data. Cada recebimento entra em um único repasse ativo; cancelar o repasse o libera para novo cálculo.
          </DialogDescription>
        </DialogHeader>
        <div className="space-y-4">
          {error && (
            <Alert variant="destructive">
              <AlertCircle />
              <AlertDescription>{error}</AlertDescription>
            </Alert>
          )}
          <div className="flex flex-wrap items-end gap-3">
            <FormField id="tr-end" label="Recebimentos até" required>
              <Input
                id="tr-end"
                type="date"
                max={todayCivil()}
                value={periodEnd}
                onChange={(e) => {
                  setPeriodEnd(e.target.value)
                  setPreview(null)
                  setResult(null)
                }}
                className="w-44"
              />
            </FormField>
            <Button type="button" variant="outline" onClick={() => void loadPreview()} disabled={pending}>
              {previewTransfers.isPending ? <Loader2 className="animate-spin" /> : <Eye />} Pré-visualizar
            </Button>
          </div>
          {result && (
            <Alert>
              <CheckCircle2 />
              <AlertDescription>
                {result.created.length} repasse(s) calculado(s){result.skippedContracts > 0 ? `; ${result.skippedContracts} contrato(s) sem valores disponíveis ou já em cálculo.` : '.'} Revise as deduções e aprove cada repasse.
              </AlertDescription>
            </Alert>
          )}
          {preview && !result && (
            preview.length === 0 ? (
              <p className="rounded-md border border-dashed px-3 py-4 text-center text-sm text-muted-foreground">Nenhum recebimento disponível para repasse até a data.</p>
            ) : (
              <ul className="divide-y rounded-md border" aria-label="Prévia dos repasses">
                {preview.map((p) => (
                  <li key={`${p.ownerId}-${p.contractId}`} className="flex flex-wrap items-center gap-3 px-3 py-2 text-sm">
                    <span className="min-w-0 flex-1">
                      <span className="block truncate font-medium">{p.ownerName}</span>
                      <span className="block text-xs text-muted-foreground">
                        {p.contractCode} · {p.propertyCode} · {p.items} recebimento(s) de {formatDate(p.periodStart)} a {formatDate(p.periodEnd)}
                      </span>
                    </span>
                    <span className="text-right text-xs text-muted-foreground tabular-nums">
                      Bruto {formatCurrency(p.grossAmount)}
                      <br />
                      Taxa −{formatCurrency(p.adminFeeAmount)}
                    </span>
                    <span className="w-28 text-right font-medium tabular-nums">{formatCurrency(p.netAmount)}</span>
                  </li>
                ))}
              </ul>
            )
          )}
        </div>
        <DialogFooter className="items-center">
          {preview && !result && preview.length > 0 && <span className="mr-auto text-sm text-muted-foreground">Líquido total {formatCurrency(total)}</span>}
          <Button type="button" variant="outline" onClick={onClose} disabled={pending}>
            {result ? 'Fechar' : 'Cancelar'}
          </Button>
          {!result && (
            <Button type="button" onClick={() => void run()} disabled={pending || !preview || preview.length === 0}>
              {calculate.isPending ? <Loader2 className="animate-spin" /> : <Calculator />} Calcular repasses
            </Button>
          )}
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}

const NONE = 'none'

export function DeductionDialog({ transfer, onClose }: { transfer: TransferDetail; onClose: () => void }) {
  const { data: me } = useSession()
  const { addDeduction } = useTransferActions(transfer.id)
  const [type, setType] = useState<DeductionType>('Manutencao')
  const [maintenanceId, setMaintenanceId] = useState(NONE)
  const [description, setDescription] = useState('')
  const [amount, setAmount] = useState('')
  const [errors, setErrors] = useState<Record<string, string>>({})
  const maintenance = useMaintenanceList(
    { search: '', status: null, priority: null, contractId: transfer.contractId, openOnly: false, page: 1, pageSize: 50 },
    type === 'Manutencao' && hasPermission(me, 'maintenance.read'),
  )
  const deductible = (maintenance.data?.items ?? []).filter(
    (m) => m.chargeTo === 'Proprietario' && m.costAmount !== null && (m.status === 'Aprovada' || m.status === 'EmExecucao' || m.status === 'Concluida'),
  )

  const chooseMaintenance = (value: string) => {
    setMaintenanceId(value)
    const m = deductible.find((x) => String(x.id) === value)
    if (m) {
      setDescription(`${m.code} · ${m.title}`.slice(0, 200))
      setAmount(m.costAmount !== null ? m.costAmount.toLocaleString('pt-BR', { minimumFractionDigits: 2, useGrouping: false }) : '')
    }
  }

  return (
    <FormDialog
      title="Lançar dedução"
      description={`Valor líquido atual ${formatCurrency(transfer.netAmount)}. As deduções não podem superá-lo.`}
      submitLabel="Lançar dedução"
      onClose={onClose}
      onSubmit={async () => {
        const e: Record<string, string> = {}
        if (!description.trim()) e.description = 'Informe a descrição.'
        const value = readMoney(amount)
        if (typeof value === 'string') e.amount = value
        else if (value !== null && value > transfer.netAmount) e.amount = 'Maior que o líquido do repasse.'
        setErrors(e)
        if (Object.keys(e).length || typeof value !== 'number') return false
        await addDeduction.mutateAsync({
          type,
          description: description.trim(),
          amount: value,
          maintenanceRequestId: type === 'Manutencao' && maintenanceId !== NONE ? Number(maintenanceId) : null,
          version: transfer.version,
        })
        toast.success('Dedução lançada.')
      }}
    >
      <FormField id="ded-type" label="Tipo" required>
        <Select
          value={type}
          onValueChange={(v) => {
            setType(v as DeductionType)
            setMaintenanceId(NONE)
          }}
        >
          <SelectTrigger id="ded-type" className="w-full">
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            {DEDUCTION_TYPES.map((t) => (
              <SelectItem key={t} value={t}>
                {DEDUCTION_TYPE_LABEL[t]}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
      </FormField>
      {type === 'Manutencao' && (
        <FormField id="ded-maint" label="Manutenção do contrato" hint="Aprovadas, em execução ou concluídas, pagas pelo proprietário.">
          <Select value={maintenanceId} onValueChange={chooseMaintenance}>
            <SelectTrigger id="ded-maint" className="w-full">
              <SelectValue placeholder={maintenance.isPending ? 'Carregando…' : 'Escolha'} />
            </SelectTrigger>
            <SelectContent>
              <SelectItem value={NONE}>Sem vínculo</SelectItem>
              {deductible.map((m) => (
                <SelectItem key={m.id} value={String(m.id)}>
                  {m.code} · {m.title} · {formatCurrency(m.costAmount)}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
        </FormField>
      )}
      <FormField id="ded-desc" label="Descrição" required error={errors.description}>
        <Input maxLength={200} value={description} onChange={(e) => setDescription(e.target.value)} {...fieldA11y('ded-desc', errors.description)} />
      </FormField>
      <FormField id="ded-amount" label="Valor (R$)" required error={errors.amount}>
        <Input inputMode="decimal" value={amount} onChange={(e) => setAmount(e.target.value)} {...fieldA11y('ded-amount', errors.amount)} />
      </FormField>
    </FormDialog>
  )
}

export function MarkPaidDialog({ transfer, onClose }: { transfer: TransferDetail; onClose: () => void }) {
  const { markPaid } = useTransferActions(transfer.id)
  const [paidAt, setPaidAt] = useState(todayCivil())
  const [reference, setReference] = useState('')
  const [errors, setErrors] = useState<Record<string, string>>({})
  return (
    <FormDialog
      title={`Baixa do repasse ${transfer.code}`}
      description={`Registra o pagamento manual de ${formatCurrency(transfer.netAmount)} a ${transfer.beneficiary.name}.`}
      submitLabel="Registrar pagamento"
      onClose={onClose}
      onSubmit={async () => {
        const e: Record<string, string> = {}
        if (!paidAt || paidAt > todayCivil()) e.paidAt = 'Informe uma data até hoje.'
        if (!reference.trim()) e.reference = 'Informe a referência (comprovante, Pix…).'
        setErrors(e)
        if (Object.keys(e).length) return false
        await markPaid.mutateAsync({ paidAt, reference: reference.trim(), version: transfer.version })
        toast.success(`Repasse ${transfer.code} pago.`)
      }}
    >
      <FormField id="paid-at" label="Data do pagamento" required error={errors.paidAt}>
        <Input type="date" max={todayCivil()} value={paidAt} onChange={(e) => setPaidAt(e.target.value)} {...fieldA11y('paid-at', errors.paidAt)} />
      </FormField>
      <FormField id="paid-ref" label="Referência" required error={errors.reference}>
        <Input maxLength={100} value={reference} onChange={(e) => setReference(e.target.value)} {...fieldA11y('paid-ref', errors.reference)} />
      </FormField>
    </FormDialog>
  )
}
