import { zodResolver } from '@hookform/resolvers/zod'
import { AlertCircle, Landmark, Loader2 } from 'lucide-react'
import { useState } from 'react'
import { Controller, useForm, useWatch } from 'react-hook-form'
import { Link } from 'react-router'
import { ErrorState, LoadingBlock } from '@/components/feedback/States'
import { AddressFields } from '@/components/form/AddressFields'
import { fieldA11y } from '@/components/form/field-a11y'
import { FormField } from '@/components/form/FormField'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Separator } from '@/components/ui/separator'
import { Textarea } from '@/components/ui/textarea'
import { PERSON_TYPE_LABEL, type PersonType } from '@/lib/brazil'
import { formatPercent } from '@/lib/format'
import { applyApiErrors } from '@/lib/form-errors'
import { ApiError } from '@/services/http'
import { useCreateOwner, useOwner, useUpdateOwner } from '../hooks'
import { emptyOwnerForm, ownerFormSchema, ownerFormToRequest, ownerToForm, type OwnerDetail, type OwnerFormValues } from '../schemas'

const FIELDS = ['personType', 'name', 'tradeName', 'document', 'stateRegistration', 'birthDate', 'email', 'phone', 'whatsApp', 'notes'] as const

interface OwnerFormDialogProps {
  open: boolean
  onOpenChange: (open: boolean) => void
  /** null = novo proprietário. */
  ownerId: number | null
  canSeeBank: boolean
  onSaved: (owner: OwnerDetail, created: boolean) => void
}

export function OwnerFormDialog({ open, onOpenChange, ownerId, canSeeBank, onSaved }: OwnerFormDialogProps) {
  const isEdit = ownerId !== null
  const detail = useOwner(open && isEdit ? ownerId : null)
  const [conflict, setConflict] = useState<string | null>(null)
  const handleOpenChange = (next: boolean) => {
    if (!next) setConflict(null)
    onOpenChange(next)
  }

  return (
    <Dialog open={open} onOpenChange={handleOpenChange}>
      <DialogContent className="max-h-[92svh] overflow-y-auto sm:max-w-2xl">
        <DialogHeader>
          <DialogTitle>{isEdit ? 'Editar proprietário' : 'Novo proprietário'}</DialogTitle>
          <DialogDescription>Dados cadastrais, contato{canSeeBank ? ' e dados para repasse' : ''}.</DialogDescription>
        </DialogHeader>
        {isEdit && detail.isPending ? (
          <LoadingBlock rows={5} />
        ) : isEdit && detail.isError ? (
          <ErrorState error={detail.error} onRetry={() => void detail.refetch()} />
        ) : (
          <OwnerForm
            key={isEdit ? `${ownerId}-${detail.data?.version ?? 0}` : 'new'}
            ownerId={ownerId}
            detail={isEdit ? detail.data : undefined}
            canSeeBank={canSeeBank}
            initialError={conflict}
            onCancel={() => handleOpenChange(false)}
            onSaved={onSaved}
            onConflict={(message) => {
              setConflict(message)
              void detail.refetch()
            }}
          />
        )}
      </DialogContent>
    </Dialog>
  )
}

