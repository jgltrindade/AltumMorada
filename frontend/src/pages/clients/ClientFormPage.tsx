import { DocumentsCard } from '@/features/documents/components/Documents'
import { zodResolver } from '@hookform/resolvers/zod'
import { AlertCircle, AlertTriangle, ArrowLeft, Loader2, Plus, Trash2 } from 'lucide-react'
import { useMemo, useState } from 'react'
import { Controller, useFieldArray, useForm, useWatch, type Control, type FieldErrors, type UseFormRegister } from 'react-hook-form'
import { Link, useNavigate, useParams } from 'react-router'
import { toast } from 'sonner'
import { ErrorState, LoadingBlock } from '@/components/feedback/States'
import { AddressFields } from '@/components/form/AddressFields'
import { fieldA11y } from '@/components/form/field-a11y'
import { FormField } from '@/components/form/FormField'
import { PageHeader } from '@/components/page/PageHeader'
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Checkbox } from '@/components/ui/checkbox'
import { Input } from '@/components/ui/input'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Textarea } from '@/components/ui/textarea'
import { useClient, useClientDuplicates, useCreateClient, useUpdateClient } from '@/features/clients/hooks'
import {
  CLIENT_ADDRESS_TYPE_LABEL,
  CLIENT_ROLES,
  CONTACT_TYPE_LABEL,
  INTEREST_PURPOSE_LABEL,
  clientFormSchema,
  clientFormToRequest,
  clientToForm,
  duplicateProbe,
  emptyClientForm,
  newAddress,
  newContact,
  newInterest,
  type ClientAddressType,
  type ClientDetail,
  type ClientFormValues,
  type ContactType,
  type InterestPurpose,
} from '@/features/clients/schemas'
import { PROPERTY_TYPES, PROPERTY_TYPE_LABEL } from '@/features/shared/real-estate'
import { useDebouncedValue } from '@/hooks/use-debounced-value'
import { PERSON_TYPE_LABEL, type PersonType } from '@/lib/brazil'
import { applyApiErrors } from '@/lib/form-errors'
import { cn } from '@/lib/utils'
import { ApiError } from '@/services/http'

const FIELDS = ['personType', 'name', 'tradeName', 'document', 'birthDate', 'notes'] as const

/** Cadastro e edição de cliente em página própria (formulário extenso, com listas). */
export function ClientFormPage() {
  const { id } = useParams()
  const parsed = id ? Number(id) : null
  const clientId = parsed !== null && Number.isInteger(parsed) && parsed > 0 ? parsed : null
  const detail = useClient(clientId)
  const [conflict, setConflict] = useState<string | null>(null)

  return (
    <div className="animate-in fade-in duration-300">
      <PageHeader
        title={id ? 'Editar cliente' : 'Novo cliente'}
        description="Compradores, locatários, fiadores e investidores."
        actions={
          <Button variant="outline" asChild>
            <Link to="/clientes">
              <ArrowLeft /> Voltar
            </Link>
          </Button>
        }
      />
      {id && clientId === null ? (
        <ErrorState error={new ApiError(404, 'Cliente não encontrado.')} />
      ) : clientId !== null && detail.isPending ? (
        <LoadingBlock rows={8} />
      ) : clientId !== null && detail.isError ? (
        <ErrorState error={detail.error} onRetry={() => void detail.refetch()} />
      ) : (
        <ClientForm
          key={clientId ? `${clientId}-${detail.data?.version ?? 0}` : 'new'}
          clientId={clientId}
          detail={detail.data}
          initialError={conflict}
          onConflict={(message) => {
            setConflict(message)
            void detail.refetch()
          }}
        />
      )}
      {clientId !== null && detail.data && (
        <div className="mt-6">
          <DocumentsCard target="Cliente" targetId={clientId} defaultCategory="Identificacao" description="RG, CPF, comprovantes de renda e residência." />
        </div>
      )}
    </div>
  )
}

