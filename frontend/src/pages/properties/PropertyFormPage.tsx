import { zodResolver } from '@hookform/resolvers/zod'
import { AlertCircle, ArrowLeft, Loader2 } from 'lucide-react'
import { useMemo, useState } from 'react'
import { Controller, useForm } from 'react-hook-form'
import { Link, useNavigate, useParams } from 'react-router'
import { toast } from 'sonner'
import { ErrorState, LoadingBlock } from '@/components/feedback/States'
import { AddressFields } from '@/components/form/AddressFields'
import { fieldA11y } from '@/components/form/field-a11y'
import { FormField } from '@/components/form/FormField'
import { PageHeader } from '@/components/page/PageHeader'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Checkbox } from '@/components/ui/checkbox'
import { Input } from '@/components/ui/input'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Textarea } from '@/components/ui/textarea'
import { useCreateProperty, useFeatures, useProperty, useUpdateProperty } from '@/features/properties/hooks'
import {
  emptyPropertyForm,
  propertyFormSchema,
  propertyFormToRequest,
  propertyToForm,
  type FeatureRef,
  type PropertyDetail,
  type PropertyFormValues,
} from '@/features/properties/schemas'
import { FEATURE_CATEGORY_LABEL, PROPERTY_TYPES, PROPERTY_TYPE_LABEL, type FeatureCategory, type PropertyType } from '@/features/shared/real-estate'
import { applyApiErrors } from '@/lib/form-errors'
import { ApiError } from '@/services/http'

const FIELDS = [
  'title', 'description', 'type', 'latitude', 'longitude', 'totalArea', 'privateArea', 'bedrooms', 'suites', 'bathrooms',
  'parkingSpaces', 'floor', 'condoFeeReference', 'iptuAnnualReference', 'notes', 'featureIds',
] as const

export function PropertyFormPage() {
  const { id } = useParams()
  const parsed = id ? Number(id) : null
  const propertyId = parsed !== null && Number.isInteger(parsed) && parsed > 0 ? parsed : null
  const detail = useProperty(propertyId)
  const features = useFeatures()
  const [conflict, setConflict] = useState<string | null>(null)
  const backTo = propertyId ? `/imoveis/${propertyId}` : '/imoveis'

  return (
    <div className="animate-in fade-in duration-300">
      <PageHeader
        title={id ? `Editar imóvel${detail.data ? ` ${detail.data.code}` : ''}` : 'Novo imóvel'}
        description={id ? undefined : 'O código interno é gerado automaticamente. O imóvel começa em captação.'}
        actions={
          <Button variant="outline" asChild>
            <Link to={backTo}>
              <ArrowLeft /> Voltar
            </Link>
          </Button>
        }
      />
      {id && propertyId === null ? (
        <ErrorState error={new ApiError(404, 'Imóvel não encontrado.')} />
      ) : (propertyId !== null && detail.isPending) || features.isPending ? (
        <LoadingBlock rows={8} />
      ) : propertyId !== null && detail.isError ? (
        <ErrorState error={detail.error} onRetry={() => void detail.refetch()} />
      ) : features.isError ? (
        <ErrorState error={features.error} onRetry={() => void features.refetch()} />
      ) : (
        <PropertyForm
          key={propertyId ? `${propertyId}-${detail.data?.version ?? 0}` : 'new'}
          propertyId={propertyId}
          detail={detail.data}
          features={features.data}
          initialError={conflict}
          onConflict={(message) => {
            setConflict(message)
            void detail.refetch()
          }}
        />
      )}
    </div>
  )
}

