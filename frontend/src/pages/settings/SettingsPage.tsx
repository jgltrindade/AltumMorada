import { zodResolver } from '@hookform/resolvers/zod'
import { AlertCircle, Building, Loader2, QrCode, Receipt, Save, Upload } from 'lucide-react'
import { useState, type ReactNode } from 'react'
import { useForm, type FieldValues, type Path, type UseFormReturn } from 'react-hook-form'
import { toast } from 'sonner'
import { ErrorState, LoadingBlock } from '@/components/feedback/States'
import { FormField } from '@/components/form/FormField'
import { fieldA11y } from '@/components/form/field-a11y'
import { PageHeader } from '@/components/page/PageHeader'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardFooter, CardHeader, CardTitle } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { useSettings, useUpdateSettings } from '@/features/settings/hooks'
import type { SettingsSection } from '@/features/settings/api'
import {
  companyFormSchema,
  companyToBody,
  MAX_IMAGES_PER_PROPERTY,
  MAX_UPLOAD_MB,
  presenceFormSchema,
  rentalsFormSchema,
  uploadsFormSchema,
  type CompanyForm,
  type PresenceForm,
  type RentalsForm,
  type Settings,
  type UploadsForm,
} from '@/features/settings/schemas'
import { decimalToInput, formatDocument, parseDecimal } from '@/lib/brazil'
import { applyApiErrors } from '@/lib/form-errors'
import { formatDateTime } from '@/lib/format'
import { ApiError } from '@/services/http'

/** Configurações do sistema (settings.manage). Cada seção grava separadamente, com controle de alteração concorrente. */
export function SettingsPage() {
  const settings = useSettings()
  return (
    <div className="animate-in fade-in duration-300">
      <PageHeader title="Configurações" description="Dados da empresa e parâmetros de operação. Toda alteração fica registrada na auditoria." />
      {settings.isPending ? (
        <LoadingBlock rows={8} />
      ) : settings.isError ? (
        <ErrorState error={settings.error} onRetry={() => void settings.refetch()} />
      ) : (
        <div className="grid gap-6 xl:grid-cols-2">
          <CompanyCard key={`c-${settings.data.company.updatedAt ?? ''}`} settings={settings.data} />
          <div className="space-y-6">
            <RentalsCard key={`r-${settings.data.rentals.updatedAt ?? ''}`} settings={settings.data} />
            <UploadsCard key={`u-${settings.data.uploads.updatedAt ?? ''}`} settings={settings.data} />
            <PresenceCard key={`p-${settings.data.presence.updatedAt ?? ''}`} settings={settings.data} />
          </div>
        </div>
      )}
    </div>
  )
}

/** Envio comum: 409 recarrega a seção e avisa; 400 marca os campos. */
function useSectionSubmit<T extends FieldValues>(section: SettingsSection, form: UseFormReturn<T>, fields: readonly Path<T>[], toBody: (v: T) => object) {
  const update = useUpdateSettings(section)
  const settings = useSettings()
  const [formError, setFormError] = useState<string | null>(null)
  const onSubmit = form.handleSubmit(async (values) => {
    setFormError(null)
    try {
      await update.mutateAsync(toBody(values))
      toast.success('Configurações salvas.')
    } catch (error) {
      if (error instanceof ApiError && error.status === 409) {
        toast.error('Esta seção foi alterada por outra pessoa. Os valores atuais foram carregados; revise e salve novamente.')
        void settings.refetch()
        return
      }
      setFormError(applyApiErrors(error, fields, form.setError))
    }
  })
  return { onSubmit, formError }
}

function SectionCard({
  title,
  description,
  icon: Icon,
  updatedAt,
  updatedByName,
  formError,
  submitting,
  onSubmit,
  children,
}: {
  title: string
  description: string
  icon: typeof Building
  updatedAt: string | null
  updatedByName: string | null
  formError: string | null
  submitting: boolean
  onSubmit: () => void
  children: ReactNode
}) {
  return (
    <Card>
      <form
        noValidate
        onSubmit={(e) => {
          e.preventDefault()
          onSubmit()
        }}
        className="flex flex-col gap-6"
      >
        <CardHeader>
          <CardTitle className="flex items-center gap-2 text-base">
            <Icon className="size-4 text-primary" /> {title}
          </CardTitle>
          <CardDescription>{description}</CardDescription>
        </CardHeader>
        <CardContent className="space-y-4">
          {formError && (
            <Alert variant="destructive">
              <AlertCircle />
              <AlertDescription>{formError}</AlertDescription>
            </Alert>
          )}
          {children}
        </CardContent>
        <CardFooter className="flex flex-wrap items-center justify-between gap-3">
          <span className="text-xs text-muted-foreground">
            {updatedAt ? `Alterado em ${formatDateTime(updatedAt)}${updatedByName ? ` por ${updatedByName}` : ''}` : 'Valores padrão do sistema'}
          </span>
          <Button type="submit" disabled={submitting}>
            {submitting ? <Loader2 className="animate-spin" /> : <Save />} Salvar
          </Button>
        </CardFooter>
      </form>
    </Card>
  )
}

