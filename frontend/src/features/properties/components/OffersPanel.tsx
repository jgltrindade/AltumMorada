import { zodResolver } from '@hookform/resolvers/zod'
import { AlertCircle, ArrowRightLeft, Loader2, Pencil, Plus } from 'lucide-react'
import { useState } from 'react'
import { Controller, useForm } from 'react-hook-form'
import { toast } from 'sonner'
import { ConfirmDialog } from '@/components/feedback/ConfirmDialog'
import { fieldA11y } from '@/components/form/field-a11y'
import { FormField } from '@/components/form/FormField'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuLabel, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { Input } from '@/components/ui/input'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Textarea } from '@/components/ui/textarea'
import {
  OFFER_PURPOSE_LABEL,
  OFFER_STATUS_LABEL,
  OPEN_OFFER_STATUSES,
  offerTransitions,
  type OfferPurpose,
  type OfferStatus,
} from '@/features/shared/real-estate'
import { formatCurrency, formatDate, formatDateTime } from '@/lib/format'
import { applyApiErrors } from '@/lib/form-errors'
import { ApiError } from '@/services/http'
import { useBrokers, useChangeOfferStatus, useSaveOffer } from '../hooks'
import {
  emptyOfferForm,
  offerFormSchema,
  offerFormToRequest,
  offerToForm,
  type BrokerItem,
  type OfferFormValues,
  type PropertyDetail,
  type PropertyOffer,
} from '../schemas'
import { OfferStatusBadge } from './badges'

const PURPOSES: OfferPurpose[] = ['Venda', 'Locacao']
const FINAL: OfferStatus[] = ['Vendida', 'Alugada', 'Encerrada']
const NONE = '__none'

