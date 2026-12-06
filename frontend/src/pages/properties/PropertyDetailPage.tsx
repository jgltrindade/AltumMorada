import { ArrowLeft, ArrowRightLeft, BedDouble, Bath, Car, ImageOff, Pencil, Ruler } from 'lucide-react'
import { useState, type ReactNode } from 'react'
import { Link, useParams, useSearchParams } from 'react-router'
import { toast } from 'sonner'
import { ConfirmDialog } from '@/components/feedback/ConfirmDialog'
import { ErrorState, LoadingBlock } from '@/components/feedback/States'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuLabel, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs'
import { DocumentsCard } from '@/features/documents/components/Documents'
import { hasPermission, useSession } from '@/features/auth/hooks'
import { CompositionBadge, PropertyStatusBadge } from '@/features/properties/components/badges'
import { BrokersPanel } from '@/features/properties/components/BrokersPanel'
import { GalleryPanel } from '@/features/properties/components/GalleryPanel'
import { OffersPanel } from '@/features/properties/components/OffersPanel'
import { OwnersPanel } from '@/features/properties/components/OwnersPanel'
import { useChangePropertyStatus, useProperty } from '@/features/properties/hooks'
import { imageUrl, type PropertyDetail } from '@/features/properties/schemas'
import { formatAddress } from '@/features/shared/address'
import {
  FEATURE_CATEGORY_LABEL,
  OPEN_OFFER_STATUSES,
  PROPERTY_STATUS_LABEL,
  PROPERTY_TRANSITIONS,
  PROPERTY_TYPE_LABEL,
  type FeatureCategory,
  type PropertyStatus,
} from '@/features/shared/real-estate'
import { formatCurrency, formatDateTime, formatNumber } from '@/lib/format'
import { ApiError } from '@/services/http'

const TABS = ['dados', 'ofertas', 'proprietarios', 'galeria', 'corretores', 'documentos'] as const
type Tab = (typeof TABS)[number]

const STATUS_HELP: Record<PropertyStatus, string> = {
  EmCaptacao: 'O imóvel volta para captação e poderá ser reativado depois.',
  Ativo: 'Ofertas poderão ser publicadas (Disponível).',
  Indisponivel: 'Ofertas disponíveis serão suspensas até o imóvel voltar a Ativo.',
  Inativo: 'Todas as ofertas em aberto serão encerradas. O histórico é preservado.',
}

export function PropertyDetailPage() {
  const { id } = useParams()
  const parsed = Number(id)
  const propertyId = Number.isInteger(parsed) && parsed > 0 ? parsed : null
  const detail = useProperty(propertyId)

  return (
    <div className="animate-in fade-in duration-300">
      {propertyId === null ? (
        <ErrorState error={new ApiError(404, 'Imóvel não encontrado.')} />
      ) : detail.isPending ? (
        <LoadingBlock rows={8} />
      ) : detail.isError ? (
        <ErrorState error={detail.error} onRetry={() => void detail.refetch()} />
      ) : (
        <PropertyView property={detail.data} />
      )}
    </div>
  )
}