function PropertyForm({
  propertyId,
  detail,
  features,
  initialError,
  onConflict,
}: {
  propertyId: number | null
  detail: PropertyDetail | undefined
  features: FeatureRef[]
  initialError: string | null
  onConflict: (message: string) => void
}) {
  const navigate = useNavigate()
  const form = useForm<PropertyFormValues>({
    resolver: zodResolver(propertyFormSchema),
    defaultValues: detail ? propertyToForm(detail) : emptyPropertyForm,
  })
  const { errors, isSubmitting } = form.formState
  const [formError, setFormError] = useState<string | null>(initialError)
  const create = useCreateProperty()
  const update = useUpdateProperty()

  // Características inativas já vinculadas continuam aparecendo para não serem removidas sem querer.
  const allFeatures = useMemo(() => {
    const extra = detail?.features.filter((f) => !features.some((x) => x.id === f.id)) ?? []
    return [...features, ...extra]
  }, [features, detail])
  const groups = useMemo(() => {
    const map = new Map<FeatureCategory, FeatureRef[]>()
    for (const f of allFeatures) map.set(f.category, [...(map.get(f.category) ?? []), f])
    return [...map.entries()]
  }, [allFeatures])

  const onSubmit = form.handleSubmit(async (values) => {
    setFormError(null)
    const body = propertyFormToRequest(values)
    try {
      if (propertyId === null) {
        const created = await create.mutateAsync(body)
        toast.success(`Imóvel ${created.code} cadastrado.`)
        void navigate(`/imoveis/${created.id}`)
      } else {
        await update.mutateAsync({ id: propertyId, body: { ...body, version: detail?.version ?? 0 } })
        toast.success('Dados do imóvel atualizados.')
        void navigate(`/imoveis/${propertyId}`)
      }
    } catch (error) {
      if (error instanceof ApiError && error.status === 409) {
        const message = 'Este imóvel foi alterado por outra pessoa. Os dados mais recentes foram carregados; revise e salve novamente.'
        setFormError(message)
        onConflict(message)
        return
      }
      setFormError(applyApiErrors(error, FIELDS, form.setError))
      window.scrollTo({ top: 0, behavior: 'smooth' })
    }
  })

  const numberField = (name: (typeof FIELDS)[number], label: string, opts: { required?: boolean; mode?: 'numeric' | 'decimal'; hint?: string } = {}) => {
    const fieldId = `property-${name}`
    const error = errors[name as keyof typeof errors]?.message as string | undefined
    return (
      <FormField id={fieldId} label={label} required={opts.required} error={error} hint={opts.hint}>
        <Input inputMode={opts.mode ?? 'numeric'} autoComplete="off" {...fieldA11y(fieldId, error, !!opts.hint)} {...form.register(name)} />
      </FormField>
    )
  }

  return (
    <form onSubmit={onSubmit} noValidate className="mx-auto max-w-4xl space-y-6">
      {formError && (
        <Alert variant="destructive">
          <AlertCircle />
          <AlertDescription>{formError}</AlertDescription>
        </Alert>
      )}

      <Card>
        <CardHeader>
          <CardTitle>Identificação</CardTitle>
        </CardHeader>
        <CardContent className="grid gap-4 sm:grid-cols-6">
          <FormField id="property-title" label="Título" required error={errors.title?.message} className="sm:col-span-4">
            <Input autoComplete="off" autoFocus placeholder="Ex.: Apartamento 3 quartos no Centro" {...fieldA11y('property-title', errors.title?.message)} {...form.register('title')} />
          </FormField>
          <FormField id="property-type" label="Tipo" required className="sm:col-span-2">
            <Controller
              control={form.control}
              name="type"
              render={({ field }) => (
                <Select value={field.value} onValueChange={(v) => field.onChange(v as PropertyType)}>
                  <SelectTrigger className="w-full" id="property-type">
                    <SelectValue />
                  </SelectTrigger>
                  <SelectContent>
                    {PROPERTY_TYPES.map((t) => (
                      <SelectItem key={t} value={t}>
                        {PROPERTY_TYPE_LABEL[t]}
                      </SelectItem>
                    ))}
                  </SelectContent>
                </Select>
              )}
            />
          </FormField>
          <FormField id="property-description" label="Descrição" error={errors.description?.message} className="sm:col-span-6">
            <Textarea rows={4} {...fieldA11y('property-description', errors.description?.message)} {...form.register('description')} />
          </FormField>
        </CardContent>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle>Endereço</CardTitle>
        </CardHeader>
        <CardContent className="space-y-4">
          <Controller
            control={form.control}
            name="address"
            render={({ field }) => <AddressFields idPrefix="property-address" value={field.value} onChange={field.onChange} errors={errors.address} required />}
          />
          <div className="grid gap-4 sm:grid-cols-2">
            {numberField('latitude', 'Latitude', { mode: 'decimal', hint: 'Opcional, ex.: -25,428954' })}
            {numberField('longitude', 'Longitude', { mode: 'decimal', hint: 'Opcional, ex.: -49,273251' })}
          </div>
        </CardContent>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle>Características</CardTitle>
          <CardDescription>Áreas em m². Valores de condomínio e IPTU são apenas referência para anúncios.</CardDescription>
        </CardHeader>
        <CardContent className="space-y-5">
          <div className="grid grid-cols-2 gap-4 sm:grid-cols-4">
            {numberField('bedrooms', 'Quartos', { required: true })}
            {numberField('suites', 'Suítes', { required: true })}
            {numberField('bathrooms', 'Banheiros', { required: true })}
            {numberField('parkingSpaces', 'Vagas', { required: true })}
            {numberField('privateArea', 'Área privativa', { mode: 'decimal' })}
            {numberField('totalArea', 'Área total', { mode: 'decimal' })}
            {numberField('floor', 'Andar')}
            <div className="flex flex-col justify-end gap-2 pb-1">
              <Controller
                control={form.control}
                name="isFurnished"
                render={({ field }) => (
                  <label htmlFor="property-furnished" className="flex cursor-pointer items-center gap-2 text-sm">
                    <Checkbox id="property-furnished" checked={field.value} onCheckedChange={(v) => field.onChange(v === true)} /> Mobiliado
                  </label>
                )}
              />
              <Controller
                control={form.control}
                name="acceptsPets"
                render={({ field }) => (
                  <label htmlFor="property-pets" className="flex cursor-pointer items-center gap-2 text-sm">
                    <Checkbox id="property-pets" checked={field.value} onCheckedChange={(v) => field.onChange(v === true)} /> Aceita pets
                  </label>
                )}
              />
            </div>
            {numberField('condoFeeReference', 'Condomínio (R$/mês)', { mode: 'decimal' })}
            {numberField('iptuAnnualReference', 'IPTU (R$/ano)', { mode: 'decimal' })}
          </div>

          <Controller
            control={form.control}
            name="featureIds"
            render={({ field }) => (
              <div className="space-y-4">
                {groups.map(([category, items]) => (
                  <fieldset key={category}>
                    <legend className="mb-2 text-sm font-medium">{FEATURE_CATEGORY_LABEL[category]}</legend>
                    <div className="grid gap-2 sm:grid-cols-3">
                      {items.map((f) => (
                        <label key={f.id} htmlFor={`feature-${f.id}`} className="flex cursor-pointer items-center gap-2 text-sm">
                          <Checkbox
                            id={`feature-${f.id}`}
                            checked={field.value.includes(f.id)}
                            onCheckedChange={(v) => field.onChange(v === true ? [...field.value, f.id] : field.value.filter((x) => x !== f.id))}
                          />
                          {f.name}
                        </label>
                      ))}
                    </div>
                  </fieldset>
                ))}
              </div>
            )}
          />
        </CardContent>
      </Card>

      <Card>
        <CardContent className="pt-6">
          <FormField id="property-notes" label="Observações internas" error={errors.notes?.message} hint="Não aparecem em anúncios.">
            <Textarea rows={3} {...fieldA11y('property-notes', errors.notes?.message, true)} {...form.register('notes')} />
          </FormField>
        </CardContent>
      </Card>

      <div className="flex justify-end gap-2">
        <Button type="button" variant="outline" asChild>
          <Link to={propertyId ? `/imoveis/${propertyId}` : '/imoveis'}>Cancelar</Link>
        </Button>
        <Button type="submit" disabled={isSubmitting}>
          {isSubmitting && <Loader2 className="animate-spin" />}
          {propertyId === null ? 'Cadastrar imóvel' : 'Salvar alterações'}
        </Button>
      </div>
    </form>
  )
}