export function OffersPanel({
  property,
  canWrite,
  seesAll,
  currentUserId,
}: {
  property: PropertyDetail
  canWrite: boolean
  seesAll: boolean
  currentUserId: number
}) {
  const brokers = useBrokers(canWrite)
  const changeStatus = useChangeOfferStatus(property.id)
  const [editing, setEditing] = useState<{ purpose: OfferPurpose; offer: PropertyOffer | null } | null>(null)
  const [pending, setPending] = useState<{ offer: PropertyOffer; status: OfferStatus } | null>(null)

  const open = (purpose: OfferPurpose) => property.offers.find((o) => o.purpose === purpose && OPEN_OFFER_STATUSES.includes(o.status))
  const closed = property.offers.filter((o) => !OPEN_OFFER_STATUSES.includes(o.status))
  // Sem acesso amplo, o corretor só pode indicar a si mesmo como responsável (o backend confere).
  const brokerOptions = (brokers.data ?? []).filter((b) => seesAll || b.id === currentUserId)

  const requestStatus = (offer: PropertyOffer, status: OfferStatus) => {
    if (FINAL.includes(status)) setPending({ offer, status })
    else void runStatus(offer, status)
  }
  const runStatus = async (offer: PropertyOffer, status: OfferStatus) => {
    try {
      await changeStatus.mutateAsync({ offerId: offer.id, status, version: offer.version })
      toast.success(`Oferta de ${OFFER_PURPOSE_LABEL[offer.purpose].toLowerCase()}: ${OFFER_STATUS_LABEL[status].toLowerCase()}.`)
    } catch (e) {
      toast.error(e instanceof ApiError ? e.message : 'Não foi possível alterar a oferta.')
      throw e
    }
  }

  return (
    <div className="space-y-6">
      {property.status !== 'Ativo' && property.status !== 'Inativo' && (
        <p className="rounded-lg border border-dashed px-4 py-3 text-sm text-muted-foreground">
          Ofertas só podem ficar <strong>disponíveis</strong> com o imóvel na situação Ativo.
        </p>
      )}
      <div className="grid gap-4 md:grid-cols-2">
        {PURPOSES.map((purpose) => {
          const offer = open(purpose)
          return (
            <Card key={purpose}>
              <CardHeader className="flex flex-row items-start justify-between gap-2">
                <CardTitle>{OFFER_PURPOSE_LABEL[purpose]}</CardTitle>
                {offer && <OfferStatusBadge status={offer.status} />}
              </CardHeader>
              <CardContent className="space-y-4">
                {offer ? (
                  <>
                    <div>
                      <div className="text-2xl font-semibold tracking-tight">{formatCurrency(offer.price)}</div>
                      {purpose === 'Locacao' && <div className="text-xs text-muted-foreground">por mês</div>}
                    </div>
                    <dl className="grid grid-cols-2 gap-x-4 gap-y-2 text-sm">
                      <dt className="text-muted-foreground">Vigência</dt>
                      <dd>
                        {formatDate(offer.startDate)}
                        {offer.endDate ? ` a ${formatDate(offer.endDate)}` : ' em diante'}
                      </dd>
                      <dt className="text-muted-foreground">Responsável</dt>
                      <dd>{offer.responsibleBrokerName ?? '—'}</dd>
                      {offer.acceptsFinancing !== null && (
                        <>
                          <dt className="text-muted-foreground">Financiamento</dt>
                          <dd>{offer.acceptsFinancing ? 'Aceita' : 'Não aceita'}</dd>
                        </>
                      )}
                      {offer.acceptsExchange !== null && (
                        <>
                          <dt className="text-muted-foreground">Permuta</dt>
                          <dd>{offer.acceptsExchange ? 'Aceita' : 'Não aceita'}</dd>
                        </>
                      )}
                      {offer.publishedAt && (
                        <>
                          <dt className="text-muted-foreground">Publicada em</dt>
                          <dd>{formatDateTime(offer.publishedAt)}</dd>
                        </>
                      )}
                    </dl>
                    {offer.conditions && <p className="rounded-md bg-muted/50 p-3 text-sm whitespace-pre-line">{offer.conditions}</p>}
                    {canWrite && (
                      <div className="flex flex-wrap gap-2">
                        <Button variant="outline" size="sm" onClick={() => setEditing({ purpose, offer })}>
                          <Pencil /> Editar
                        </Button>
                        <DropdownMenu>
                          <DropdownMenuTrigger asChild>
                            <Button variant="outline" size="sm" disabled={changeStatus.isPending}>
                              <ArrowRightLeft /> Alterar situação
                            </Button>
                          </DropdownMenuTrigger>
                          <DropdownMenuContent align="start" className="w-52">
                            <DropdownMenuLabel>Mover para</DropdownMenuLabel>
                            {offerTransitions(offer.status, offer.purpose).map((s) => (
                              <DropdownMenuItem
                                key={s}
                                disabled={s === 'Disponivel' && property.status !== 'Ativo'}
                                variant={s === 'Encerrada' ? 'destructive' : 'default'}
                                onSelect={() => requestStatus(offer, s)}
                              >
                                {OFFER_STATUS_LABEL[s]}
                              </DropdownMenuItem>
                            ))}
                          </DropdownMenuContent>
                        </DropdownMenu>
                      </div>
                    )}
                  </>
                ) : (
                  <div className="flex flex-col items-start gap-3">
                    <p className="text-sm text-muted-foreground">Nenhuma oferta de {OFFER_PURPOSE_LABEL[purpose].toLowerCase()} em aberto.</p>
                    {canWrite && property.status !== 'Inativo' && (
                      <Button size="sm" onClick={() => setEditing({ purpose, offer: null })}>
                        <Plus /> Criar oferta de {OFFER_PURPOSE_LABEL[purpose].toLowerCase()}
                      </Button>
                    )}
                  </div>
                )}
              </CardContent>
            </Card>
          )
        })}
      </div>

      {closed.length > 0 && (
        <section aria-labelledby="offers-history" className="space-y-2">
          <h3 id="offers-history" className="text-sm font-medium">
            Histórico de ofertas
          </h3>
          <ul className="divide-y rounded-lg border text-sm">
            {closed.map((o) => (
              <li key={o.id} className="flex flex-wrap items-center justify-between gap-2 px-3 py-2">
                <span>
                  {OFFER_PURPOSE_LABEL[o.purpose]} · {formatCurrency(o.price)}
                  <span className="text-muted-foreground">
                    {' '}
                    · {formatDate(o.startDate)} a {formatDate(o.endDate)}
                  </span>
                </span>
                <OfferStatusBadge status={o.status} />
              </li>
            ))}
          </ul>
        </section>
      )}

      {editing && (
        <OfferDialog
          propertyId={property.id}
          purpose={editing.purpose}
          offer={editing.offer}
          brokers={brokerOptions}
          defaultBrokerId={seesAll ? null : brokerOptions.some((b) => b.id === currentUserId) ? currentUserId : null}
          onClose={() => setEditing(null)}
        />
      )}

      <ConfirmDialog
        open={pending !== null}
        onOpenChange={(o) => !o && setPending(null)}
        title={pending ? `Marcar oferta como ${OFFER_STATUS_LABEL[pending.status].toLowerCase()}?` : ''}
        description={
          pending?.status === 'Vendida'
            ? 'A oferta será encerrada e a oferta de locação em aberto, se houver, também será encerrada. Esta ação não pode ser desfeita.'
            : 'A oferta será encerrada e não poderá ser reaberta; para voltar a anunciar, crie uma nova oferta.'
        }
        confirmLabel={pending ? OFFER_STATUS_LABEL[pending.status] : ''}
        destructive
        onConfirm={async () => {
          if (pending) await runStatus(pending.offer, pending.status)
        }}
      />
    </div>
  )
}