function PropertyView({ property }: { property: PropertyDetail }) {
  const { data: me } = useSession()
  const can = (p: string) => hasPermission(me, p)
  const [searchParams, setSearchParams] = useSearchParams()
  const tab: Tab = TABS.find((t) => t === searchParams.get('aba')) ?? 'dados'
  const setTab = (value: string) =>
    setSearchParams(
      (prev) => {
        const next = new URLSearchParams(prev)
        if (value === 'dados') next.delete('aba')
        else next.set('aba', value)
        return next
      },
      { replace: true },
    )

  const changeStatus = useChangePropertyStatus()
  const [pendingStatus, setPendingStatus] = useState<PropertyStatus | null>(null)
  const canWrite = can('properties.write')
  const main = property.images.find((i) => i.isMain)
  const openOffers = property.offers.filter((o) => OPEN_OFFER_STATUSES.includes(o.status))

  return (
    <>
      <div className="mb-6 flex flex-col gap-4 sm:flex-row sm:items-start sm:justify-between">
        <div className="min-w-0 space-y-1">
          <Link to="/imoveis" className="inline-flex items-center gap-1 text-xs text-muted-foreground hover:underline">
            <ArrowLeft className="size-3" /> Imóveis
          </Link>
          <div className="font-mono text-xs text-muted-foreground">{property.code}</div>
          <h1 className="text-2xl font-semibold tracking-tight">{property.title}</h1>
          <div className="flex flex-wrap items-center gap-2 pt-1">
            <PropertyStatusBadge status={property.status} />
            <CompositionBadge composition={property.composition} />
            <span className="text-sm text-muted-foreground">{PROPERTY_TYPE_LABEL[property.type]}</span>
          </div>
        </div>
        {canWrite && (
          <div className="flex shrink-0 flex-wrap items-center gap-2">
            <DropdownMenu>
              <DropdownMenuTrigger asChild>
                <Button variant="outline" disabled={changeStatus.isPending}>
                  <ArrowRightLeft /> Situação
                </Button>
              </DropdownMenuTrigger>
              <DropdownMenuContent align="end" className="w-52">
                <DropdownMenuLabel>Mover para</DropdownMenuLabel>
                {PROPERTY_TRANSITIONS[property.status].map((s) => (
                  <DropdownMenuItem key={s} variant={s === 'Inativo' ? 'destructive' : 'default'} onSelect={() => setPendingStatus(s)}>
                    {PROPERTY_STATUS_LABEL[s]}
                  </DropdownMenuItem>
                ))}
              </DropdownMenuContent>
            </DropdownMenu>
            {property.status !== 'Inativo' && (
              <Button asChild>
                <Link to={`/imoveis/${property.id}/editar`}>
                  <Pencil /> Editar
                </Link>
              </Button>
            )}
          </div>
        )}
      </div>

      <Tabs value={tab} onValueChange={setTab}>
        <TabsList className="mb-4 h-auto flex-wrap">
          <TabsTrigger value="dados">Dados</TabsTrigger>
          <TabsTrigger value="ofertas">
            Ofertas{openOffers.length > 0 && <Badge className="ml-1 bg-primary/10 text-primary">{openOffers.length}</Badge>}
          </TabsTrigger>
          <TabsTrigger value="proprietarios">Proprietários</TabsTrigger>
          <TabsTrigger value="galeria">
            Galeria{property.images.length > 0 && <Badge className="ml-1 bg-muted text-muted-foreground">{property.images.length}</Badge>}
          </TabsTrigger>
          <TabsTrigger value="corretores">Corretores</TabsTrigger>
          {can('documents.read') && <TabsTrigger value="documentos">Documentos</TabsTrigger>}
        </TabsList>

        <TabsContent value="dados">
          <Overview property={property} mainImageUrl={main ? imageUrl(property.id, main.id) : null} />
        </TabsContent>
        <TabsContent value="ofertas">
          <OffersPanel property={property} canWrite={can('offers.write')} seesAll={can('records.all')} currentUserId={me?.id ?? 0} />
        </TabsContent>
        <TabsContent value="proprietarios">
          <OwnersPanel property={property} canWrite={can('owners.write') && canWrite} canReadOwners={can('owners.read')} />
        </TabsContent>
        <TabsContent value="galeria">
          <GalleryPanel property={property} canWrite={can('properties.images.write')} />
        </TabsContent>
        <TabsContent value="corretores">
          <BrokersPanel property={property} canManage={canWrite && can('records.all')} />
        </TabsContent>
        <TabsContent value="documentos">
          <DocumentsCard target="Imovel" targetId={property.id} description="Matrícula, IPTU, laudos e vistorias do imóvel." />
        </TabsContent>
      </Tabs>

      <ConfirmDialog
        open={pendingStatus !== null}
        onOpenChange={(o) => !o && setPendingStatus(null)}
        title={pendingStatus ? `Alterar situação para ${PROPERTY_STATUS_LABEL[pendingStatus]}?` : ''}
        description={pendingStatus ? STATUS_HELP[pendingStatus] : ''}
        confirmLabel={pendingStatus ? PROPERTY_STATUS_LABEL[pendingStatus] : ''}
        destructive={pendingStatus === 'Inativo'}
        onConfirm={async () => {
          if (!pendingStatus) return
          await changeStatus.mutateAsync({ id: property.id, status: pendingStatus, version: property.version })
          toast.success(`Imóvel ${property.code}: ${PROPERTY_STATUS_LABEL[pendingStatus].toLowerCase()}.`)
        }}
      />
    </>
  )
}

function Fact({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div>
      <dt className="text-xs text-muted-foreground">{label}</dt>
      <dd className="text-sm">{children}</dd>
    </div>
  )
}

