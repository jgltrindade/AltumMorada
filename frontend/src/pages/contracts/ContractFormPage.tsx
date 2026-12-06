import { AlertCircle, AlertTriangle, ArrowLeft, Loader2, Save } from 'lucide-react'
import { useState } from 'react'
import { Link, useNavigate, useParams, useSearchParams } from 'react-router'
import { toast } from 'sonner'
import { SearchInput } from '@/components/data/SearchInput'
import { EmptyState, ErrorState, LoadingBlock } from '@/components/feedback/States'
import { FormField } from '@/components/form/FormField'
import { fieldA11y } from '@/components/form/field-a11y'
import { PageHeader } from '@/components/page/PageHeader'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Checkbox } from '@/components/ui/checkbox'
import { Input } from '@/components/ui/input'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Textarea } from '@/components/ui/textarea'
import { hasPermission, useSession } from '@/features/auth/hooks'
import { useBrokers, useProperty } from '@/features/properties/hooks'
import { PartiesEditor, type OwnerOption } from '@/features/rentals/components/PartiesEditor'
import { partiesToBody, partyRowsFrom, type PartyRow } from '@/features/rentals/forms'
import { useAdjustmentIndexes, useContract, useContractOfferOptions, useContractPrefill, useSaveContract } from '@/features/rentals/hooks'
import { addDaysCivil, addMonthsCivil, todayCivil, type ContractBody, type ContractDetail, type ContractPrefill } from '@/features/rentals/schemas'
import { useDebouncedValue } from '@/hooks/use-debounced-value'
import { decimalPlaces, decimalToInput, parseDecimal, toOptionalNumber, toOptionalText } from '@/lib/brazil'
import { detailedErrorMessage, fieldErrorsOf } from '@/lib/errors'
import { formatCurrency } from '@/lib/format'
import { positiveInt } from '@/lib/paging'

/** Cadastro (a partir de negociação ou oferta de locação) e edição de contrato em elaboração. */
export function ContractFormPage() {
  const id = useParams().id
  return id ? <EditContract id={Number(id)} /> : <NewContract />
}

function NewContract() {
  const [searchParams, setSearchParams] = useSearchParams()
  const negotiationId = searchParams.has('negociacao') ? positiveInt(searchParams.get('negociacao'), 0) || null : null
  const offerId = searchParams.has('oferta') ? positiveInt(searchParams.get('oferta'), 0) || null : null
  const prefill = useContractPrefill(negotiationId, offerId)

  if (negotiationId === null && offerId === null)
    return (
      <Shell title="Novo contrato" description="Escolha a oferta de locação. Contratos de negociações ganhas são abertos pela própria negociação.">
        <OfferChooser onChoose={(id) => setSearchParams({ oferta: String(id) })} />
      </Shell>
    )
  if (prefill.isPending) return <LoadingBlock rows={8} />
  if (prefill.error || !prefill.data) return <ErrorState error={prefill.error} onRetry={() => void prefill.refetch()} />
  return <ContractForm key={`${negotiationId}-${offerId}`} contract={null} prefill={prefill.data} />
}

function EditContract({ id }: { id: number }) {
  const contract = useContract(id)
  if (contract.isPending) return <LoadingBlock rows={8} />
  if (contract.error || !contract.data) return <ErrorState error={contract.error} onRetry={() => void contract.refetch()} />
  if (contract.data.status !== 'EmElaboracao')
    return (
      <Shell title={`Editar ${contract.data.code}`} back={`/contratos/${id}`}>
        <EmptyState title="Contrato fora da elaboração" description="Somente contratos em elaboração têm as condições alteradas. As partes podem ser ajustadas no detalhe do contrato." />
      </Shell>
    )
  return <ContractForm key={contract.data.version} contract={contract.data} prefill={null} />
}

function Shell({ title, description, back = '/contratos', children }: { title: string; description?: string; back?: string; children: React.ReactNode }) {
  return (
    <div className="animate-in fade-in duration-300">
      <Button variant="ghost" size="sm" className="mb-2 -ml-2" asChild>
        <Link to={back}>
          <ArrowLeft /> Voltar
        </Link>
      </Button>
      <PageHeader title={title} description={description} />
      {children}
    </div>
  )
}