function OwnerForm({
  ownerId,
  detail,
  canSeeBank,
  initialError,
  onCancel,
  onSaved,
  onConflict,
}: {
  ownerId: number | null
  detail: OwnerDetail | undefined
  canSeeBank: boolean
  initialError: string | null
  onCancel: () => void
  onSaved: (owner: OwnerDetail, created: boolean) => void
  onConflict: (message: string) => void
}) {
  const form = useForm<OwnerFormValues>({ resolver: zodResolver(ownerFormSchema), defaultValues: detail ? ownerToForm(detail) : emptyOwnerForm })
  const { errors, isSubmitting } = form.formState
  const [formError, setFormError] = useState<string | null>(initialError)
  const create = useCreateOwner()
  const update = useUpdateOwner()
  const personType = useWatch({ control: form.control, name: 'personType' })
  const isCompany = personType === 'Juridica'

  const onSubmit = form.handleSubmit(async (values) => {
    setFormError(null)
    const body = ownerFormToRequest(values, canSeeBank)
    try {
      if (ownerId === null) onSaved(await create.mutateAsync(body), true)
      else onSaved(await update.mutateAsync({ id: ownerId, body: { ...body, version: detail?.version ?? 0 } }), false)
    } catch (error) {
      if (error instanceof ApiError && error.status === 409) {
        const message = 'Este proprietário foi alterado por outra pessoa. Os dados mais recentes foram carregados; revise e salve novamente.'
        setFormError(message)
        onConflict(message)
        return
      }
      setFormError(applyApiErrors(error, FIELDS, form.setError))
    }
  })

  return (
    <form onSubmit={onSubmit} noValidate className="space-y-5">
      {formError && (
        <Alert variant="destructive">
          <AlertCircle />
          <AlertDescription>{formError}</AlertDescription>
        </Alert>
      )}

      <div className="grid gap-4 sm:grid-cols-6">
        <FormField id="owner-type" label="Tipo" required className="sm:col-span-2">
          <Controller
            control={form.control}
            name="personType"
            render={({ field }) => (
              <Select value={field.value} onValueChange={(v) => field.onChange(v as PersonType)}>
                <SelectTrigger className="w-full" id="owner-type">
                  <SelectValue />
                </SelectTrigger>
                <SelectContent>
                  <SelectItem value="Fisica">{PERSON_TYPE_LABEL.Fisica}</SelectItem>
                  <SelectItem value="Juridica">{PERSON_TYPE_LABEL.Juridica}</SelectItem>
                </SelectContent>
              </Select>
            )}
          />
        </FormField>
        <FormField id="owner-name" label={isCompany ? 'Razão social' : 'Nome completo'} required error={errors.name?.message} className="sm:col-span-4">
          <Input autoComplete="off" autoFocus {...fieldA11y('owner-name', errors.name?.message)} {...form.register('name')} />
        </FormField>
        <FormField id="owner-document" label={isCompany ? 'CNPJ' : 'CPF'} required error={errors.document?.message} className="sm:col-span-2">
          <Input inputMode="numeric" autoComplete="off" {...fieldA11y('owner-document', errors.document?.message)} {...form.register('document')} />
        </FormField>
        {isCompany ? (
          <>
            <FormField id="owner-trade" label="Nome fantasia" error={errors.tradeName?.message} className="sm:col-span-2">
              <Input autoComplete="off" {...fieldA11y('owner-trade', errors.tradeName?.message)} {...form.register('tradeName')} />
            </FormField>
            <FormField id="owner-ie" label="Inscrição estadual" error={errors.stateRegistration?.message} className="sm:col-span-2">
              <Input autoComplete="off" {...fieldA11y('owner-ie', errors.stateRegistration?.message)} {...form.register('stateRegistration')} />
            </FormField>
          </>
        ) : (
          <FormField id="owner-birth" label="Data de nascimento" error={errors.birthDate?.message} className="sm:col-span-2">
            <Input type="date" {...fieldA11y('owner-birth', errors.birthDate?.message)} {...form.register('birthDate')} />
          </FormField>
        )}
        <FormField id="owner-email" label="E-mail" error={errors.email?.message} className="sm:col-span-6">
          <Input type="email" autoComplete="off" {...fieldA11y('owner-email', errors.email?.message)} {...form.register('email')} />
        </FormField>
        <FormField id="owner-phone" label="Telefone" error={errors.phone?.message} className="sm:col-span-3">
          <Input type="tel" autoComplete="off" {...fieldA11y('owner-phone', errors.phone?.message)} {...form.register('phone')} />
        </FormField>
        <FormField id="owner-whatsapp" label="WhatsApp" error={errors.whatsApp?.message} className="sm:col-span-3">
          <Input type="tel" autoComplete="off" {...fieldA11y('owner-whatsapp', errors.whatsApp?.message)} {...form.register('whatsApp')} />
        </FormField>
      </div>

      <fieldset className="space-y-3">
        <legend className="text-sm font-medium">Endereço</legend>
        <Controller
          control={form.control}
          name="address"
          render={({ field }) => <AddressFields idPrefix="owner-address" value={field.value} onChange={field.onChange} errors={errors.address} />}
        />
      </fieldset>

      {canSeeBank && (
        <fieldset className="space-y-3 rounded-lg border bg-muted/30 p-4">
          <legend className="flex items-center gap-2 px-1 text-sm font-medium">
            <Landmark className="size-4" /> Dados para repasse
          </legend>
          <p className="text-xs text-muted-foreground">Visíveis apenas para perfis com permissão de dados bancários. Não aparecem na auditoria.</p>
          <div className="grid gap-4 sm:grid-cols-6">
            <FormField id="owner-bank" label="Banco" error={errors.bankName?.message} className="sm:col-span-3">
              <Input autoComplete="off" {...fieldA11y('owner-bank', errors.bankName?.message)} {...form.register('bankName')} />
            </FormField>
            <FormField id="owner-branch" label="Agência" error={errors.bankBranch?.message} className="sm:col-span-1">
              <Input autoComplete="off" {...fieldA11y('owner-branch', errors.bankBranch?.message)} {...form.register('bankBranch')} />
            </FormField>
            <FormField id="owner-account" label="Conta" error={errors.bankAccount?.message} className="sm:col-span-2">
              <Input autoComplete="off" {...fieldA11y('owner-account', errors.bankAccount?.message)} {...form.register('bankAccount')} />
            </FormField>
            <FormField id="owner-account-type" label="Tipo de conta" error={errors.bankAccountType?.message} className="sm:col-span-2">
              <Input autoComplete="off" placeholder="Corrente, poupança…" {...fieldA11y('owner-account-type', errors.bankAccountType?.message)} {...form.register('bankAccountType')} />
            </FormField>
            <FormField id="owner-pix" label="Chave PIX" error={errors.pixKey?.message} className="sm:col-span-4">
              <Input autoComplete="off" {...fieldA11y('owner-pix', errors.pixKey?.message)} {...form.register('pixKey')} />
            </FormField>
          </div>
        </fieldset>
      )}

      <FormField id="owner-notes" label="Observações" error={errors.notes?.message}>
        <Textarea rows={3} {...fieldA11y('owner-notes', errors.notes?.message)} {...form.register('notes')} />
      </FormField>

      {detail && detail.properties.length > 0 && (
        <>
          <Separator />
          <section aria-labelledby="owner-properties" className="space-y-2">
            <h3 id="owner-properties" className="text-sm font-medium">
              Imóveis vinculados
            </h3>
            <ul className="divide-y rounded-lg border text-sm">
              {detail.properties.map((p) => (
                <li key={p.propertyId} className="flex items-center justify-between gap-3 px-3 py-2">
                  <Link to={`/imoveis/${p.propertyId}`} className="min-w-0 truncate hover:underline">
                    <span className="font-mono text-xs text-muted-foreground">{p.code}</span> {p.title}
                  </Link>
                  <span className="shrink-0 text-muted-foreground">{formatPercent(p.sharePercent)}</span>
                </li>
              ))}
            </ul>
          </section>
        </>
      )}

      <DialogFooter>
        <Button type="button" variant="outline" onClick={onCancel} disabled={isSubmitting}>
          Cancelar
        </Button>
        <Button type="submit" disabled={isSubmitting}>
          {isSubmitting && <Loader2 className="animate-spin" />}
          {ownerId === null ? 'Cadastrar proprietário' : 'Salvar alterações'}
        </Button>
      </DialogFooter>
    </form>
  )
}