function ClientForm({
  clientId,
  detail,
  initialError,
  onConflict,
}: {
  clientId: number | null
  detail: ClientDetail | undefined
  initialError: string | null
  onConflict: (message: string) => void
}) {
  const navigate = useNavigate()
  const form = useForm<ClientFormValues>({
    resolver: zodResolver(clientFormSchema),
    defaultValues: detail ? clientToForm(detail) : emptyClientForm,
  })
  const { errors, isSubmitting } = form.formState
  const [formError, setFormError] = useState<string | null>(initialError)
  const create = useCreateClient()
  const update = useUpdateClient()
  const contacts = useFieldArray({ control: form.control, name: 'contacts' })
  const addresses = useFieldArray({ control: form.control, name: 'addresses' })
  const interests = useFieldArray({ control: form.control, name: 'interests' })

  const [personType, document, watchedContacts] = useWatch({ control: form.control, name: ['personType', 'document', 'contacts'] })
  const isCompany = personType === 'Juridica'

  // Duplicidade verificada enquanto digita (com atraso) e sem bloquear: só o documento é barreira rígida (backend).
  const probe = useMemo(() => duplicateProbe({ personType, document, contacts: watchedContacts }), [personType, document, watchedContacts])
  const debouncedProbe = useDebouncedValue(probe, 600)
  const duplicates = useClientDuplicates({ ...debouncedProbe, excludeId: clientId }, true)

  const onSubmit = form.handleSubmit(async (values) => {
    setFormError(null)
    const body = clientFormToRequest(values)
    try {
      const saved =
        clientId === null
          ? await create.mutateAsync(body)
          : await update.mutateAsync({ id: clientId, body: { ...body, version: detail?.version ?? 0 } })
      toast.success(clientId === null ? `${saved.name} cadastrado.` : `Dados de ${saved.name} atualizados.`)
      void navigate('/clientes')
    } catch (error) {
      if (error instanceof ApiError && error.status === 409) {
        const message = 'Este cliente foi alterado por outra pessoa. Os dados mais recentes foram carregados; revise e salve novamente.'
        setFormError(message)
        onConflict(message)
        return
      }
      setFormError(applyApiErrors(error, FIELDS, form.setError))
      window.scrollTo({ top: 0, behavior: 'smooth' })
    }
  })

  return (
    <form onSubmit={onSubmit} noValidate className="mx-auto max-w-4xl space-y-6">
      {formError && (
        <Alert variant="destructive">
          <AlertCircle />
          <AlertDescription>{formError}</AlertDescription>
        </Alert>
      )}
      {duplicates.data && duplicates.data.length > 0 && (
        <Alert role="status" className="border-warning/50 bg-warning/10">
          <AlertTriangle className="text-warning" />
          <AlertTitle>Possível cadastro duplicado</AlertTitle>
          <AlertDescription>
            <ul className="mt-1 space-y-0.5">
              {duplicates.data.map((d) => (
                <li key={d.id}>
                  <Link to={`/clientes/${d.id}`} className="font-medium underline-offset-2 hover:underline">
                    {d.name}
                  </Link>{' '}
                  <span className="text-muted-foreground">— mesmo {d.matchedBy.join(', ')}</span>
                </li>
              ))}
            </ul>
          </AlertDescription>
        </Alert>
      )}

      <Card>
        <CardHeader>
          <CardTitle>Dados do cliente</CardTitle>
        </CardHeader>
        <CardContent className="space-y-5">
          <div className="grid gap-4 sm:grid-cols-6">
            <FormField id="client-type" label="Tipo" required className="sm:col-span-2">
              <Controller
                control={form.control}
                name="personType"
                render={({ field }) => (
                  <Select value={field.value} onValueChange={(v) => field.onChange(v as PersonType)}>
                    <SelectTrigger className="w-full" id="client-type">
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
            <FormField id="client-name" label={isCompany ? 'Razão social' : 'Nome completo'} required error={errors.name?.message} className="sm:col-span-4">
              <Input autoComplete="off" autoFocus {...fieldA11y('client-name', errors.name?.message)} {...form.register('name')} />
            </FormField>
            <FormField
              id="client-document"
              label={isCompany ? 'CNPJ' : 'CPF'}
              error={errors.document?.message}
              hint="Opcional; se informado, deve ser único."
              className="sm:col-span-2"
            >
              <Input inputMode="numeric" autoComplete="off" {...fieldA11y('client-document', errors.document?.message, true)} {...form.register('document')} />
            </FormField>
            {isCompany ? (
              <FormField id="client-trade" label="Nome fantasia" error={errors.tradeName?.message} className="sm:col-span-4">
                <Input autoComplete="off" {...fieldA11y('client-trade', errors.tradeName?.message)} {...form.register('tradeName')} />
              </FormField>
            ) : (
              <FormField id="client-birth" label="Data de nascimento" error={errors.birthDate?.message} className="sm:col-span-2">
                <Input type="date" {...fieldA11y('client-birth', errors.birthDate?.message)} {...form.register('birthDate')} />
              </FormField>
            )}
          </div>
          <fieldset>
            <legend className="mb-2 text-sm font-medium">Papéis</legend>
            <div className="flex flex-wrap gap-x-6 gap-y-2">
              {CLIENT_ROLES.map((r) => (
                <Controller
                  key={r.key}
                  control={form.control}
                  name={r.key}
                  render={({ field }) => (
                    <label htmlFor={`client-${r.key}`} className="flex cursor-pointer items-center gap-2 text-sm">
                      <Checkbox id={`client-${r.key}`} checked={field.value} onCheckedChange={(v) => field.onChange(v === true)} />
                      {r.label}
                    </label>
                  )}
                />
              ))}
            </div>
          </fieldset>
        </CardContent>
      </Card>

      <Card>
        <CardHeader className="flex flex-row items-start justify-between gap-3">
          <div className="space-y-1">
            <CardTitle>Contatos</CardTitle>
            <CardDescription>Um contato principal por tipo. Telefones e e-mails repetidos geram alerta de duplicidade.</CardDescription>
          </div>
          <Button type="button" variant="outline" size="sm" onClick={() => contacts.append(newContact())} disabled={contacts.fields.length >= 20}>
            <Plus /> Contato
          </Button>
        </CardHeader>
        <CardContent className="space-y-3">
          {contacts.fields.length === 0 && <p className="text-sm text-muted-foreground">Nenhum contato informado.</p>}
          {contacts.fields.map((f, i) => {
            const err = errors.contacts?.[i]
            return (
              <div key={f.id} className="grid items-start gap-3 rounded-lg border p-3 sm:grid-cols-[9rem_1fr_9rem_auto_auto]">
                <FormField id={`contact-${i}-type`} label="Tipo">
                  <Controller
                    control={form.control}
                    name={`contacts.${i}.type`}
                    render={({ field }) => (
                      <Select value={field.value} onValueChange={(v) => field.onChange(v as ContactType)}>
                        <SelectTrigger className="w-full" id={`contact-${i}-type`}>
                          <SelectValue />
                        </SelectTrigger>
                        <SelectContent>
                          {(Object.keys(CONTACT_TYPE_LABEL) as ContactType[]).map((t) => (
                            <SelectItem key={t} value={t}>
                              {CONTACT_TYPE_LABEL[t]}
                            </SelectItem>
                          ))}
                        </SelectContent>
                      </Select>
                    )}
                  />
                </FormField>
                <FormField id={`contact-${i}-value`} label="Contato" required error={err?.value?.message}>
                  <Input autoComplete="off" {...fieldA11y(`contact-${i}-value`, err?.value?.message)} {...form.register(`contacts.${i}.value`)} />
                </FormField>
                <FormField id={`contact-${i}-label`} label="Descrição" error={err?.label?.message}>
                  <Input
                    autoComplete="off"
                    placeholder="Pessoal, trabalho…"
                    {...fieldA11y(`contact-${i}-label`, err?.label?.message)}
                    {...form.register(`contacts.${i}.label`)}
                  />
                </FormField>
                <PrimaryToggle control={form.control} name={`contacts.${i}.isPrimary`} id={`contact-${i}-primary`} />
                <RemoveButton label={`Remover contato ${i + 1}`} onClick={() => contacts.remove(i)} />
              </div>
            )
          })}
        </CardContent>
      </Card>

      <Card>
        <CardHeader className="flex flex-row items-start justify-between gap-3">
          <div className="space-y-1">
            <CardTitle>Endereços</CardTitle>
            <CardDescription>O endereço principal é usado em correspondências.</CardDescription>
          </div>
          <Button type="button" variant="outline" size="sm" onClick={() => addresses.append(newAddress())} disabled={addresses.fields.length >= 5}>
            <Plus /> Endereço
          </Button>
        </CardHeader>
        <CardContent className="space-y-3">
          {addresses.fields.length === 0 && <p className="text-sm text-muted-foreground">Nenhum endereço informado.</p>}
          {addresses.fields.map((f, i) => (
            <div key={f.id} className="space-y-3 rounded-lg border p-3">
              <div className="flex flex-wrap items-end gap-3">
                <FormField id={`address-${i}-type`} label="Tipo" className="w-48">
                  <Controller
                    control={form.control}
                    name={`addresses.${i}.type`}
                    render={({ field }) => (
                      <Select value={field.value} onValueChange={(v) => field.onChange(v as ClientAddressType)}>
                        <SelectTrigger className="w-full" id={`address-${i}-type`}>
                          <SelectValue />
                        </SelectTrigger>
                        <SelectContent>
                          {(Object.keys(CLIENT_ADDRESS_TYPE_LABEL) as ClientAddressType[]).map((t) => (
                            <SelectItem key={t} value={t}>
                              {CLIENT_ADDRESS_TYPE_LABEL[t]}
                            </SelectItem>
                          ))}
                        </SelectContent>
                      </Select>
                    )}
                  />
                </FormField>
                <PrimaryToggle control={form.control} name={`addresses.${i}.isPrimary`} id={`address-${i}-primary`} />
                <div className="ml-auto">
                  <RemoveButton label={`Remover endereço ${i + 1}`} onClick={() => addresses.remove(i)} />
                </div>
              </div>
              <Controller
                control={form.control}
                name={`addresses.${i}.address`}
                render={({ field }) => (
                  <AddressFields idPrefix={`address-${i}`} value={field.value} onChange={field.onChange} errors={errors.addresses?.[i]?.address} />
                )}
              />
            </div>
          ))}
        </CardContent>
      </Card>

      <Card>
        <CardHeader className="flex flex-row items-start justify-between gap-3">
          <div className="space-y-1">
            <CardTitle>Interesses</CardTitle>
            <CardDescription>O que o cliente procura (base para sugerir imóveis).</CardDescription>
          </div>
          <Button type="button" variant="outline" size="sm" onClick={() => interests.append(newInterest())} disabled={interests.fields.length >= 10}>
            <Plus /> Interesse
          </Button>
        </CardHeader>
        <CardContent className="space-y-3">
          {interests.fields.length === 0 && <p className="text-sm text-muted-foreground">Nenhum interesse registrado.</p>}
          {interests.fields.map((f, i) => (
            <InterestEditor key={f.id} index={i} control={form.control} register={form.register} errors={errors} onRemove={() => interests.remove(i)} />
          ))}
        </CardContent>
      </Card>

      <Card>
        <CardContent className="pt-6">
          <FormField id="client-notes" label="Observações" error={errors.notes?.message}>
            <Textarea rows={3} {...fieldA11y('client-notes', errors.notes?.message)} {...form.register('notes')} />
          </FormField>
        </CardContent>
      </Card>

      <div className="flex justify-end gap-2">
        <Button type="button" variant="outline" asChild>
          <Link to="/clientes">Cancelar</Link>
        </Button>
        <Button type="submit" disabled={isSubmitting}>
          {isSubmitting && <Loader2 className="animate-spin" />}
          {clientId === null ? 'Cadastrar cliente' : 'Salvar alterações'}
        </Button>
      </div>
    </form>
  )
}

function InterestEditor({
  index,
  control,
  register,
  errors,
  onRemove,
}: {
  index: number
  control: Control<ClientFormValues>
  register: UseFormRegister<ClientFormValues>
  errors: FieldErrors<ClientFormValues>
  onRemove: () => void
}) {
  const err = errors.interests?.[index]
  const id = (k: string) => `interest-${index}-${k}`
  return (
    <div className="space-y-4 rounded-lg border p-3">
      <div className="flex flex-wrap items-end gap-3">
        <FormField id={id('purpose')} label="Finalidade" className="w-40">
          <Controller
            control={control}
            name={`interests.${index}.purpose`}
            render={({ field }) => (
              <Select value={field.value} onValueChange={(v) => field.onChange(v as InterestPurpose)}>
                <SelectTrigger className="w-full" id={id('purpose')}>
                  <SelectValue />
                </SelectTrigger>
                <SelectContent>
                  {(Object.keys(INTEREST_PURPOSE_LABEL) as InterestPurpose[]).map((p) => (
                    <SelectItem key={p} value={p}>
                      {INTEREST_PURPOSE_LABEL[p]}
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
            )}
          />
        </FormField>
        <Controller
          control={control}
          name={`interests.${index}.isActive`}
          render={({ field }) => (
            <label htmlFor={id('active')} className="flex h-8 cursor-pointer items-center gap-2 text-sm">
              <Checkbox id={id('active')} checked={field.value} onCheckedChange={(v) => field.onChange(v === true)} /> Ativo
            </label>
          )}
        />
        <div className="ml-auto">
          <RemoveButton label={`Remover interesse ${index + 1}`} onClick={onRemove} />
        </div>
      </div>
      <fieldset>
        <legend className="mb-2 text-sm font-medium">Tipos de imóvel</legend>
        <Controller
          control={control}
          name={`interests.${index}.propertyTypes`}
          render={({ field }) => (
            <div className="flex flex-wrap gap-1.5">
              {PROPERTY_TYPES.map((t) => {
                const on = field.value.includes(t)
                return (
                  <button
                    key={t}
                    type="button"
                    aria-pressed={on}
                    onClick={() => field.onChange(on ? field.value.filter((x) => x !== t) : [...field.value, t])}
                    className={cn(
                      'rounded-full border px-2.5 py-0.5 text-xs transition-colors hover:bg-muted',
                      on && 'border-primary/50 bg-primary/10 text-primary hover:bg-primary/15',
                    )}
                  >
                    {PROPERTY_TYPE_LABEL[t]}
                  </button>
                )
              })}
            </div>
          )}
        />
      </fieldset>
      <div className="grid gap-4 sm:grid-cols-4">
        <FormField id={id('cities')} label="Cidades" error={err?.cities?.message} hint="Separe por vírgula." className="sm:col-span-2">
          <Input autoComplete="off" {...fieldA11y(id('cities'), err?.cities?.message, true)} {...register(`interests.${index}.cities`)} />
        </FormField>
        <FormField id={id('districts')} label="Bairros" error={err?.districts?.message} hint="Separe por vírgula." className="sm:col-span-2">
          <Input autoComplete="off" {...fieldA11y(id('districts'), err?.districts?.message, true)} {...register(`interests.${index}.districts`)} />
        </FormField>
        <FormField id={id('min')} label="Preço mínimo (R$)" error={err?.priceMin?.message}>
          <Input inputMode="decimal" autoComplete="off" {...fieldA11y(id('min'), err?.priceMin?.message)} {...register(`interests.${index}.priceMin`)} />
        </FormField>
        <FormField id={id('max')} label="Preço máximo (R$)" error={err?.priceMax?.message}>
          <Input inputMode="decimal" autoComplete="off" {...fieldA11y(id('max'), err?.priceMax?.message)} {...register(`interests.${index}.priceMax`)} />
        </FormField>
        <FormField id={id('bedrooms')} label="Quartos (mín.)" error={err?.bedroomsMin?.message}>
          <Input inputMode="numeric" autoComplete="off" {...fieldA11y(id('bedrooms'), err?.bedroomsMin?.message)} {...register(`interests.${index}.bedroomsMin`)} />
        </FormField>
        <FormField id={id('parking')} label="Vagas (mín.)" error={err?.parkingMin?.message}>
          <Input inputMode="numeric" autoComplete="off" {...fieldA11y(id('parking'), err?.parkingMin?.message)} {...register(`interests.${index}.parkingMin`)} />
        </FormField>
        <FormField id={id('notes')} label="Observações" error={err?.notes?.message} className="sm:col-span-4">
          <Input autoComplete="off" {...fieldA11y(id('notes'), err?.notes?.message)} {...register(`interests.${index}.notes`)} />
        </FormField>
      </div>
    </div>
  )
}

function PrimaryToggle({
  control,
  name,
  id,
}: {
  control: Control<ClientFormValues>
  name: `contacts.${number}.isPrimary` | `addresses.${number}.isPrimary`
  id: string
}) {
  return (
    <Controller
      control={control}
      name={name}
      render={({ field }) => (
        <label htmlFor={id} className="flex h-8 cursor-pointer items-center gap-2 self-end text-sm">
          <Checkbox id={id} checked={field.value} onCheckedChange={(v) => field.onChange(v === true)} /> Principal
        </label>
      )}
    />
  )
}

function RemoveButton({ label, onClick }: { label: string; onClick: () => void }) {
  return (
    <Button
      type="button"
      variant="ghost"
      size="icon-sm"
      className="self-end text-muted-foreground hover:text-destructive"
      aria-label={label}
      onClick={onClick}
    >
      <Trash2 />
    </Button>
  )
}
