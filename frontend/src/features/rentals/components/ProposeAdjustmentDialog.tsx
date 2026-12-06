import { useState } from 'react'
import { toast } from 'sonner'
import { FormField } from '@/components/form/FormField'
import { fieldA11y } from '@/components/form/field-a11y'
import { Checkbox } from '@/components/ui/checkbox'
import { Input } from '@/components/ui/input'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Textarea } from '@/components/ui/textarea'
import { decimalPlaces, parseDecimal } from '@/lib/brazil'
import { formatCurrency, formatDate } from '@/lib/format'
import { useAdjustmentIndexes, useProposeAdjustment } from '../hooks'
import { adjustedRent, monthStart } from '../schemas'
import { FormDialog } from './FormDialog'

export interface AdjustmentTarget {
  contractId: number
  contractCode: string
  currentRent: number
  nextAdjustmentDate: string
  adjustmentIndexId: number
}

/**
 * Proposta de reajuste com o percentual oficial do índice (fonte e período de referência obrigatórios).
 * A aprovação exige outro usuário; a aplicação muda o aluguel a partir da competência de vigência.
 */
export function ProposeAdjustmentDialog({ target, onClose }: { target: AdjustmentTarget; onClose: () => void }) {
  const indexes = useAdjustmentIndexes()
  const propose = useProposeAdjustment()
  const [indexId, setIndexId] = useState(String(target.adjustmentIndexId))
  const [baseDate, setBaseDate] = useState(target.nextAdjustmentDate)
  const [referencePeriod, setReferencePeriod] = useState('')
  const [percent, setPercent] = useState('')
  const [source, setSource] = useState('')
  const [effective, setEffective] = useState(target.nextAdjustmentDate.slice(0, 7))
  const [confirmNegative, setConfirmNegative] = useState(false)
  const [errors, setErrors] = useState<Record<string, string>>({})

  const parsed = parseDecimal(percent)
  const valid = parsed !== null && !Number.isNaN(parsed) && parsed > -100 && parsed <= 100 && decimalPlaces(parsed) <= 6
  const negative = valid && parsed < 0

  return (
    <FormDialog
      title={`Propor reajuste · ${target.contractCode}`}
      description={`Aluguel atual ${formatCurrency(target.currentRent)} · aniversário em ${formatDate(target.nextAdjustmentDate)}.`}
      submitLabel="Propor reajuste"
      wide
      onClose={onClose}
      onSubmit={async () => {
        const e: Record<string, string> = {}
        if (!baseDate) e.baseDate = 'Informe a data-base.'
        if (!referencePeriod.trim()) e.referencePeriod = 'Informe o período de referência.'
        if (!valid) e.percent = 'Percentual entre -100 e 100, com até 6 casas.'
        if (!source.trim()) e.source = 'Informe a fonte oficial e a data da consulta.'
        if (negative && !confirmNegative) e.negative = 'Confirme a redução do aluguel.'
        setErrors(e)
        if (Object.keys(e).length || parsed === null) return false
        await propose.mutateAsync({
          contractId: target.contractId,
          adjustmentIndexId: Number(indexId) || null,
          baseDate,
          referencePeriod: referencePeriod.trim(),
          percent: parsed,
          source: source.trim(),
          effectiveCompetence: effective ? monthStart(effective) : null,
          confirmNegative,
        })
        toast.success('Reajuste proposto: aguarda aprovação de outro usuário.')
      }}
    >
      <div className="grid gap-4 sm:grid-cols-2">
        <FormField id="adj-index" label="Índice" required>
          <Select value={indexId} onValueChange={setIndexId} disabled={!indexes.data}>
            <SelectTrigger id="adj-index" className="w-full">
              <SelectValue placeholder="Carregando…" />
            </SelectTrigger>
            <SelectContent>
              {(indexes.data ?? []).map((i) => (
                <SelectItem key={i.id} value={String(i.id)}>
                  {i.name}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
        </FormField>
        <FormField id="adj-base" label="Data-base" required error={errors.baseDate}>
          <Input type="date" value={baseDate} onChange={(e) => setBaseDate(e.target.value)} {...fieldA11y('adj-base', errors.baseDate)} />
        </FormField>
        <FormField id="adj-period" label="Período de referência" required error={errors.referencePeriod} hint="Ex.: acumulado 12 meses até 10/2026.">
          <Input maxLength={60} value={referencePeriod} onChange={(e) => setReferencePeriod(e.target.value)} {...fieldA11y('adj-period', errors.referencePeriod, true)} />
        </FormField>
        <FormField id="adj-percent" label="Percentual acumulado (%)" required error={errors.percent} hint="Até 6 casas decimais.">
          <Input inputMode="decimal" value={percent} onChange={(e) => setPercent(e.target.value)} {...fieldA11y('adj-percent', errors.percent, true)} />
        </FormField>
        <FormField id="adj-effective" label="Vigora a partir da competência" hint="Vazio usa o mês do aniversário.">
          <Input id="adj-effective" type="month" value={effective} onChange={(e) => setEffective(e.target.value)} />
        </FormField>
        <div className="rounded-md border bg-muted/30 px-3 py-2 text-sm">
          <div className="text-xs text-muted-foreground">Novo aluguel</div>
          <div className="text-lg font-semibold tabular-nums">{valid ? formatCurrency(adjustedRent(target.currentRent, parsed)) : '—'}</div>
        </div>
      </div>
      <FormField id="adj-source" label="Fonte oficial" required error={errors.source} hint="Ex.: IBGE/FGV, link ou publicação e data da consulta.">
        <Textarea rows={2} maxLength={500} value={source} onChange={(e) => setSource(e.target.value)} {...fieldA11y('adj-source', errors.source, true)} />
      </FormField>
      {negative && (
        <div className="space-y-1">
          <label className="flex items-center gap-2 text-sm">
            <Checkbox checked={confirmNegative} onCheckedChange={(v) => setConfirmNegative(v === true)} />
            Confirmo que o índice acumulado é negativo e o aluguel será reduzido
          </label>
          {errors.negative && <p className="text-sm text-destructive">{errors.negative}</p>}
        </div>
      )}
    </FormDialog>
  )
}