function Overview({ property: p, mainImageUrl }: { property: PropertyDetail; mainImageUrl: string | null }) {
  const byCategory = p.features.reduce<Partial<Record<FeatureCategory, string[]>>>((acc, f) => {
    ;(acc[f.category] ??= []).push(f.name)
    return acc
  }, {})

  return (
    <div className="grid gap-4 lg:grid-cols-3">
      <div className="space-y-4 lg:col-span-2">
        <Card>
          <CardHeader>
            <CardTitle>Características</CardTitle>
          </CardHeader>
          <CardContent className="space-y-4">
            <div className="flex flex-wrap gap-4 text-sm">
              <span className="flex items-center gap-1.5">
                <BedDouble className="size-4 text-muted-foreground" aria-hidden="true" /> {p.bedrooms} quarto(s){p.suites > 0 && `, ${p.suites} suíte(s)`}
              </span>
              <span className="flex items-center gap-1.5">
                <Bath className="size-4 text-muted-foreground" aria-hidden="true" /> {p.bathrooms} banheiro(s)
              </span>
              <span className="flex items-center gap-1.5">
                <Car className="size-4 text-muted-foreground" aria-hidden="true" /> {p.parkingSpaces} vaga(s)
              </span>
              {(p.privateArea ?? p.totalArea) !== null && (
                <span className="flex items-center gap-1.5">
                  <Ruler className="size-4 text-muted-foreground" aria-hidden="true" />
                  {p.privateArea !== null && `${formatNumber(p.privateArea)} m² privativos`}
                  {p.privateArea !== null && p.totalArea !== null && ' · '}
                  {p.totalArea !== null && `${formatNumber(p.totalArea)} m² totais`}
                </span>
              )}
            </div>
            <dl className="grid grid-cols-2 gap-4 sm:grid-cols-3">
              <Fact label="Andar">{p.floor ?? '—'}</Fact>
              <Fact label="Mobiliado">{p.isFurnished ? 'Sim' : 'Não'}</Fact>
              <Fact label="Aceita pets">{p.acceptsPets ? 'Sim' : 'Não'}</Fact>
              <Fact label="Condomínio (ref.)">{p.condoFeeReference !== null ? formatCurrency(p.condoFeeReference) : '—'}</Fact>
              <Fact label="IPTU anual (ref.)">{p.iptuAnnualReference !== null ? formatCurrency(p.iptuAnnualReference) : '—'}</Fact>
            </dl>
            {p.features.length > 0 && (
              <div className="space-y-2">
                {(Object.keys(byCategory) as FeatureCategory[]).map((cat) => (
                  <div key={cat} className="flex flex-wrap items-center gap-1.5">
                    <span className="mr-1 text-xs text-muted-foreground">{FEATURE_CATEGORY_LABEL[cat]}:</span>
                    {byCategory[cat]?.map((name) => (
                      <Badge key={name} variant="outline">
                        {name}
                      </Badge>
                    ))}
                  </div>
                ))}
              </div>
            )}
          </CardContent>
        </Card>
        {(p.description || p.notes) && (
          <Card>
            <CardHeader>
              <CardTitle>Descrição</CardTitle>
            </CardHeader>
            <CardContent className="space-y-4 text-sm">
              {p.description && <p className="whitespace-pre-line">{p.description}</p>}
              {p.notes && (
                <div className="rounded-md bg-muted/50 p-3">
                  <div className="mb-1 text-xs font-medium text-muted-foreground">Observações internas</div>
                  <p className="whitespace-pre-line">{p.notes}</p>
                </div>
              )}
            </CardContent>
          </Card>
        )}
      </div>
      <div className="space-y-4">
        <div className="flex aspect-[4/3] items-center justify-center overflow-hidden rounded-xl border bg-muted">
          {mainImageUrl ? (
            <img src={mainImageUrl} alt={`Imagem principal de ${p.title}`} className="size-full object-cover" />
          ) : (
            <ImageOff className="size-8 text-muted-foreground/60" aria-label="Sem imagem" />
          )}
        </div>
        <Card>
          <CardHeader>
            <CardTitle>Endereço</CardTitle>
          </CardHeader>
          <CardContent className="space-y-1 text-sm">
            <p>{formatAddress(p.address) || '—'}</p>
            {p.latitude !== null && p.longitude !== null && (
              <p className="text-xs text-muted-foreground tabular-nums">
                {p.latitude}, {p.longitude}
              </p>
            )}
          </CardContent>
        </Card>
        <p className="text-xs text-muted-foreground">
          Cadastrado em {formatDateTime(p.createdAt)}
          {p.updatedAt && ` · alterado em ${formatDateTime(p.updatedAt)}`}
        </p>
      </div>
    </div>
  )
}
