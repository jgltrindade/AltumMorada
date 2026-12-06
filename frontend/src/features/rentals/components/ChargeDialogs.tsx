import { Loader2 } from 'lucide-react'
import { useState } from 'react'
import { toast } from 'sonner'
import { FormField } from '@/components/form/FormField'
import { fieldA11y } from '@/components/form/field-a11y'
import { Checkbox } from '@/components/ui/checkbox'
import { Input } from '@/components/ui/input'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Textarea } from '@/components/ui/textarea'
import { ApiError } from '@/services/http'
import { decimalToInput, toOptionalText } from '@/lib/brazil'
import { errorMessage } from '@/lib/errors'
import { formatCurrency } from '@/lib/format'
import { useAddChargeItem, usePaymentPreview, useRegisterPayment } from '../hooks'
import {
  CHARGE_ITEM_TYPE_LABEL,
  MANUAL_CHARGE_ITEM_TYPES,
  RENTAL_PAYMENT_METHOD_LABEL,
  RENTAL_PAYMENT_METHODS,
  todayCivil,
  type ChargeDetail,
  type RentalPaymentMethod,
} from '../schemas'
import { readMoney } from '../forms'
import { FormDialog } from './FormDialog'

/** Chave de idempotência do registro: gerada uma vez por abertura do diálogo (reenvio devolve o mesmo pagamento). */
function newIdempotencyKey(): string {
  return typeof crypto !== 'undefined' && 'randomUUID' in crypto ? crypto.randomUUID() : `${Date.now()}-${Math.random().toString(36).slice(2)}`
}