function OfferChooser({ onChoose }: { onChoose: (offerId: number) => void }) {
  const [search, setSearch] = useState('')
  const debounced = useDebouncedValue(search)
  const options = useContractOfferOptions(debounced, true)
  return (
    <Card className="max-w-3xl">
      <CardContent className="space-y-3 pt-6">
        <SearchInput value={search} onChange={setSearch} placeholder="Código, título, bairro ou cidade" label="Buscar oferta de locação" />
        {options.isPending ? (
          <LoadingBlock rows={3} />
        ) : options.error ? (
          <ErrorState error={options.error} onRetry={() => void options.refetch()} />
        ) : !options.data?.length ? (
          <EmptyState title="Nenhuma oferta de locação encontrada" description="Cadastre uma oferta de locação no imóvel antes de abrir o contrato." />
        ) : (
          <ul className="divide-y rounded-md border" aria-label="Ofertas de locação">
            {options.data.map((o) => (
              <li key={o.offerId}>
                <button type="button" onClick={() => onChoose(o.offerId)} className="flex w-full items-center gap-3 px-3 py-2 text-left text-sm hover:bg-muted/60">
                  <span className="min-w-0 flex-1">
                    <span className="block truncate font-medium">
                      {o.propertyCode} · {o.propertyTitle}
                    </span>
                    <span className="block truncate text-xs text-muted-foreground">
                      {formatCurrency(o.price)}
                      {o.status === 'Reservada' ? ' · reservada' : ''}
                      {o.district || o.city ? ` · ${[o.district, o.city].filter(Boolean).join(', ')}` : ''}
                    </span>
                  </span>
                </button>
              </li>
            ))}
          </ul>
        )}
      </CardContent>
    </Card>
  )
}

interface FormState {
  startDate: string
  endDate: string
  initialRent: string
  dueDay: string
  adjustmentIndexId: string
  adjustmentPeriodMonths: string
  lateFeePercent: string
  interestPercentMonthly: string
  adminFeePercent: string
  proRata: boolean
  tenantPaysCondo: boolean
  condoAmount: string
  tenantPaysIptu: boolean
  iptuMonthlyAmount: string
  notes: string
  brokerId: string
}

function initialState(contract: ContractDetail | null, prefill: ContractPrefill | null): FormState {
  if (contract)
    return {
      startDate: contract.startDate,
      endDate: contract.endDate,
      initialRent: decimalToInput(contract.initialRent),
      dueDay: String(contract.dueDay),
      adjustmentIndexId: String(contract.adjustmentIndexId),
      adjustmentPeriodMonths: String(contract.adjustmentPeriodMonths),
      lateFeePercent: decimalToInput(contract.lateFeePercent, 6),
      interestPercentMonthly: decimalToInput(contract.interestPercentMonthly, 6),
      adminFeePercent: decimalToInput(contract.adminFeePercent, 6),
      proRata: contract.proRata,
      tenantPaysCondo: contract.tenantPaysCondo,
      condoAmount: decimalToInput(contract.condoAmount),
      tenantPaysIptu: contract.tenantPaysIptu,
      iptuMonthlyAmount: decimalToInput(contract.iptuMonthlyAmount),
      notes: contract.notes ?? '',
      brokerId: String(contract.brokerId),
    }
  const start = todayCivil()
  return {
    startDate: start,
    endDate: addDaysCivil(addMonthsCivil(start, 30), -1),
    initialRent: decimalToInput(prefill?.suggestedRent ?? prefill?.offerPrice ?? null),
    dueDay: String(Math.min(Number(start.slice(8, 10)), 28)),
    adjustmentIndexId: '',
    adjustmentPeriodMonths: '12',
    lateFeePercent: decimalToInput(prefill?.lateFeePercent ?? null, 6),
    interestPercentMonthly: decimalToInput(prefill?.interestPercentMonthly ?? null, 6),
    adminFeePercent: '10',
    proRata: true,
    tenantPaysCondo: false,
    condoAmount: '',
    tenantPaysIptu: false,
    iptuMonthlyAmount: '',
    notes: '',
    brokerId: prefill?.brokerId ? String(prefill.brokerId) : '',
  }
}

type Errors = Partial<Record<keyof FormState, string>>

