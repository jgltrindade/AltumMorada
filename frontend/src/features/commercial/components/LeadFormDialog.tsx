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
import { applyApiErrors } from '@/lib/form-errors'
import { ApiError } from '@/services/http'
import { useSaveLead } from '../hooks'
import {
  emptyLeadForm,
  LEAD_INTEREST_LABEL,
  LEAD_SOURCE_LABEL,
  LEAD_SOURCES,
  leadFormSchema,
  leadFormToRequest,
  leadToForm,
  type LeadDetail,
  type LeadFormValues,
} from '../schemas'

const ROULETTE = '__roleta'

/**
 * Cadastro/edição de lead. Na inclusão, quem pode atribuir escolhe o corretor ou deixa para a roleta;
 * corretores ficam responsáveis pelos leads que cadastram (regra do backend).
 */
export function LeadFormDialog({
  lead,
  canAssign,
  onClose,
  onSaved,
}: {
  lead: LeadDetail | null
  canAssign: boolean
  onClose: () => void
  onSaved?: (lead: LeadDetail) => void
}) {
  const form = useForm<LeadFormValues>({ resolver: zodResolver(leadFormSchema), defaultValues: lead ? leadToForm(lead) : emptyLeadForm })
  const { errors, isSubmitting } = form.formState
  const save = useSaveLead()
  const brokers = useBrokers(canAssign && !lead)
  const [formError, setFormError] = useState<string | null>(null)

  const onSubmit = form.handleSubmit(async (values) => {
    setFormError(null)
    try {
      const saved = await save.mutateAsync({ id: lead?.id ?? null, body: leadFormToRequest(values, lead?.propertyId ?? null), version: lead?.version })
      if (lead) toast.success('Lead atualizado.')
      else if (saved.assignedBrokerName)
        toast.success(`Lead cadastrado e atribuído a ${saved.assignedBrokerName}${saved.assignmentMode === 'RoundRobin' ? ' pela roleta' : ''}.`)
      else toast.info('Lead cadastrado. Aguardando distribuição: nenhum corretor com presença confirmada.')
      onSaved?.(saved)
      onClose()
    } catch (error) {
      if (error instanceof ApiError && error.status === 409) {
        setFormError('O lead foi alterado por outra pessoa. Feche e abra novamente para ver os dados atuais.')
        return
      }
      setFormError(applyApiErrors(error, ['name', 'phone', 'email', 'desiredRegion', 'priceMin', 'priceMax', 'notes'] as const, form.setError))
    }
  })

  return (
    <Dialog open onOpenChange={(o) => !o && onClose()}>
      <DialogContent className="max-h-[92svh] overflow-y-auto sm:max-w-xl">
        <DialogHeader>
          <DialogTitle>{lead ? 'Editar lead' : 'Novo lead'}</DialogTitle>
          <DialogDescription>Informe ao menos telefone ou e-mail. Mudanças de etapa e de responsável ficam no histórico.</DialogDescription>
        </DialogHeader>
        <form onSubmit={onSubmit} noValidate className="space-y-4">
          {formError && (
            <Alert variant="destructive">
              <AlertCircle />
              <AlertDescription>{formError}</AlertDescription>
            </Alert>
          )}
          <FormField id="lead-name" label="Nome" required error={errors.name?.message}>
            <Input autoComplete="off" autoFocus {...fieldA11y('lead-name', errors.name?.message)} {...form.register('name')} />
          </FormField>
          <div className="grid gap-4 sm:grid-cols-2">
            <FormField id="lead-phone" label="Telefone" error={errors.phone?.message}>
              <Input inputMode="tel" autoComplete="off" {...fieldA11y('lead-phone', errors.phone?.message)} {...form.register('phone')} />
            </FormField>
            <FormField id="lead-email" label="E-mail" error={errors.email?.message}>
              <Input type="email" autoComplete="off" {...fieldA11y('lead-email', errors.email?.message)} {...form.register('email')} />
            </FormField>
            <FormField id="lead-source" label="Origem">
              <Controller
                control={form.control}
                name="source"
                render={({ field }) => (
                  <Select value={field.value} onValueChange={field.onChange}>
                    <SelectTrigger className="w-full" id="lead-source">
                      <SelectValue />
                    </SelectTrigger>
                    <SelectContent>
                      {LEAD_SOURCES.map((s) => (
                        <SelectItem key={s} value={s}>
                          {LEAD_SOURCE_LABEL[s]}
                        </SelectItem>
                      ))}
                    </SelectContent>
                  </Select>
                )}
              />
            </FormField>
            <FormField id="lead-interest" label="Interesse">
              <Controller
                control={form.control}
                name="interest"
                render={({ field }) => (
                  <Select value={field.value} onValueChange={field.onChange}>
                    <SelectTrigger className="w-full" id="lead-interest">
                      <SelectValue />
                    </SelectTrigger>
                    <SelectContent>
                      <SelectItem value="Compra">{LEAD_INTEREST_LABEL.Compra}</SelectItem>
                      <SelectItem value="Locacao">{LEAD_INTEREST_LABEL.Locacao}</SelectItem>
                    </SelectContent>
                  </Select>
                )}
              />
            </FormField>
            <FormField id="lead-price-min" label="Preço mínimo (R$)" error={errors.priceMin?.message}>
              <Input inputMode="decimal" autoComplete="off" {...fieldA11y('lead-price-min', errors.priceMin?.message)} {...form.register('priceMin')} />
            </FormField>
            <FormField id="lead-price-max" label="Preço máximo (R$)" error={errors.priceMax?.message}>
              <Input inputMode="decimal" autoComplete="off" {...fieldA11y('lead-price-max', errors.priceMax?.message)} {...form.register('priceMax')} />
            </FormField>
          </div>
          <FormField id="lead-region" label="Região de interesse" error={errors.desiredRegion?.message}>
            <Input autoComplete="off" {...fieldA11y('lead-region', errors.desiredRegion?.message)} {...form.register('desiredRegion')} />
          </FormField>
          {!lead && (
            <>
              {canAssign && (
                <FormField id="lead-broker" label="Responsável" hint="Sem corretor escolhido, o lead entra na roleta.">
                  <Controller
                    control={form.control}
                    name="assignedBrokerId"
                    render={({ field }) => (
                      <Select value={field.value || ROULETTE} onValueChange={(v) => field.onChange(v === ROULETTE ? '' : v)} disabled={brokers.isPending}>
                        <SelectTrigger className="w-full" id="lead-broker" aria-describedby="lead-broker-hint">
                          <SelectValue />
                        </SelectTrigger>
                        <SelectContent>
                          <SelectItem value={ROULETTE}>Distribuir pela roleta</SelectItem>
                          {(brokers.data ?? []).map((b) => (
                            <SelectItem key={b.id} value={String(b.id)}>
                              {b.name}
                            </SelectItem>
                          ))}
                        </SelectContent>
                      </Select>
                    )}
                  />
                </FormField>
              )}
              <FormField id="lead-notes" label="Primeira anotação" error={errors.notes?.message} hint="Ex.: mensagem recebida pelo portal.">
                <Textarea rows={3} {...fieldA11y('lead-notes', errors.notes?.message, true)} {...form.register('notes')} />
              </FormField>
            </>
          )}
          <DialogFooter>
            <Button type="button" variant="outline" onClick={onClose} disabled={isSubmitting}>
              Cancelar
            </Button>
            <Button type="submit" disabled={isSubmitting}>
              {isSubmitting && <Loader2 className="animate-spin" />}
              {lead ? 'Salvar' : 'Cadastrar lead'}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
