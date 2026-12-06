import { BedDouble, Building2, Car, ImageOff, Plus, Ruler } from 'lucide-react'
import { useEffect, useEffectEvent, useState } from 'react'
import { Link, useSearchParams } from 'react-router'
import { DataTable, type Column } from '@/components/data/DataTable'
import { SearchInput } from '@/components/data/SearchInput'
import { EmptyState } from '@/components/feedback/States'
import { PageHeader } from '@/components/page/PageHeader'
import { Button } from '@/components/ui/button'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { hasPermission, useSession } from '@/features/auth/hooks'
import { CompositionBadge, PropertyStatusBadge } from '@/features/properties/components/badges'
import { useProperties } from '@/features/properties/hooks'
import { imageUrl, type PropertyListItem, type PropertyListParams } from '@/features/properties/schemas'
import {
  OFFER_PURPOSE_LABEL,
  PROPERTY_STATUSES,
  PROPERTY_STATUS_LABEL,
  PROPERTY_TYPES,
  PROPERTY_TYPE_LABEL,
  type OfferPurpose,
  type PropertyStatus,
  type PropertyType,
} from '@/features/shared/real-estate'
import { useDebouncedValue } from '@/hooks/use-debounced-value'
import { formatCurrency, formatNumber } from '@/lib/format'
import { positiveInt } from '@/lib/paging'

const PAGE_SIZE = 20
const ALL = 'all'

function pick<T extends string>(value: string | null, options: readonly T[]): T | null {
  return options.find((o) => o === value) ?? null
}

function usePropertyListParams() {
  const [searchParams, setSearchParams] = useSearchParams()
  const params: PropertyListParams = {
    search: searchParams.get('q') ?? '',
    status: pick(searchParams.get('situacao'), PROPERTY_STATUSES),
    type: pick(searchParams.get('tipo'), PROPERTY_TYPES),
    purpose: pick(searchParams.get('finalidade'), ['Venda', 'Locacao'] as const),
    page: positiveInt(searchParams.get('page'), 1),
    pageSize: PAGE_SIZE,
  }
  const update = (changes: Partial<{ q: string; status: PropertyStatus | null; type: PropertyType | null; purpose: OfferPurpose | null; page: number }>) =>
    setSearchParams(
      (prev) => {
        const next = new URLSearchParams(prev)
        const set = (key: string, value: string | null | undefined) => (value ? next.set(key, value) : next.delete(key))
        if ('q' in changes) set('q', changes.q)
        if ('status' in changes) set('situacao', changes.status)
        if ('type' in changes) set('tipo', changes.type)
        if ('purpose' in changes) set('finalidade', changes.purpose)
        set('page', changes.page && changes.page > 1 ? String(changes.page) : null)
        return next
      },
      { replace: true },
    )
  return { params, update }
}