function validate(f: FormState): Errors {
  const e: Errors = {}
  const money = (v: string, required: boolean) => {
    const n = parseDecimal(v)
    if (n === null) return required ? 'Obrigatório.' : undefined
    if (Number.isNaN(n) || n <= 0) return 'Informe um valor maior que zero.'
    if (decimalPlaces(n) > 2) return 'Use no máximo 2 casas decimais.'
    return undefined
  }
  const percent = (v: string, required: boolean) => {
    const n = parseDecimal(v)
    if (n === null) return required ? 'Obrigatório.' : undefined
    if (Number.isNaN(n) || n < 0 || n > 100) return 'Informe um percentual entre 0 e 100.'
    if (decimalPlaces(n) > 6) return 'Use no máximo 6 casas decimais.'
    return undefined
  }
  if (!f.startDate) e.startDate = 'Obrigatório.'
  if (!f.endDate) e.endDate = 'Obrigatório.'
  else if (f.startDate && f.endDate <= f.startDate) e.endDate = 'O término deve ser posterior ao início.'
  e.initialRent = money(f.initialRent, true)
  const due = Number(f.dueDay)
  if (!Number.isInteger(due) || due < 1 || due > 28) e.dueDay = 'Entre 1 e 28.'
  if (!f.adjustmentIndexId) e.adjustmentIndexId = 'Escolha o índice.'
  const period = Number(f.adjustmentPeriodMonths)
  if (!Number.isInteger(period) || period < 1 || period > 120) e.adjustmentPeriodMonths = 'Entre 1 e 120 meses.'
  e.lateFeePercent = percent(f.lateFeePercent, false)
  e.interestPercentMonthly = percent(f.interestPercentMonthly, false)
  e.adminFeePercent = percent(f.adminFeePercent, true)
  if (f.tenantPaysCondo) e.condoAmount = money(f.condoAmount, false)
  if (f.tenantPaysIptu) e.iptuMonthlyAmount = money(f.iptuMonthlyAmount, false)
  for (const k of Object.keys(e) as (keyof FormState)[]) if (!e[k]) delete e[k]
  return e
}