const COMPANY_FIELDS = ['name', 'legalName', 'cnpj', 'creci', 'phone', 'email', 'address'] as const

function CompanyCard({ settings }: { settings: Settings }) {
  const c = settings.company
  const form = useForm<CompanyForm>({
    resolver: zodResolver(companyFormSchema),
    defaultValues: {
      name: c.value.name,
      legalName: c.value.legalName ?? '',
      cnpj: c.value.cnpj ? formatDocument(c.value.cnpj) : '',
      creci: c.value.creci ?? '',
      phone: c.value.phone ?? '',
      email: c.value.email ?? '',
      address: c.value.address ?? '',
    },
  })
  const { onSubmit, formError } = useSectionSubmit('company', form, COMPANY_FIELDS, (v) => companyToBody(v, c.updatedAt))
  const errors = form.formState.errors
  const field = (name: (typeof COMPANY_FIELDS)[number], label: string, opts: { required?: boolean; hint?: string; className?: string; type?: string } = {}) => (
    <FormField id={`company-${name}`} label={label} required={opts.required} error={errors[name]?.message} hint={opts.hint} className={opts.className}>
      <Input {...fieldA11y(`company-${name}`, errors[name]?.message, Boolean(opts.hint))} type={opts.type ?? 'text'} {...form.register(name)} />
    </FormField>
  )
  return (
    <SectionCard
      title="Dados da empresa"
      description="Exibidos no sistema e nos cabeçalhos dos demonstrativos impressos."
      icon={Building}
      updatedAt={c.updatedAt}
      updatedByName={c.updatedByName}
      formError={formError}
      submitting={form.formState.isSubmitting}
      onSubmit={() => void onSubmit()}
    >
      <div className="grid gap-4 sm:grid-cols-2">
        {field('name', 'Nome fantasia', { required: true, className: 'sm:col-span-2' })}
        {field('legalName', 'Razão social', { className: 'sm:col-span-2' })}
        {field('cnpj', 'CNPJ')}
        {field('creci', 'CRECI jurídico')}
        {field('phone', 'Telefone', { type: 'tel' })}
        {field('email', 'E-mail', { type: 'email' })}
        {field('address', 'Endereço', { className: 'sm:col-span-2', hint: 'Uma linha, como deve aparecer nos impressos.' })}
      </div>
    </SectionCard>
  )
}

const RENTAL_FIELDS = ['lateFeePercent', 'interestPercentMonthly'] as const

function RentalsCard({ settings }: { settings: Settings }) {
  const r = settings.rentals
  const form = useForm<RentalsForm>({
    resolver: zodResolver(rentalsFormSchema),
    defaultValues: { lateFeePercent: decimalToInput(r.value.lateFeePercent, 6), interestPercentMonthly: decimalToInput(r.value.interestPercentMonthly, 6) },
  })
  const { onSubmit, formError } = useSectionSubmit('rentals', form, RENTAL_FIELDS, (v) => ({
    lateFeePercent: parseDecimal(v.lateFeePercent),
    interestPercentMonthly: parseDecimal(v.interestPercentMonthly),
    expectedUpdatedAt: r.updatedAt,
  }))
  const errors = form.formState.errors
  return (
    <SectionCard
      title="Padrões de locação"
      description="Sugeridos ao criar contratos (cada contrato guarda os próprios valores; alterar aqui não muda contratos existentes)."
      icon={Receipt}
      updatedAt={r.updatedAt}
      updatedByName={r.updatedByName}
      formError={formError}
      submitting={form.formState.isSubmitting}
      onSubmit={() => void onSubmit()}
    >
      <div className="grid gap-4 sm:grid-cols-2">
        <FormField id="rentals-fee" label="Multa por atraso (%)" required error={errors.lateFeePercent?.message}>
          <Input {...fieldA11y('rentals-fee', errors.lateFeePercent?.message)} inputMode="decimal" {...form.register('lateFeePercent')} />
        </FormField>
        <FormField id="rentals-interest" label="Juros de mora (% ao mês)" required error={errors.interestPercentMonthly?.message}>
          <Input {...fieldA11y('rentals-interest', errors.interestPercentMonthly?.message)} inputMode="decimal" {...form.register('interestPercentMonthly')} />
        </FormField>
      </div>
    </SectionCard>
  )
}

const UPLOAD_FIELDS = ['maxImageMb', 'maxDocumentMb', 'maxImagesPerProperty'] as const

