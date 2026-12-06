import { useState } from 'react'
import { toast } from 'sonner'
import { FormField } from '@/components/form/FormField'
import { fieldA11y } from '@/components/form/field-a11y'
import { LoadingBlock, ErrorState } from '@/components/feedback/States'
import { Input } from '@/components/ui/input'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Textarea } from '@/components/ui/textarea'
import { ClientPicker } from '@/features/commercial/components/Pickers'
import { useProperty } from '@/features/properties/hooks'
import { toOptionalText } from '@/lib/brazil'
import { formatDate } from '@/lib/format'
import { useActivateContract, useAddGuarantee, useSaveOccurrence, useSetContractParties, useTerminateContract } from '../hooks'
import {
  GUARANTEE_TYPE_LABEL,
  GUARANTEE_TYPES,
  OCCURRENCE_TYPE_LABEL,
  OCCURRENCE_TYPES,
  todayCivil,
  type ContractDetail,
  type GuaranteeType,
  type Occurrence,
  type OccurrenceType,
} from '../schemas'
import { readMoney } from '../forms'
import { FormDialog } from './FormDialog'
import { partiesToBody, partyRowsFrom, type PartyRow } from '../forms'
import { PartiesEditor } from './PartiesEditor'

export function ActivateContractDialog({ contract, onClose }: { contract: ContractDetail; onClose: () => void }) {
  const activate = useActivateContract(contract.id)
  const [signedAt, setSignedAt] = useState(todayCivil())
  const [error, setError] = useState<string>()
  return (
    <FormDialog
      title={`Ativar ${contract.code}`}
      description="Confirma a assinatura: o imóvel passa a ficar ocupado, a oferta é marcada como alugada e a negociação de origem é ganha."
      submitLabel="Ativar contrato"
      onClose={onClose}
      onSubmit={async () => {
        if (!signedAt) return (setError('Informe a data de assinatura.'), false)
        if (signedAt > todayCivil()) return (setError('A assinatura não pode estar no futuro.'), false)
        await activate.mutateAsync({ signedAt, version: contract.version })
        toast.success(`Contrato ${contract.code} ativado.`)
      }}
    >
      <FormField id="act-signed" label="Data da assinatura" required error={error}>
        <Input type="date" max={todayCivil()} value={signedAt} onChange={(e) => setSignedAt(e.target.value)} {...fieldA11y('act-signed', error)} />
      </FormField>
    </FormDialog>
  )
}

export function TerminateContractDialog({ contract, onClose }: { contract: ContractDetail; onClose: () => void }) {
  const terminate = useTerminateContract(contract.id)
  const [kind, setKind] = useState<'Encerrado' | 'Rescindido'>('Encerrado')
  const [date, setDate] = useState(todayCivil())
  const [reason, setReason] = useState('')
  const [errors, setErrors] = useState<{ date?: string; reason?: string }>({})
  return (
    <FormDialog
      title={`Encerrar ${contract.code}`}
      description="Cobranças em aberto de competências posteriores à data são canceladas e reajustes pendentes, descartados. As anteriores continuam cobráveis."
      submitLabel={kind === 'Encerrado' ? 'Encerrar contrato' : 'Rescindir contrato'}
      destructive
      onClose={onClose}
      onSubmit={async () => {
        const e: typeof errors = {}
        if (!date) e.date = 'Informe a data.'
        else if (date > todayCivil()) e.date = 'A data não pode estar no futuro.'
        else if (date < contract.startDate) e.date = 'A data não pode ser anterior ao início.'
        if (!reason.trim()) e.reason = 'Informe o motivo.'
        setErrors(e)
        if (e.date || e.reason) return false
        await terminate.mutateAsync({ kind, date, reason: reason.trim(), version: contract.version })
        toast.success(`Contrato ${contract.code} ${kind === 'Encerrado' ? 'encerrado' : 'rescindido'}.`)
      }}
    >
      <div className="grid gap-4 sm:grid-cols-2">
        <FormField id="term-kind" label="Tipo">
          <Select value={kind} onValueChange={(v) => setKind(v as typeof kind)}>
            <SelectTrigger id="term-kind" className="w-full">
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              <SelectItem value="Encerrado">Encerramento (fim de vigência/acordo)</SelectItem>
              <SelectItem value="Rescindido">Rescisão</SelectItem>
            </SelectContent>
          </Select>
        </FormField>
        <FormField id="term-date" label="Data" required error={errors.date}>
          <Input type="date" max={todayCivil()} value={date} onChange={(e) => setDate(e.target.value)} {...fieldA11y('term-date', errors.date)} />
        </FormField>
      </div>
      <FormField id="term-reason" label="Motivo" required error={errors.reason}>
        <Textarea rows={3} maxLength={500} value={reason} onChange={(e) => setReason(e.target.value)} {...fieldA11y('term-reason', errors.reason)} />
      </FormField>
    </FormDialog>
  )
}

