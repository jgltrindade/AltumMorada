import { AlertCircle, Loader2 } from 'lucide-react'
import { useState } from 'react'
import { toast } from 'sonner'
import { FormField } from '@/components/form/FormField'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Textarea } from '@/components/ui/textarea'
import { useBrokers } from '@/features/properties/hooks'
import type { OfferPurpose } from '@/features/shared/real-estate'
import { parseDecimal, toOptionalNumber, toOptionalText } from '@/lib/brazil'
import { errorMessage } from '@/lib/errors'
import { useCreateNegotiation } from '../hooks'
import { NEGOTIATION_TYPE_LABEL, type AvailableOffer, type NegotiationDetail, type NegotiationType } from '../schemas'
import { ClientPicker, OfferPicker } from './Pickers'

const SELF = '__self'

/** Abre negociação: cliente (fixo quando vem do lead), oferta em aberto, tipo coerente com a finalidade. */
export function NegotiationFormDialog({
  fixedClient,
  leadId,
  interest,
  seesAll,
  onClose,
  onCreated,
}: {
  fixedClient: { id: number; name: string } | null
  leadId: number | null
  interest?: 'Compra' | 'Locacao'
  seesAll: boolean
  onClose: () => void
  onCreated: (n: NegotiationDetail) => void
}) {
  const [client, setClient] = useState(fixedClient)
  const [purpose, setPurpose] = useState<OfferPurpose | null>(interest === 'Locacao' ? 'Locacao' : interest === 'Compra' ? 'Venda' : null)
  const [offer, setOffer] = useState<AvailableOffer | null>(null)
  const [type, setType] = useState<NegotiationType>('Compra')
  const [target, setTarget] = useState('')
  const [notes, setNotes] = useState('')
  const [brokerId, setBrokerId] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [targetError, setTargetError] = useState<string | null>(null)
  const brokers = useBrokers(seesAll)
  const create = useCreateNegotiation()

  const types: NegotiationType[] = offer?.purpose === 'Locacao' ? ['Locacao'] : offer ? ['Compra', 'Venda'] : []

  const selectOffer = (o: AvailableOffer) => {
    setOffer(o)
    setType(o.purpose === 'Locacao' ? 'Locacao' : 'Compra')
  }

  const submit = async () => {
    setError(null)
    if (!client) return setError('Escolha o cliente.')
    if (!offer) return setError('Escolha o imóvel/oferta.')
    const parsed = parseDecimal(target)
    if (parsed !== null && (Number.isNaN(parsed) || parsed <= 0)) return setTargetError('Informe um valor maior que zero.')
    if (seesAll && !brokerId) return setError('Escolha o corretor da negociação.')
    try {
      const created = await create.mutateAsync({
        clientId: client.id,
        offerId: offer.offerId,
        type,
        brokerId: seesAll ? Number(brokerId) : null,
        leadId,
        targetAmount: toOptionalNumber(target),
        notes: toOptionalText(notes),
      })
      toast.success(`Negociação ${created.code} aberta.`)
      onCreated(created)
      onClose()
    } catch (e) {
      setError(errorMessage(e))
    }
  }

  return (
    <Dialog open onOpenChange={(o) => !o && !create.isPending && onClose()}>
      <DialogContent className="max-h-[92svh] overflow-y-auto sm:max-w-xl">
        <DialogHeader>
          <DialogTitle>Nova negociação</DialogTitle>
          <DialogDescription>Ofertas disponíveis ou reservadas. O tipo precisa combinar com a finalidade da oferta.</DialogDescription>
        </DialogHeader>
        <div className="space-y-4">
          {error && (
            <Alert variant="destructive">
              <AlertCircle />
              <AlertDescription>{error}</AlertDescription>
            </Alert>
          )}
          {fixedClient ? (
            <p className="text-sm">
              Cliente: <strong>{fixedClient.name}</strong>
            </p>
          ) : (
            <fieldset className="space-y-2">
              <legend className="text-sm font-medium">
                Cliente <span className="text-destructive">*</span>
              </legend>
              <ClientPicker selectedId={client?.id ?? null} onSelect={setClient} />
            </fieldset>
          )}
          <fieldset className="space-y-2">
            <div className="flex items-center justify-between gap-2">
              <legend className="text-sm font-medium">
                Imóvel <span className="text-destructive">*</span>
              </legend>
              <Select value={purpose ?? 'all'} onValueChange={(v) => setPurpose(v === 'all' ? null : (v as OfferPurpose))}>
                <SelectTrigger size="sm" className="w-36" aria-label="Finalidade">
                  <SelectValue />
                </SelectTrigger>
                <SelectContent>
                  <SelectItem value="all">Venda e locação</SelectItem>
                  <SelectItem value="Venda">Venda</SelectItem>
                  <SelectItem value="Locacao">Locação</SelectItem>
                </SelectContent>
              </Select>
            </div>
            <OfferPicker purpose={purpose} selected={offer} onSelect={selectOffer} />
          </fieldset>
          <div className="grid gap-4 sm:grid-cols-2">
            <FormField id="neg-type" label="Tipo">
              <Select value={type} onValueChange={(v) => setType(v as NegotiationType)} disabled={types.length < 2}>
                <SelectTrigger className="w-full" id="neg-type">
                  <SelectValue />
                </SelectTrigger>
                <SelectContent>
                  {(types.length ? types : (['Compra'] as NegotiationType[])).map((t) => (
                    <SelectItem key={t} value={t}>
                      {NEGOTIATION_TYPE_LABEL[t]}
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
            </FormField>
            <FormField id="neg-target" label="Valor pretendido (R$)" error={targetError ?? undefined}>
              <Input
                id="neg-target"
                inputMode="decimal"
                autoComplete="off"
                value={target}
                aria-invalid={targetError ? true : undefined}
                aria-describedby={targetError ? 'neg-target-error' : undefined}
                onChange={(e) => {
                  setTarget(e.target.value)
                  setTargetError(null)
                }}
              />
            </FormField>
          </div>
          {seesAll && (
            <FormField id="neg-broker" label="Corretor" required>
              <Select value={brokerId || SELF} onValueChange={(v) => setBrokerId(v === SELF ? '' : v)} disabled={brokers.isPending}>
                <SelectTrigger className="w-full" id="neg-broker">
                  <SelectValue />
                </SelectTrigger>
                <SelectContent>
                  <SelectItem value={SELF} disabled>
                    Escolha o corretor
                  </SelectItem>
                  {(brokers.data ?? []).map((b) => (
                    <SelectItem key={b.id} value={String(b.id)}>
                      {b.name}
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
            </FormField>
          )}
          <FormField id="neg-notes" label="Observações">
            <Textarea id="neg-notes" rows={3} maxLength={2000} value={notes} onChange={(e) => setNotes(e.target.value)} />
          </FormField>
        </div>
        <DialogFooter>
          <Button variant="outline" onClick={onClose} disabled={create.isPending}>
            Cancelar
          </Button>
          <Button onClick={() => void submit()} disabled={create.isPending}>
            {create.isPending && <Loader2 className="animate-spin" />}
            Abrir negociação
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