function UploadsCard({ settings }: { settings: Settings }) {
  const u = settings.uploads
  const form = useForm<UploadsForm>({
    resolver: zodResolver(uploadsFormSchema),
    defaultValues: {
      maxImageMb: String(u.value.maxImageMb),
      maxDocumentMb: String(u.value.maxDocumentMb),
      maxImagesPerProperty: String(u.value.maxImagesPerProperty),
    },
  })
  const { onSubmit, formError } = useSectionSubmit('uploads', form, UPLOAD_FIELDS, (v) => ({
    maxImageMb: Number(v.maxImageMb),
    maxDocumentMb: Number(v.maxDocumentMb),
    maxImagesPerProperty: Number(v.maxImagesPerProperty),
    expectedUpdatedAt: u.updatedAt,
  }))
  const errors = form.formState.errors
  return (
    <SectionCard
      title="Limites de envio"
      description={`Tamanho máximo por arquivo (até ${MAX_UPLOAD_MB} MB) e quantidade de imagens por imóvel.`}
      icon={Upload}
      updatedAt={u.updatedAt}
      updatedByName={u.updatedByName}
      formError={formError}
      submitting={form.formState.isSubmitting}
      onSubmit={() => void onSubmit()}
    >
      <div className="grid gap-4 sm:grid-cols-3">
        <FormField id="uploads-image" label="Por imagem (MB)" required error={errors.maxImageMb?.message}>
          <Input {...fieldA11y('uploads-image', errors.maxImageMb?.message)} inputMode="numeric" {...form.register('maxImageMb')} />
        </FormField>
        <FormField id="uploads-document" label="Por documento (MB)" required error={errors.maxDocumentMb?.message}>
          <Input {...fieldA11y('uploads-document', errors.maxDocumentMb?.message)} inputMode="numeric" {...form.register('maxDocumentMb')} />
        </FormField>
        <FormField id="uploads-count" label={`Imagens por imóvel (máx. ${MAX_IMAGES_PER_PROPERTY})`} required error={errors.maxImagesPerProperty?.message}>
          <Input {...fieldA11y('uploads-count', errors.maxImagesPerProperty?.message)} inputMode="numeric" {...form.register('maxImagesPerProperty')} />
        </FormField>
      </div>
    </SectionCard>
  )
}

const PRESENCE_FIELDS = ['validityHours', 'qrTtlMinutes', 'publicBaseUrl'] as const

function PresenceCard({ settings }: { settings: Settings }) {
  const p = settings.presence
  const form = useForm<PresenceForm>({
    resolver: zodResolver(presenceFormSchema),
    defaultValues: { validityHours: String(p.value.validityHours), qrTtlMinutes: String(p.value.qrTtlMinutes), publicBaseUrl: p.value.publicBaseUrl ?? '' },
  })
  const { onSubmit, formError } = useSectionSubmit('presence', form, PRESENCE_FIELDS, (v) => ({
    validityHours: Number(v.validityHours),
    qrTtlMinutes: Number(v.qrTtlMinutes),
    publicBaseUrl: v.publicBaseUrl.trim() || null,
    expectedUpdatedAt: p.updatedAt,
  }))
  const errors = form.formState.errors
  return (
    <SectionCard
      title="Roleta de leads"
      description="Validade da presença confirmada pelo corretor e do QR Code exibido na recepção."
      icon={QrCode}
      updatedAt={p.updatedAt}
      updatedByName={p.updatedByName}
      formError={formError}
      submitting={form.formState.isSubmitting}
      onSubmit={() => void onSubmit()}
    >
      <div className="grid gap-4 sm:grid-cols-2">
        <FormField id="presence-hours" label="Presença válida por (horas)" required error={errors.validityHours?.message}>
          <Input {...fieldA11y('presence-hours', errors.validityHours?.message)} inputMode="numeric" {...form.register('validityHours')} />
        </FormField>
        <FormField id="presence-qr" label="QR Code válido por (minutos)" required error={errors.qrTtlMinutes?.message}>
          <Input {...fieldA11y('presence-qr', errors.qrTtlMinutes?.message)} inputMode="numeric" {...form.register('qrTtlMinutes')} />
        </FormField>
        <FormField
          id="presence-url"
          label="Endereço de acesso pela rede"
          error={errors.publicBaseUrl?.message}
          hint="Usado no QR Code lido pelo celular. Vazio = o endereço da tela da recepção."
          className="sm:col-span-2"
        >
          <Input {...fieldA11y('presence-url', errors.publicBaseUrl?.message, true)} inputMode="url" placeholder="https://192.168.0.10" {...form.register('publicBaseUrl')} />
        </FormField>
      </div>
    </SectionCard>
  )
}
