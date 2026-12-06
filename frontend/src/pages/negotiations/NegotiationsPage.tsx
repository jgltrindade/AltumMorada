import { Handshake, Plus } from 'lucide-react'
import { useEffect, useEffectEvent, useState } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router'
import { DataTable, type Column } from '@/components/data/DataTable'
import { SearchInput } from '@/components/data/SearchInput'
import { EmptyState } from '@/components/feedback/States'
import { PageHeader } from '@/components/page/PageHeader'
import { Button } from '@/components/ui/button'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { hasPermission, useSession } from '@/features/auth/hooks'
import { NegotiationStatusBadge } from '@/features/commercial/components/badges'
import { NegotiationFormDialog } from '@/features/commercial/components/NegotiationFormDialog'
import { useNegotiations } from '@/features/commercial/hooks'
import {
  NEGOTIATION_STATUS_LABEL,
  NEGOTIATION_STATUSES,
  NEGOTIATION_TYPE_LABEL,
  negotiationStatusSchema,
  type NegotiationListItem,
  type NegotiationListParams,
  type NegotiationStatus,
} from '@/features/commercial/schemas'
import { useDebouncedValue } from '@/hooks/use-debounced-value'
import { formatCurrency, formatDateTime } from '@/lib/format'
import { positiveInt } from '@/lib/paging'

const PAGE_SIZE = 20
const ALL = 'all'
const OPEN = 'open'

function useNegotiationParams() {
  const [searchParams, setSearchParams] = useSearchParams()
  const status = negotiationStatusSchema.safeParse(searchParams.get('situacao'))
  const params: NegotiationListParams = {
    search: searchParams.get('q') ?? '',
    status: status.success ? status.data : null,
    openOnly: searchParams.get('situacao') === OPEN,
    page: positiveInt(searchParams.get('page'), 1),
    pageSize: PAGE_SIZE,
  }
  const update = (changes: Partial<{ q: string; situacao: string | null; page: number }>) =>
    setSearchParams(
      (prev) => {
        const next = new URLSearchParams(prev)
        const set = (key: string, value: string | null | undefined) => (value ? next.set(key, value) : next.delete(key))
        if ('q' in changes) set('q', changes.q)
        if ('situacao' in changes) set('situacao', changes.situacao)
        set('page', changes.page && changes.page > 1 ? String(changes.page) : null)
        return next
      },
      { replace: true },
    )
  return { params, update }
}