export function PaymentDialog({ charge, canWaive, onClose }: { charge: ChargeDetail; canWaive: boolean; onClose: () => void }) {
  const register = useRegisterPayment(charge.id)
  const [idempotencyKey] = useState(newIdempotencyKey)
  const [paymentDate, setPaymentDate] = useState(todayCivil())
  const [amount, setAmount] = useState('')
  const [method, setMethod] = useState<RentalPaymentMethod>('Pix')
  const [reference, setReference] = useState('')
  const [notes, setNotes] = useState('')
  const [waive, setWaive] = useState(false)
  const [waiverReason, setWaiverReason] = useState('')
  const [errors, setErrors] = useState<Record<string, string>>({})
  const validDate = /^\d{4}-\d{2}-\d{2}$/.test(paymentDate) && paymentDate <= todayCivil()
  const preview = usePaymentPreview(charge.id, paymentDate, validDate)
  const p = preview.data
  const hasLate = !!p && p.lateFee + p.interest > 0
  const due = p ? (waive ? p.balance : p.totalDue) : charge.balance

  return (
    <FormDialog
      title={`Registrar pagamento · ${charge.contractCode}`}
      description="Pagamentos parciais são alocados primeiro em encargos (multa e juros), depois nos demais itens."
      submitLabel="Registrar pagamento"
      onClose={onClose}
      onSubmit={async () => {
        const e: Record<string, string> = {}
        if (!validDate) e.date = 'Informe uma data até hoje.'
        const value = readMoney(amount || decimalToInput(due))
        if (typeof value === 'string') e.amount = value
        else if (value !== null && value <= 0) e.amount = 'Informe um valor maior que zero.'
        if (waive && !waiverReason.trim()) e.waiver = 'Informe o motivo da dispensa.'
        setErrors(e)
        if (Object.keys(e).length || typeof value !== 'number') return false
        if (!p) throw new Error('Aguarde o cálculo dos encargos.')
        try {
          await register.mutateAsync({
            paymentDate,
            amount: value,
            method,
            reference: toOptionalText(reference),
            notes: toOptionalText(notes),
            idempotencyKey,
            expectedLateFee: waive ? null : p.lateFee,
            expectedInterest: waive ? null : p.interest,
            waiveLateCharges: waive,
            waiverReason: waive ? waiverReason.trim() : null,
          })
        } catch (err) {
          if (err instanceof ApiError && err.code === 'payments.late_changed') void preview.refetch()
          throw err
        }
        toast.success(`Pagamento de ${formatCurrency(value)} registrado.`)
      }}
    >
      <div className="grid gap-4 sm:grid-cols-2">
        <FormField id="pay-date" label="Data do pagamento" required error={errors.date}>
          <Input type="date" max={todayCivil()} value={paymentDate} onChange={(e) => setPaymentDate(e.target.value)} {...fieldA11y('pay-date', errors.date)} />
        </FormField>
        <FormField id="pay-method" label="Forma" required>
          <Select value={method} onValueChange={(v) => setMethod(v as RentalPaymentMethod)}>
            <SelectTrigger id="pay-method" className="w-full">
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              {RENTAL_PAYMENT_METHODS.map((m) => (
                <SelectItem key={m} value={m}>
                  {RENTAL_PAYMENT_METHOD_LABEL[m]}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
        </FormField>
      </div>

      <div className="rounded-md border bg-muted/30 px-3 py-2 text-sm" aria-live="polite">
        {preview.isFetching && !p ? (
          <span className="flex items-center gap-2 text-muted-foreground">
            <Loader2 className="size-4 animate-spin" /> Calculando encargos…
          </span>
        ) : preview.error ? (
          <span className="text-destructive">{errorMessage(preview.error)}</span>
        ) : p ? (
          <dl className="grid grid-cols-2 gap-x-4 gap-y-1">
            <dt className="text-muted-foreground">Saldo da cobrança</dt>
            <dd className="text-right tabular-nums">{formatCurrency(p.balance)}</dd>
            <dt className="text-muted-foreground">Dias de atraso</dt>
            <dd className="text-right tabular-nums">{p.daysLate}</dd>
            <dt className="text-muted-foreground">Multa{p.lateFeeAlreadyApplied ? ' (já lançada)' : ''}</dt>
            <dd className={`text-right tabular-nums ${waive ? 'line-through' : ''}`}>{formatCurrency(p.lateFee)}</dd>
            <dt className="text-muted-foreground">Juros</dt>
            <dd className={`text-right tabular-nums ${waive ? 'line-through' : ''}`}>{formatCurrency(p.interest)}</dd>
            <dt className="font-medium">Total para quitar</dt>
            <dd className="text-right font-semibold tabular-nums">{formatCurrency(due)}</dd>
          </dl>
        ) : (
          <span className="text-muted-foreground">Informe a data para calcular os encargos.</span>
        )}
      </div>

      <FormField id="pay-amount" label="Valor recebido (R$)" required error={errors.amount} hint="Vazio registra o total para quitar.">
        <Input inputMode="decimal" placeholder={decimalToInput(due)} value={amount} onChange={(e) => setAmount(e.target.value)} {...fieldA11y('pay-amount', errors.amount, true)} />
      </FormField>

      {canWaive && hasLate && (
        <div className="space-y-2 rounded-md border px-3 py-2">
          <label className="flex items-center gap-2 text-sm">
            <Checkbox checked={waive} onCheckedChange={(v) => setWaive(v === true)} />
            Dispensar multa e juros deste pagamento
          </label>
          {waive && (
            <FormField id="pay-waiver" label="Motivo da dispensa" required error={errors.waiver}>
              <Input maxLength={500} value={waiverReason} onChange={(e) => setWaiverReason(e.target.value)} {...fieldA11y('pay-waiver', errors.waiver)} />
            </FormField>
          )}
        </div>
      )}

      <div className="grid gap-4 sm:grid-cols-2">
        <FormField id="pay-ref" label="Referência" hint="Ex.: identificador do Pix ou nº do comprovante.">
          <Input id="pay-ref" maxLength={100} value={reference} onChange={(e) => setReference(e.target.value)} />
        </FormField>
        <FormField id="pay-notes" label="Observações">
          <Textarea id="pay-notes" rows={1} maxLength={500} value={notes} onChange={(e) => setNotes(e.target.value)} />
        </FormField>
      </div>
    </FormDialog>
  )
}

export function ChargeItemDialog({ charge, onClose }: { charge: ChargeDetail; onClose: () => void }) {
  const add = useAddChargeItem(charge.id)
  const [type, setType] = useState<(typeof MANUAL_CHARGE_ITEM_TYPES)[number]>('TaxaExtra')
  const [description, setDescription] = useState('')
  const [amount, setAmount] = useState('')
  const [errors, setErrors] = useState<Record<string, string>>({})
  return (
    <FormDialog
      title="Lançar item na cobrança"
      description="Desconto é lançado como valor negativo; ajuste pode ser positivo ou negativo."
      submitLabel="Lançar item"
      onClose={onClose}
      onSubmit={async () => {
        const e: Record<string, string> = {}
        if (!description.trim()) e.description = 'Informe a descrição.'
        const value = readMoney(amount, { allowNegative: type === 'Ajuste' })
        if (typeof value === 'string') e.amount = value
        setErrors(e)
        if (Object.keys(e).length || typeof value !== 'number') return false
        await add.mutateAsync({ type, description: description.trim(), amount: type === 'Desconto' ? -Math.abs(value) : value, version: charge.version })
        toast.success('Item lançado.')
      }}
    >
      <FormField id="item-type" label="Tipo" required>
        <Select value={type} onValueChange={(v) => setType(v as typeof type)}>
          <SelectTrigger id="item-type" className="w-full">
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            {MANUAL_CHARGE_ITEM_TYPES.map((t) => (
              <SelectItem key={t} value={t}>
                {CHARGE_ITEM_TYPE_LABEL[t]}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
      </FormField>
      <FormField id="item-desc" label="Descrição" required error={errors.description}>
        <Input maxLength={200} value={description} onChange={(e) => setDescription(e.target.value)} {...fieldA11y('item-desc', errors.description)} />
      </FormField>
      <FormField id="item-amount" label={type === 'Desconto' ? 'Valor do desconto (R$)' : 'Valor (R$)'} required error={errors.amount}>
        <Input inputMode="decimal" value={amount} onChange={(e) => setAmount(e.target.value)} {...fieldA11y('item-amount', errors.amount)} />
      </FormField>
    </FormDialog>
  )
}