function ContractForm({ contract, prefill }: { contract: ContractDetail | null; prefill: ContractPrefill | null }) {
  const navigate = useNavigate()
  const { data: me } = useSession()
  const seesAll = hasPermission(me, 'records.all')
  const propertyId = contract?.propertyId ?? prefill?.propertyId ?? 0
  const property = useProperty(propertyId)
  const indexes = useAdjustmentIndexes()
  const brokers = useBrokers(seesAll)
  const save = useSaveContract()

  const [form, setForm] = useState(() => initialState(contract, prefill))
  const [parties, setParties] = useState<PartyRow[]>(() => partyRowsFrom(contract?.parties ?? prefill?.parties ?? []))
  const [errors, setErrors] = useState<Errors>({})
  const [error, setError] = useState<string | null>(null)

  // Corretor sugerido (imóvel/negociação) fora da lista de ativos não é enviado: o servidor usa o usuário atual.
  const brokerValue = brokers.data && !brokers.data.some((b) => String(b.id) === form.brokerId) ? '' : form.brokerId
  const set = <K extends keyof FormState>(key: K, value: FormState[K]) => setForm((f) => ({ ...f, [key]: value }))
  const indexId = form.adjustmentIndexId || String(indexes.data?.find((i) => i.code === 'IPCA')?.id ?? indexes.data?.[0]?.id ?? '')

  const owners: OwnerOption[] = (property.data?.owners ?? [])
    .filter((o) => o.endDate === null)
    .map((o) => ({ ownerId: o.ownerId, ownerName: o.ownerName, sharePercent: o.sharePercent }))

  const submit = async () => {
    setError(null)
    const state = { ...form, adjustmentIndexId: indexId }
    const found = validate(state)
    setErrors(found)
    if (Object.keys(found).length > 0) return setError('Revise os campos destacados.')
    const partyBody = partiesToBody(parties)
    if ('error' in partyBody) return setError(partyBody.error)
    const body: ContractBody = {
      propertyId,
      offerId: contract ? contract.offerId : (prefill?.offerId ?? null),
      negotiationId: contract ? contract.negotiationId : (prefill?.negotiationId ?? null),
      brokerId: seesAll && brokerValue ? Number(brokerValue) : null,
      startDate: state.startDate,
      endDate: state.endDate,
      initialRent: toOptionalNumber(state.initialRent) ?? 0,
      dueDay: Number(state.dueDay),
      adjustmentIndexId: Number(state.adjustmentIndexId),
      adjustmentPeriodMonths: Number(state.adjustmentPeriodMonths),
      lateFeePercent: toOptionalNumber(state.lateFeePercent),
      interestPercentMonthly: toOptionalNumber(state.interestPercentMonthly),
      adminFeePercent: toOptionalNumber(state.adminFeePercent) ?? 0,
      proRata: state.proRata,
      tenantPaysCondo: state.tenantPaysCondo,
      tenantPaysIptu: state.tenantPaysIptu,
      condoAmount: state.tenantPaysCondo ? toOptionalNumber(state.condoAmount) : null,
      iptuMonthlyAmount: state.tenantPaysIptu ? toOptionalNumber(state.iptuMonthlyAmount) : null,
      notes: toOptionalText(state.notes),
      parties: partyBody.parties,
      version: contract?.version ?? null,
    }
    try {
      const saved = await save.mutateAsync({ id: contract?.id ?? null, body })
      toast.success(contract ? `Contrato ${saved.code} atualizado.` : `Contrato ${saved.code} cadastrado em elaboração.`)
      void navigate(`/contratos/${saved.id}`)
    } catch (e) {
      setErrors((current) => ({ ...current, ...(fieldErrorsOf(e) as Errors) }))
      setError(detailedErrorMessage(e))
    }
  }

  const origin = contract ?? prefill
  const title = contract ? `Editar ${contract.code}` : 'Novo contrato'
  return (
    <Shell
      title={title}
      back={contract ? `/contratos/${contract.id}` : '/contratos'}
      description={origin ? `${origin.propertyCode} · ${origin.propertyTitle}${origin.negotiationCode ? ` · negociação ${origin.negotiationCode}` : ''}` : undefined}
    >
      <form
        className="grid gap-4 lg:grid-cols-[minmax(0,1fr)_minmax(0,1fr)]"
        onSubmit={(e) => {
          e.preventDefault()
          void submit()
        }}
        noValidate
      >
        <div className="space-y-4 lg:col-span-2">
          {prefill?.warnings.map((w) => (
            <Alert key={w}>
              <AlertTriangle />
              <AlertDescription>{w}</AlertDescription>
            </Alert>
          ))}
          {error && (
            <Alert variant="destructive">
              <AlertCircle />
              <AlertDescription>{error}</AlertDescription>
            </Alert>
          )}
        </div>

        <Card>
          <CardHeader>
            <CardTitle className="text-base">Condições</CardTitle>
          </CardHeader>
          <CardContent className="grid gap-4 sm:grid-cols-2">
            <FormField id="c-start" label="Início da vigência" required error={errors.startDate}>
              <Input {...fieldA11y('c-start', errors.startDate, true)} type="date" value={form.startDate} onChange={(e) => set('startDate', e.target.value)} />
            </FormField>
            <FormField id="c-end" label="Término da vigência" required error={errors.endDate}>
              <Input {...fieldA11y('c-end', errors.endDate, true)} type="date" value={form.endDate} onChange={(e) => set('endDate', e.target.value)} />
            </FormField>
            <FormField id="c-rent" label="Aluguel inicial (R$)" required error={errors.initialRent} hint={prefill?.negotiationId && prefill.suggestedRent ? 'Sugerido pela proposta aceita.' : undefined}>
              <Input {...fieldA11y('c-rent', errors.initialRent, true)} inputMode="decimal" value={form.initialRent} onChange={(e) => set('initialRent', e.target.value)} />
            </FormField>
            <FormField id="c-due" label="Dia de vencimento" required error={errors.dueDay} hint="Entre 1 e 28.">
              <Input {...fieldA11y('c-due', errors.dueDay, true)} inputMode="numeric" value={form.dueDay} onChange={(e) => set('dueDay', e.target.value)} />
            </FormField>
            <FormField id="c-index" label="Índice de reajuste" required error={errors.adjustmentIndexId}>
              <Select value={indexId} onValueChange={(v) => set('adjustmentIndexId', v)} disabled={!indexes.data}>
                <SelectTrigger id="c-index" className="w-full">
                  <SelectValue placeholder={indexes.isPending ? 'Carregando…' : 'Escolha'} />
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
            <FormField id="c-period" label="Periodicidade (meses)" required error={errors.adjustmentPeriodMonths}>
              <Input {...fieldA11y('c-period', errors.adjustmentPeriodMonths, true)} inputMode="numeric" value={form.adjustmentPeriodMonths} onChange={(e) => set('adjustmentPeriodMonths', e.target.value)} />
            </FormField>
            <FormField id="c-fee" label="Multa por atraso (%)" error={errors.lateFeePercent} hint="Vazio usa o padrão da empresa.">
              <Input {...fieldA11y('c-fee', errors.lateFeePercent, true)} inputMode="decimal" value={form.lateFeePercent} onChange={(e) => set('lateFeePercent', e.target.value)} />
            </FormField>
            <FormField id="c-interest" label="Juros ao mês (%)" error={errors.interestPercentMonthly} hint="Pró-rata por dia de atraso.">
              <Input {...fieldA11y('c-interest', errors.interestPercentMonthly, true)} inputMode="decimal" value={form.interestPercentMonthly} onChange={(e) => set('interestPercentMonthly', e.target.value)} />
            </FormField>
            <FormField id="c-admin" label="Taxa de administração (%)" required error={errors.adminFeePercent} hint="Descontada do repasse ao proprietário.">
              <Input {...fieldA11y('c-admin', errors.adminFeePercent, true)} inputMode="decimal" value={form.adminFeePercent} onChange={(e) => set('adminFeePercent', e.target.value)} />
            </FormField>
            {seesAll && (
              <FormField id="c-broker" label="Corretor responsável" error={errors.brokerId} hint="Vazio usa o usuário atual.">
                <Select value={brokerValue} onValueChange={(v) => set('brokerId', v)}>
                  <SelectTrigger id="c-broker" className="w-full">
                    <SelectValue placeholder="Usuário atual" />
                  </SelectTrigger>
                  <SelectContent>
                    {(brokers.data ?? []).map((b) => (
                      <SelectItem key={b.id} value={String(b.id)}>
                        {b.name}
                      </SelectItem>
                    ))}
                  </SelectContent>
                </Select>
              </FormField>
            )}
            <label className="flex items-center gap-2 text-sm sm:col-span-2">
              <Checkbox checked={form.proRata} onCheckedChange={(v) => set('proRata', v === true)} />
              Cobrar o primeiro mês proporcional aos dias de vigência (pró-rata)
            </label>
            <div className="space-y-2 sm:col-span-2">
              <label className="flex items-center gap-2 text-sm">
                <Checkbox checked={form.tenantPaysCondo} onCheckedChange={(v) => set('tenantPaysCondo', v === true)} />
                Locatário paga condomínio na cobrança
              </label>
              {form.tenantPaysCondo && (
                <FormField id="c-condo" label="Condomínio mensal (R$)" error={errors.condoAmount}>
                  <Input {...fieldA11y('c-condo', errors.condoAmount, true)} inputMode="decimal" value={form.condoAmount} onChange={(e) => set('condoAmount', e.target.value)} />
                </FormField>
              )}
            </div>
            <div className="space-y-2 sm:col-span-2">
              <label className="flex items-center gap-2 text-sm">
                <Checkbox checked={form.tenantPaysIptu} onCheckedChange={(v) => set('tenantPaysIptu', v === true)} />
                Locatário paga IPTU na cobrança
              </label>
              {form.tenantPaysIptu && (
                <FormField id="c-iptu" label="IPTU mensal (R$)" error={errors.iptuMonthlyAmount}>
                  <Input {...fieldA11y('c-iptu', errors.iptuMonthlyAmount, true)} inputMode="decimal" value={form.iptuMonthlyAmount} onChange={(e) => set('iptuMonthlyAmount', e.target.value)} />
                </FormField>
              )}
            </div>
            <FormField id="c-notes" label="Observações" className="sm:col-span-2">
              <Textarea id="c-notes" rows={3} maxLength={2000} value={form.notes} onChange={(e) => set('notes', e.target.value)} />
            </FormField>
          </CardContent>
        </Card>

        <Card>
          <CardHeader>
            <CardTitle className="text-base">Partes</CardTitle>
          </CardHeader>
          <CardContent>
            {property.isPending ? (
              <LoadingBlock rows={3} />
            ) : property.error ? (
              <ErrorState error={property.error} onRetry={() => void property.refetch()} />
            ) : (
              <PartiesEditor rows={parties} onChange={setParties} owners={owners} />
            )}
          </CardContent>
        </Card>

        <div className="flex justify-end gap-2 lg:col-span-2">
          <Button type="button" variant="outline" asChild>
            <Link to={contract ? `/contratos/${contract.id}` : '/contratos'}>Cancelar</Link>
          </Button>
          <Button type="submit" disabled={save.isPending}>
            {save.isPending ? <Loader2 className="animate-spin" /> : <Save />} {contract ? 'Salvar alterações' : 'Cadastrar contrato'}
          </Button>
        </div>
      </form>
    </Shell>
  )
}