export function NegotiationsPage() {
  const { data: me } = useSession()
  const canWrite = hasPermission(me, 'negotiations.write')
  const seesAll = hasPermission(me, 'records.all')
  const navigate = useNavigate()
  const { params, update } = useNegotiationParams()
  const [creating, setCreating] = useState(false)

  const [searchText, setSearchText] = useState(params.search)
  const debouncedSearch = useDebouncedValue(searchText)
  const onSearchSettled = useEffectEvent((text: string) => {
    if (text !== params.search) update({ q: text })
  })
  useEffect(() => onSearchSettled(debouncedSearch), [debouncedSearch])

  const negotiations = useNegotiations(params)
  const totalPages = negotiations.data ? Math.max(1, Math.ceil(negotiations.data.totalCount / params.pageSize)) : 1
  const pageOutOfRange = !!negotiations.data && !negotiations.isFetching && params.page > totalPages
  const goToPage = useEffectEvent((page: number) => update({ page }))
  useEffect(() => {
    if (pageOutOfRange) goToPage(totalPages)
  }, [pageOutOfRange, totalPages])

  const hasFilters = params.search !== '' || params.status !== null || params.openOnly
  const clearFilters = () => {
    setSearchText('')
    update({ q: '', situacao: null })
  }

  const columns: Column<NegotiationListItem>[] = [
    {
      id: 'code',
      header: 'Negociação',
      cell: (n) => (
        <div className="min-w-0">
          <Link to={`/negociacoes/${n.id}`} className="font-medium hover:underline">
            {n.code}
          </Link>
          <div className="truncate text-xs text-muted-foreground">
            {NEGOTIATION_TYPE_LABEL[n.type]} · {n.clientName}
          </div>
        </div>
      ),
    },
    {
      id: 'property',
      header: 'Imóvel',
      className: 'hidden md:table-cell',
      cell: (n) => (
        <div className="min-w-0">
          <div className="font-medium">{n.propertyCode}</div>
          <div className="truncate text-xs text-muted-foreground">{n.propertyTitle}</div>
        </div>
      ),
    },
    { id: 'status', header: 'Situação', cell: (n) => <NegotiationStatusBadge status={n.status} /> },
    {
      id: 'amount',
      header: 'Valores',
      className: 'hidden sm:table-cell tabular-nums',
      cell: (n) => (
        <div className="text-sm">
          <div>{n.closedAmount !== null ? formatCurrency(n.closedAmount) : formatCurrency(n.targetAmount ?? n.offerPrice)}</div>
          <div className="text-xs text-muted-foreground">Oferta {formatCurrency(n.offerPrice)}</div>
        </div>
      ),
    },
    { id: 'broker', header: 'Corretor', className: 'hidden lg:table-cell', cell: (n) => n.brokerName },
    { id: 'opened', header: 'Abertura', className: 'hidden lg:table-cell text-muted-foreground', cell: (n) => formatDateTime(n.openedAt) },
  ]

  return (
    <div className="animate-in fade-in duration-300">
      <PageHeader
        title="Negociações"
        description="Propostas, contrapropostas e fechamentos por imóvel."
        actions={
          canWrite && (
            <Button onClick={() => setCreating(true)}>
              <Plus /> Nova negociação
            </Button>
          )
        }
      />
      <div className="mb-4 flex flex-col gap-3 sm:flex-row sm:items-center">
        <SearchInput value={searchText} onChange={setSearchText} placeholder="Código, cliente ou imóvel" label="Buscar negociações" className="sm:max-w-sm sm:flex-1" />
        <Select
          value={params.openOnly ? OPEN : (params.status ?? ALL)}
          onValueChange={(v) => update({ situacao: v === ALL ? null : (v as NegotiationStatus | typeof OPEN) })}
        >
          <SelectTrigger className="w-full sm:w-48" aria-label="Filtrar por situação">
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value={ALL}>Todas as situações</SelectItem>
            <SelectItem value={OPEN}>Em aberto</SelectItem>
            {NEGOTIATION_STATUSES.map((s) => (
              <SelectItem key={s} value={s}>
                {NEGOTIATION_STATUS_LABEL[s]}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
      </div>
      <DataTable
        label="Negociações"
        columns={columns}
        rows={negotiations.data?.items}
        getRowId={(n) => n.id}
        isPending={negotiations.isPending}
        isFetching={negotiations.isFetching}
        error={negotiations.error}
        onRetry={() => void negotiations.refetch()}
        pagination={
          negotiations.data && {
            page: negotiations.data.page,
            pageSize: negotiations.data.pageSize,
            totalCount: negotiations.data.totalCount,
            onPageChange: (page) => update({ page }),
          }
        }
        empty={
          hasFilters ? (
            <EmptyState
              title="Nenhuma negociação encontrada"
              description="Ajuste a busca ou o filtro."
              action={
                <Button variant="outline" size="sm" onClick={clearFilters}>
                  Limpar filtros
                </Button>
              }
            />
          ) : (
            <EmptyState
              title="Nenhuma negociação ainda"
              description="Abra uma negociação a partir de um lead ou diretamente aqui."
              action={
                canWrite && (
                  <Button size="sm" onClick={() => setCreating(true)}>
                    <Handshake /> Nova negociação
                  </Button>
                )
              }
            />
          )
        }
      />
      {creating && (
        <NegotiationFormDialog
          fixedClient={null}
          leadId={null}
          seesAll={seesAll}
          onClose={() => setCreating(false)}
          onCreated={(n) => void navigate(`/negociacoes/${n.id}`)}
        />
      )}
    </div>
  )
}