export function PropertiesPage() {
  const { data: me } = useSession()
  const canWrite = hasPermission(me, 'properties.write')
  const { params, update } = usePropertyListParams()

  const [searchText, setSearchText] = useState(params.search)
  const debouncedSearch = useDebouncedValue(searchText)
  const onSearchSettled = useEffectEvent((text: string) => {
    if (text !== params.search) update({ q: text })
  })
  useEffect(() => onSearchSettled(debouncedSearch), [debouncedSearch])

  const properties = useProperties(params)

  const totalPages = properties.data ? Math.max(1, Math.ceil(properties.data.totalCount / params.pageSize)) : 1
  const pageOutOfRange = !!properties.data && !properties.isFetching && params.page > totalPages
  const goToPage = useEffectEvent((page: number) => update({ page }))
  useEffect(() => {
    if (pageOutOfRange) goToPage(totalPages)
  }, [pageOutOfRange, totalPages])

  const hasFilters = params.search !== '' || params.status !== null || params.type !== null || params.purpose !== null
  const clearFilters = () => {
    setSearchText('')
    update({ q: '', status: null, type: null, purpose: null })
  }

  const columns: Column<PropertyListItem>[] = [
    {
      id: 'property',
      header: 'Imóvel',
      cell: (p) => (
        <Link to={`/imoveis/${p.id}`} className="group flex min-w-0 items-center gap-3">
          <div className="flex size-14 shrink-0 items-center justify-center overflow-hidden rounded-md border bg-muted">
            {p.mainImageId ? (
              <img src={imageUrl(p.id, p.mainImageId)} alt="" loading="lazy" className="size-full object-cover" />
            ) : (
              <ImageOff className="size-5 text-muted-foreground/60" aria-hidden="true" />
            )}
          </div>
          <div className="min-w-0">
            <div className="font-mono text-xs text-muted-foreground">{p.code}</div>
            <div className="truncate font-medium group-hover:underline">{p.title}</div>
            <div className="truncate text-xs text-muted-foreground">
              {PROPERTY_TYPE_LABEL[p.type]} · {[p.district, p.city && `${p.city}${p.state ? `/${p.state}` : ''}`].filter(Boolean).join(', ') || '—'}
            </div>
          </div>
        </Link>
      ),
    },
    {
      id: 'specs',
      header: 'Características',
      className: 'hidden lg:table-cell',
      cell: (p) => (
        <div className="flex items-center gap-3 text-sm text-muted-foreground">
          <span className="flex items-center gap-1" title="Quartos">
            <BedDouble className="size-3.5" aria-hidden="true" /> {p.bedrooms}
          </span>
          <span className="flex items-center gap-1" title="Vagas">
            <Car className="size-3.5" aria-hidden="true" /> {p.parkingSpaces}
          </span>
          {p.privateArea !== null && (
            <span className="flex items-center gap-1" title="Área privativa">
              <Ruler className="size-3.5" aria-hidden="true" /> {formatNumber(p.privateArea)} m²
            </span>
          )}
        </div>
      ),
    },
    {
      id: 'prices',
      header: 'Ofertas',
      className: 'hidden sm:table-cell',
      cell: (p) =>
        p.salePrice === null && p.rentPrice === null ? (
          <span className="text-muted-foreground">Sem oferta</span>
        ) : (
          <div className="space-y-0.5 text-sm">
            {p.salePrice !== null && (
              <div>
                <span className="text-muted-foreground">Venda</span> {formatCurrency(p.salePrice)}
              </div>
            )}
            {p.rentPrice !== null && (
              <div>
                <span className="text-muted-foreground">Locação</span> {formatCurrency(p.rentPrice)}
              </div>
            )}
          </div>
        ),
    },
    {
      id: 'status',
      header: 'Situação',
      cell: (p) => (
        <div className="flex flex-col items-start gap-1">
          <PropertyStatusBadge status={p.status} />
          {p.composition !== 'Completa' && <CompositionBadge composition={p.composition} className="hidden md:inline-flex" />}
        </div>
      ),
    },
  ]

  return (
    <div className="animate-in fade-in duration-300">
      <PageHeader
        title="Imóveis"
        description="Cadastro de imóveis, proprietários, ofertas e galeria."
        actions={
          canWrite && (
            <Button asChild>
              <Link to="/imoveis/novo">
                <Plus /> Novo imóvel
              </Link>
            </Button>
          )
        }
      />
      <div className="mb-4 flex flex-col gap-3 lg:flex-row lg:items-center">
        <SearchInput
          value={searchText}
          onChange={setSearchText}
          placeholder="Buscar por código, título, rua, bairro ou cidade"
          label="Buscar imóveis"
          className="lg:max-w-sm lg:flex-1"
        />
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-3 lg:flex">
          <Select value={params.status ?? ALL} onValueChange={(v) => update({ status: v === ALL ? null : (v as PropertyStatus) })}>
            <SelectTrigger className="w-full lg:w-40" aria-label="Filtrar por situação">
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              <SelectItem value={ALL}>Todas as situações</SelectItem>
              {PROPERTY_STATUSES.map((s) => (
                <SelectItem key={s} value={s}>
                  {PROPERTY_STATUS_LABEL[s]}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
          <Select value={params.type ?? ALL} onValueChange={(v) => update({ type: v === ALL ? null : (v as PropertyType) })}>
            <SelectTrigger className="w-full lg:w-40" aria-label="Filtrar por tipo">
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              <SelectItem value={ALL}>Todos os tipos</SelectItem>
              {PROPERTY_TYPES.map((t) => (
                <SelectItem key={t} value={t}>
                  {PROPERTY_TYPE_LABEL[t]}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
          <Select value={params.purpose ?? ALL} onValueChange={(v) => update({ purpose: v === ALL ? null : (v as OfferPurpose) })}>
            <SelectTrigger className="w-full lg:w-44" aria-label="Filtrar por oferta em aberto">
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              <SelectItem value={ALL}>Qualquer oferta</SelectItem>
              <SelectItem value="Venda">Com oferta de {OFFER_PURPOSE_LABEL.Venda.toLowerCase()}</SelectItem>
              <SelectItem value="Locacao">Com oferta de {OFFER_PURPOSE_LABEL.Locacao.toLowerCase()}</SelectItem>
            </SelectContent>
          </Select>
        </div>
      </div>
      <DataTable
        label="Imóveis"
        columns={columns}
        rows={properties.data?.items}
        getRowId={(p) => p.id}
        isPending={properties.isPending}
        isFetching={properties.isFetching}
        error={properties.error}
        onRetry={() => void properties.refetch()}
        pagination={
          properties.data && {
            page: properties.data.page,
            pageSize: properties.data.pageSize,
            totalCount: properties.data.totalCount,
            onPageChange: (page) => update({ page }),
          }
        }
        empty={
          hasFilters ? (
            <EmptyState
              title="Nenhum imóvel encontrado"
              description="Ajuste a busca ou os filtros."
              action={
                <Button variant="outline" size="sm" onClick={clearFilters}>
                  Limpar filtros
                </Button>
              }
            />
          ) : (
            <EmptyState
              title="Nenhum imóvel cadastrado"
              description={canWrite ? undefined : 'Aparecem aqui os imóveis atribuídos a você.'}
              action={
                canWrite && (
                  <Button size="sm" asChild>
                    <Link to="/imoveis/novo">
                      <Building2 /> Cadastrar imóvel
                    </Link>
                  </Button>
                )
              }
            />
          )
        }
      />
    </div>
  )
}