function OfferDialog({
  propertyId,
  purpose,
  offer,
  brokers,
  defaultBrokerId,
  onClose,
}: {
  propertyId: number
  purpose: OfferPurpose
  offer: PropertyOffer | null
  brokers: BrokerItem[]
  defaultBrokerId: number | null
  onClose: () => void
}) {
  const form = useForm<OfferFormValues>({
    resolver: zodResolver(offerFormSchema),
    defaultValues: offer ? offerToForm(offer) : emptyOfferForm(purpose, defaultBrokerId),
  })
  const { errors, isSubmitting } = form.formState
  const save = useSaveOffer(propertyId)
  const [formError, setFormError] = useState<string | null>(null)
  // Responsável atual que não está na lista (ex.: corretor desativado) continua selecionável.
  const options =
    offer?.responsibleBrokerId && !brokers.some((b) => b.id === offer.responsibleBrokerId)
      ? [...brokers, { id: offer.responsibleBrokerId, name: offer.responsibleBrokerName ?? 'Corretor', creci: null, creciState: null }]
      : brokers

  const onSubmit = form.handleSubmit(async (values) => {
    setFormError(null)
    try {
      await save.mutateAsync({ offerId: offer?.id ?? null, body: offerFormToRequest(values), version: offer?.version })
      toast.success(offer ? 'Oferta atualizada.' : 'Oferta criada como rascunho.')
      onClose()
    } catch (error) {
      if (error instanceof ApiError && error.status === 409) {
        setFormError('A oferta foi alterada por outra pessoa. Feche e abra novamente para ver os dados atuais.')
        return
      }
      setFormError(applyApiErrors(error, ['price', 'conditions', 'startDate', 'endDate', 'responsibleBrokerId'] as const, form.setError))
    }
  })

  const tri = (name: 'acceptsFinancing' | 'acceptsExchange', label: string) => (
    <FormField id={`offer-${name}`} label={label}>
      <Controller
        control={form.control}
        name={name}
        render={({ field }) => (
          <Select value={field.value || NONE} onValueChange={(v) => field.onChange(v === NONE ? '' : v)}>
            <SelectTrigger className="w-full" id={`offer-${name}`}>
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              <SelectItem value={NONE}>Não informado</SelectItem>
              <SelectItem value="sim">Aceita</SelectItem>
              <SelectItem value="nao">Não aceita</SelectItem>
            </SelectContent>
          </Select>
        )}
      />
    </FormField>
  )

  return (
    <Dialog open onOpenChange={(o) => !o && onClose()}>
      <DialogContent className="max-h-[92svh] overflow-y-auto sm:max-w-lg">
        <DialogHeader>
          <DialogTitle>
            {offer ? 'Editar' : 'Nova'} oferta de {OFFER_PURPOSE_LABEL[purpose].toLowerCase()}
          </DialogTitle>
          <DialogDescription>
            {offer ? 'Alterações de preço ficam registradas na auditoria.' : 'A oferta nasce como rascunho; publique-a alterando a situação para Disponível.'}
          </DialogDescription>
        </DialogHeader>
        <form onSubmit={onSubmit} noValidate className="space-y-4">
          {formError && (
            <Alert variant="destructive">
              <AlertCircle />
              <AlertDescription>{formError}</AlertDescription>
            </Alert>
          )}
          <FormField id="offer-price" label={purpose === 'Venda' ? 'Preço de venda (R$)' : 'Aluguel mensal (R$)'} required error={errors.price?.message}>
            <Input inputMode="decimal" autoComplete="off" autoFocus {...fieldA11y('offer-price', errors.price?.message)} {...form.register('price')} />
          </FormField>
          <div className="grid gap-4 sm:grid-cols-2">
            <FormField id="offer-start" label="Início" error={errors.startDate?.message} hint={offer ? undefined : 'Vazio = hoje.'}>
              <Input type="date" {...fieldA11y('offer-start', errors.startDate?.message, !offer)} {...form.register('startDate')} />
            </FormField>
            <FormField id="offer-end" label="Fim" error={errors.endDate?.message}>
              <Input type="date" {...fieldA11y('offer-end', errors.endDate?.message)} {...form.register('endDate')} />
            </FormField>
            {/* Financiamento e permuta só fazem sentido na venda. */}
            {purpose === 'Venda' && tri('acceptsFinancing', 'Financiamento')}
            {purpose === 'Venda' && tri('acceptsExchange', 'Permuta')}
          </div>
          <FormField id="offer-broker" label="Corretor responsável" error={errors.responsibleBrokerId?.message}>
            <Controller
              control={form.control}
              name="responsibleBrokerId"
              render={({ field }) => (
                <Select value={field.value || NONE} onValueChange={(v) => field.onChange(v === NONE ? '' : v)}>
                  <SelectTrigger className="w-full" id="offer-broker">
                    <SelectValue />
                  </SelectTrigger>
                  <SelectContent>
                    <SelectItem value={NONE}>Sem responsável</SelectItem>
                    {options.map((b) => (
                      <SelectItem key={b.id} value={String(b.id)}>
                        {b.name}
                        {b.creci ? ` · CRECI ${b.creci}${b.creciState ? `/${b.creciState}` : ''}` : ''}
                      </SelectItem>
                    ))}
                  </SelectContent>
                </Select>
              )}
            />
          </FormField>
          <FormField id="offer-conditions" label="Condições" error={errors.conditions?.message}>
            <Textarea rows={3} placeholder="Ex.: caução de 3 aluguéis, aceita FGTS…" {...fieldA11y('offer-conditions', errors.conditions?.message)} {...form.register('conditions')} />
          </FormField>
          <DialogFooter>
            <Button type="button" variant="outline" onClick={onClose} disabled={isSubmitting}>
              Cancelar
            </Button>
            <Button type="submit" disabled={isSubmitting}>
              {isSubmitting && <Loader2 className="animate-spin" />}
              {offer ? 'Salvar oferta' : 'Criar oferta'}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