export function GuaranteeDialog({ contract, onClose }: { contract: ContractDetail; onClose: () => void }) {
  const add = useAddGuarantee(contract.id)
  const [type, setType] = useState<GuaranteeType>('Caucao')
  const [amount, setAmount] = useState('')
  const [guarantor, setGuarantor] = useState<{ id: number; name: string } | null>(null)
  const [insurer, setInsurer] = useState('')
  const [policy, setPolicy] = useState('')
  const [validFrom, setValidFrom] = useState(contract.startDate)
  const [validTo, setValidTo] = useState('')
  const [notes, setNotes] = useState('')
  const [errors, setErrors] = useState<Record<string, string>>({})
  const needsPolicy = type === 'SeguroFianca' || type === 'TituloCapitalizacao'

  return (
    <FormDialog
      title="Nova garantia"
      description="Caução exige valor; fiador exige o cliente; seguro-fiança e título exigem emissor e vigência final."
      submitLabel="Registrar garantia"
      wide
      onClose={onClose}
      onSubmit={async () => {
        const e: Record<string, string> = {}
        const money = readMoney(amount, { required: type === 'Caucao' })
        if (typeof money === 'string') e.amount = money
        if (type === 'Fiador' && !guarantor) e.guarantor = 'Escolha o fiador.'
        if (needsPolicy && !insurer.trim()) e.insurer = 'Informe a seguradora/emissor.'
        if (needsPolicy && !validTo) e.validTo = 'Informe a vigência final.'
        if (!validFrom) e.validFrom = 'Informe o início.'
        if (validTo && validFrom && validTo < validFrom) e.validTo = 'Não pode ser anterior ao início.'
        setErrors(e)
        if (Object.keys(e).length) return false
        await add.mutateAsync({
          type,
          amount: typeof money === 'number' ? money : null,
          guarantorClientId: type === 'Fiador' ? (guarantor?.id ?? null) : null,
          insurer: toOptionalText(insurer),
          policyNumber: toOptionalText(policy),
          validFrom,
          validTo: validTo || null,
          notes: toOptionalText(notes),
          version: contract.version,
        })
        toast.success('Garantia registrada.')
      }}
    >
      <div className="grid gap-4 sm:grid-cols-2">
        <FormField id="g-type" label="Tipo" required>
          <Select value={type} onValueChange={(v) => setType(v as GuaranteeType)}>
            <SelectTrigger id="g-type" className="w-full">
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              {GUARANTEE_TYPES.map((t) => (
                <SelectItem key={t} value={t}>
                  {GUARANTEE_TYPE_LABEL[t]}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
        </FormField>
        {type !== 'SemGarantia' && (
          <FormField id="g-amount" label="Valor (R$)" required={type === 'Caucao'} error={errors.amount}>
            <Input inputMode="decimal" value={amount} onChange={(e) => setAmount(e.target.value)} {...fieldA11y('g-amount', errors.amount)} />
          </FormField>
        )}
        <FormField id="g-from" label="Vigência inicial" required error={errors.validFrom}>
          <Input type="date" value={validFrom} onChange={(e) => setValidFrom(e.target.value)} {...fieldA11y('g-from', errors.validFrom)} />
        </FormField>
        <FormField id="g-to" label="Vigência final" required={needsPolicy} error={errors.validTo}>
          <Input type="date" value={validTo} onChange={(e) => setValidTo(e.target.value)} {...fieldA11y('g-to', errors.validTo)} />
        </FormField>
        {needsPolicy && (
          <>
            <FormField id="g-insurer" label="Seguradora/emissor" required error={errors.insurer}>
              <Input maxLength={150} value={insurer} onChange={(e) => setInsurer(e.target.value)} {...fieldA11y('g-insurer', errors.insurer)} />
            </FormField>
            <FormField id="g-policy" label="Apólice/número">
              <Input id="g-policy" maxLength={60} value={policy} onChange={(e) => setPolicy(e.target.value)} />
            </FormField>
          </>
        )}
      </div>
      {type === 'Fiador' && (
        <fieldset className="space-y-2">
          <legend className="text-sm font-medium">
            Fiador <span className="text-destructive">*</span> {guarantor && <span className="font-normal text-muted-foreground">· {guarantor.name}</span>}
          </legend>
          <ClientPicker selectedId={guarantor?.id ?? null} onSelect={setGuarantor} />
          {errors.guarantor && <p className="text-sm text-destructive">{errors.guarantor}</p>}
        </fieldset>
      )}
      <FormField id="g-notes" label="Observações">
        <Textarea id="g-notes" rows={2} maxLength={1000} value={notes} onChange={(e) => setNotes(e.target.value)} />
      </FormField>
    </FormDialog>
  )
}

/** Alteração das partes vigentes. Fora da elaboração, a troca encerra a parte antiga e cria a nova (histórico). */
export function PartiesDialog({ contract, onClose }: { contract: ContractDetail; onClose: () => void }) {
  const property = useProperty(contract.propertyId)
  const setParties = useSetContractParties(contract.id)
  const [rows, setRows] = useState<PartyRow[]>(() => partyRowsFrom(contract.parties))
  const owners = (property.data?.owners ?? []).filter((o) => o.endDate === null).map((o) => ({ ownerId: o.ownerId, ownerName: o.ownerName, sharePercent: o.sharePercent }))
  return (
    <FormDialog
      title="Partes do contrato"
      description={contract.status === 'EmElaboracao' ? undefined : 'As partes substituídas ficam no histórico com a data de saída.'}
      submitLabel="Salvar partes"
      wide
      onClose={onClose}
      onSubmit={async () => {
        const body = partiesToBody(rows)
        if ('error' in body) throw new Error(body.error)
        await setParties.mutateAsync({ parties: body.parties, version: contract.version })
        toast.success('Partes atualizadas.')
      }}
    >
      {property.isPending ? (
        <LoadingBlock rows={3} />
      ) : property.error ? (
        <ErrorState error={property.error} onRetry={() => void property.refetch()} />
      ) : (
        <PartiesEditor rows={rows} onChange={setRows} owners={owners} />
      )}
    </FormDialog>
  )
}

export function OccurrenceDialog({ contractId, occurrence, onClose }: { contractId: number; occurrence: Occurrence | null; onClose: () => void }) {
  const save = useSaveOccurrence(contractId)
  const [type, setType] = useState<OccurrenceType>(occurrence?.type ?? 'Notificacao')
  const [occurredOn, setOccurredOn] = useState(occurrence?.occurredOn ?? todayCivil())
  const [description, setDescription] = useState(occurrence?.description ?? '')
  const [errors, setErrors] = useState<{ date?: string; description?: string }>({})
  return (
    <FormDialog
      title={occurrence ? 'Editar ocorrência' : 'Nova ocorrência'}
      description={occurrence ? `Registrada em ${formatDate(occurrence.occurredOn)}.` : 'Notificações, reclamações, vistorias e acordos do contrato.'}
      submitLabel="Salvar"
      onClose={onClose}
      onSubmit={async () => {
        const e: typeof errors = {}
        if (!occurredOn) e.date = 'Informe a data.'
        if (!description.trim()) e.description = 'Descreva a ocorrência.'
        setErrors(e)
        if (e.date || e.description) return false
        await save.mutateAsync({
          id: occurrence?.id ?? null,
          body: { type, occurredOn, description: description.trim(), responsibleUserId: occurrence?.responsibleUserId ?? null, version: occurrence?.version ?? null },
        })
        toast.success('Ocorrência salva.')
      }}
    >
      <div className="grid gap-4 sm:grid-cols-2">
        <FormField id="oc-type" label="Tipo" required>
          <Select value={type} onValueChange={(v) => setType(v as OccurrenceType)}>
            <SelectTrigger id="oc-type" className="w-full">
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              {OCCURRENCE_TYPES.map((t) => (
                <SelectItem key={t} value={t}>
                  {OCCURRENCE_TYPE_LABEL[t]}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
        </FormField>
        <FormField id="oc-date" label="Data" required error={errors.date}>
          <Input type="date" value={occurredOn} onChange={(e) => setOccurredOn(e.target.value)} {...fieldA11y('oc-date', errors.date)} />
        </FormField>
      </div>
      <FormField id="oc-desc" label="Descrição" required error={errors.description}>
        <Textarea rows={4} maxLength={2000} value={description} onChange={(e) => setDescription(e.target.value)} {...fieldA11y('oc-desc', errors.description)} />
      </FormField>
    </FormDialog>
  )
}
