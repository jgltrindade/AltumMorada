import { zodResolver } from '@hookform/resolvers/zod'
import { AlertCircle, Loader2 } from 'lucide-react'
import { useState } from 'react'
import { Controller, useForm } from 'react-hook-form'
import { toast } from 'sonner'
import { fieldA11y } from '@/components/form/field-a11y'
import { FormField } from '@/components/form/FormField'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Textarea } from '@/components/ui/textarea'
import { useBrokers } from '@/features/properties/hooks'
import { errorMessage } from '@/lib/errors'
import { useCreateVisit, useRescheduleVisit } from '../hooks'
import { utcToLocalDateTime, visitFormSchema, visitPeriod, type AvailableOffer, type Visit, type VisitFormValues } from '../schemas'
import { ClientPicker, OfferPicker } from './Pickers'

const DURATIONS = ['30', '45', '60', '90', '120'] as const
const SELF = '__self'

/**
 * Agendar ou reagendar visita (horário de Brasília). Sobreposição do mesmo corretor é recusada pelo servidor;
 * outra visita no mesmo imóvel e horário volta como aviso.
 */
export function VisitFormDialog({
  visit,
  fixedProperty,
  fixedClient,
  negotiationId = null,
  leadId = null,
  seesAll,
  onClose,
}: {
  visit?: Visit
  fixedProperty?: { id: number; label: string } | null
  fixedClient?: { id: number; name: string } | null
  negotiationId?: number | null
  leadId?: number | null
  seesAll: boolean
  onClose: () => void
}) {
  const [offer, setOffer] = useState<AvailableOffer | null>(null)
  const [client, setClient] = useState(fixedClient ?? null)
  const [brokerId, setBrokerId] = useState(visit ? String(visit.brokerId) : '')
  const [error, setError] = useState<string | null>(null)
  const brokers = useBrokers(seesAll)
  const create = useCreateVisit()
  const reschedule = useRescheduleVisit()

  const durationOf = (v: Visit) => String(Math.round((new Date(v.scheduledEnd).getTime() - new Date(v.scheduledStart).getTime()) / 60_000))
  const form = useForm<VisitFormValues>({
    resolver: zodResolver(visitFormSchema),
    defaultValues: visit ? { start: utcToLocalDateTime(visit.scheduledStart), durationMinutes: durationOf(visit), notes: visit.notes ?? '' } : { start: '', durationMinutes: '60', notes: '' },
  })
  const { errors, isSubmitting } = form.formState
  const durationOptions = DURATIONS.includes(form.getValues('durationMinutes') as (typeof DURATIONS)[number])
    ? DURATIONS
    : [...DURATIONS, form.getValues('durationMinutes')]

  const propertyId = visit?.propertyId ?? fixedProperty?.id ?? offer?.propertyId ?? null

  const onSubmit = form.handleSubmit(async (values) => {
    setError(null)
    const period = visitPeriod(values)
    if (!period) return
    if (seesAll && !brokerId) return setError('Escolha o corretor da visita.')
    try {
      let warnings: string[]
      if (visit) {
        const r = await reschedule.mutateAsync({
          id: visit.id,
          brokerId: seesAll ? Number(brokerId) : null,
          ...period,
          notes: values.notes.trim() || null,
          version: visit.version,
        })
        warnings = r.warnings
        toast.success('Visita reagendada.')
      } else {
        if (!propertyId) return setError('Escolha o imóvel.')
        if (!client) return setError('Escolha o cliente.')
        const r = await create.mutateAsync({
          propertyId,
          clientId: client.id,
          brokerId: seesAll ? Number(brokerId) : null,
          negotiationId,
          leadId,
          ...period,
          notes: values.notes.trim() || null,
        })
        warnings = r.warnings
        toast.success('Visita agendada.')
      }
      warnings.forEach((w) => toast.warning(w))
      onClose()
    } catch (e) {
      setError(errorMessage(e))
    }
  })

  return (
    <Dialog open onOpenChange={(o) => !o && !isSubmitting && onClose()}>
      <DialogContent className="max-h-[92svh] overflow-y-auto sm:max-w-xl">
        <DialogHeader>
          <DialogTitle>{visit ? 'Reagendar visita' : 'Agendar visita'}</DialogTitle>
          <DialogDescription>Horários no fuso de Brasília. O corretor não pode ter duas visitas no mesmo horário.</DialogDescription>
        </DialogHeader>
        <form onSubmit={onSubmit} noValidate className="space-y-4">
          {error && (
            <Alert variant="destructive">
              <AlertCircle />
              <AlertDescription>{error}</AlertDescription>
            </Alert>
          )}
          {visit ? (
            <p className="text-sm">
              <strong>{visit.propertyCode}</strong> · {visit.propertyTitle} — {visit.clientName}
            </p>
          ) : (
            <>
              {fixedProperty ? (
                <p className="text-sm">
                  Imóvel: <strong>{fixedProperty.label}</strong>
                </p>
              ) : (
                <fieldset className="space-y-2">
                  <legend className="text-sm font-medium">
                    Imóvel <span className="text-destructive">*</span>
                  </legend>
                  <OfferPicker purpose={null} selected={offer} onSelect={setOffer} />
                </fieldset>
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
            </>
          )}
          <div className="grid gap-4 sm:grid-cols-2">
            <FormField id="visit-start" label="Início" required error={errors.start?.message}>
              <Input type="datetime-local" {...fieldA11y('visit-start', errors.start?.message)} {...form.register('start')} />
            </FormField>
            <FormField id="visit-duration" label="Duração" error={errors.durationMinutes?.message}>
              <Controller
                control={form.control}
                name="durationMinutes"
                render={({ field }) => (
                  <Select value={field.value} onValueChange={field.onChange}>
                    <SelectTrigger className="w-full" id="visit-duration">
                      <SelectValue />
                    </SelectTrigger>
                    <SelectContent>
                      {durationOptions.map((d) => (
                        <SelectItem key={d} value={d}>
                          {Number(d) < 60 ? `${d} min` : `${Number(d) / 60} h`.replace('.', ',')}
                        </SelectItem>
                      ))}
                    </SelectContent>
                  </Select>
                )}
              />
            </FormField>
          </div>
          {seesAll && (
            <FormField id="visit-broker" label="Corretor" required>
              <Select value={brokerId || SELF} onValueChange={(v) => setBrokerId(v === SELF ? '' : v)} disabled={brokers.isPending}>
                <SelectTrigger className="w-full" id="visit-broker">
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
          <FormField id="visit-notes" label="Observações" error={errors.notes?.message}>
            <Textarea rows={2} {...fieldA11y('visit-notes', errors.notes?.message)} {...form.register('notes')} />
          </FormField>
          <DialogFooter>
            <Button type="button" variant="outline" onClick={onClose} disabled={isSubmitting}>
              Cancelar
            </Button>
            <Button type="submit" disabled={isSubmitting}>
              {isSubmitting && <Loader2 className="animate-spin" />}
              {visit ? 'Reagendar' : 'Agendar visita'}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
