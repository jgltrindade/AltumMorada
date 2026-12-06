import { Plus, Wrench } from 'lucide-react'
import { useState } from 'react'
import { Link, useNavigate } from 'react-router'
import { DataTable, type Column } from '@/components/data/DataTable'
import { SearchInput } from '@/components/data/SearchInput'
import { EmptyState } from '@/components/feedback/States'
import { PageHeader } from '@/components/page/PageHeader'
import { Button } from '@/components/ui/button'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { hasPermission, useSession } from '@/features/auth/hooks'
import { MaintenancePriorityBadge, MaintenanceStatusBadge } from '@/features/rentals/components/badges'
import { MaintenanceFormDialog } from '@/features/rentals/components/MaintenanceDialogs'
import { useMaintenanceList } from '@/features/rentals/hooks'
import {
  MAINTENANCE_CHARGE_TO_LABEL,
  MAINTENANCE_PRIORITIES,
  MAINTENANCE_PRIORITY_LABEL,
  MAINTENANCE_STATUS_LABEL,
  MAINTENANCE_STATUSES,
  maintenancePrioritySchema,
  maintenanceStatusSchema,
  type MaintenanceListItem,
  type MaintenanceListParams,
} from '@/features/rentals/schemas'
import { useClampPage, useSearchText, useUrlFilters } from '@/hooks/use-url-filters'
import { formatCurrency, formatDateTime } from '@/lib/format'
import { positiveInt } from '@/lib/paging'

const PAGE_SIZE = 20
const ALL = 'all'
const OPEN = 'abertas'

export function MaintenancePage() {
  const { data: me } = useSession()
  const canWrite = hasPermission(me, 'maintenance.write')
  const navigate = useNavigate()
  const { searchParams, update } = useUrlFilters()
  const situation = searchParams.get('situacao')
  const status = maintenanceStatusSchema.safeParse(situation)
  const priority = maintenancePrioritySchema.safeParse(searchParams.get('prioridade'))
  const params: MaintenanceListParams = {
    search: searchParams.get('q') ?? '',
    status: status.success ? status.data : null,
    priority: priority.success ? priority.data : null,
    contractId: null,
    openOnly: situation === OPEN,
    page: positiveInt(searchParams.get('page'), 1),
    pageSize: PAGE_SIZE,
  }
  const [searchText, setSearchText] = useSearchText(params.search, (q) => update({ q }))
  const [creating, setCreating] = useState(false)
  const list = useMaintenanceList(params)
  useClampPage(list.data?.totalCount, PAGE_SIZE, params.page, list.isFetching, (page) => update({ page }))

  const hasFilters = params.search !== '' || situation !== null || params.priority !== null
  const clearFilters = () => {
    setSearchText('')
    update({ q: null, situacao: null, prioridade: null })
  }

  const columns: Column<MaintenanceListItem>[] = [
    {
      id: 'code',
      header: 'Manutenção',
      cell: (m) => (
        <div className="min-w-0">
          <Link to={`/manutencoes/${m.id}`} className="font-medium hover:underline">
            {m.code} · {m.title}
          </Link>
          <div className="truncate text-xs text-muted-foreground">
            {m.propertyCode}
            {m.contractCode ? ` · ${m.contractCode}` : ''} · {m.requesterName}
          </div>
        </div>
      ),
    },
    { id: 'priority', header: 'Prioridade', className: 'hidden sm:table-cell', cell: (m) => <MaintenancePriorityBadge priority={m.priority} /> },
    { id: 'status', header: 'Situação', cell: (m) => <MaintenanceStatusBadge status={m.status} /> },
    {
      id: 'cost',
      header: 'Custo',
      className: 'hidden md:table-cell tabular-nums text-sm',
      cell: (m) => (
        <div>
          <div>{formatCurrency(m.costAmount)}</div>
          {m.chargeTo && <div className="text-xs text-muted-foreground">{MAINTENANCE_CHARGE_TO_LABEL[m.chargeTo]}</div>}
        </div>
      ),
    },
    { id: 'created', header: 'Abertura', className: 'hidden lg:table-cell text-muted-foreground', cell: (m) => formatDateTime(m.createdAt) },
  ]

  return (
    <div className="animate-in fade-in duration-300">
      <PageHeader
        title="Manutenções"
        description="Solicitações de reparo, aprovação de custo e acompanhamento da execução."
        actions={
          canWrite && (
            <Button onClick={() => setCreating(true)}>
              <Plus /> Nova manutenção
            </Button>
          )
        }
      />
      <div className="mb-4 flex flex-col gap-3 sm:flex-row sm:items-center">
        <SearchInput value={searchText} onChange={setSearchText} placeholder="Código, título, imóvel ou solicitante" label="Buscar manutenções" className="sm:max-w-sm sm:flex-1" />
        <Select value={situation ?? ALL} onValueChange={(v) => update({ situacao: v === ALL ? null : v })}>
          <SelectTrigger className="w-full sm:w-44" aria-label="Filtrar por situação">
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value={ALL}>Todas as situações</SelectItem>
            <SelectItem value={OPEN}>Em aberto</SelectItem>
            {MAINTENANCE_STATUSES.map((s) => (
              <SelectItem key={s} value={s}>
                {MAINTENANCE_STATUS_LABEL[s]}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
        <Select value={params.priority ?? ALL} onValueChange={(v) => update({ prioridade: v === ALL ? null : v })}>
          <SelectTrigger className="w-full sm:w-40" aria-label="Filtrar por prioridade">
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value={ALL}>Todas as prioridades</SelectItem>
            {MAINTENANCE_PRIORITIES.map((p) => (
              <SelectItem key={p} value={p}>
                {MAINTENANCE_PRIORITY_LABEL[p]}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
      </div>
      <DataTable
        label="Manutenções"
        columns={columns}
        rows={list.data?.items}
        getRowId={(m) => m.id}
        isPending={list.isPending}
        isFetching={list.isFetching}
        error={list.error}
        onRetry={() => void list.refetch()}
        pagination={list.data && { page: list.data.page, pageSize: list.data.pageSize, totalCount: list.data.totalCount, onPageChange: (page) => update({ page }) }}
        empty={
          hasFilters ? (
            <EmptyState
              title="Nenhuma manutenção encontrada"
              description="Ajuste a busca ou os filtros."
              action={
                <Button variant="outline" size="sm" onClick={clearFilters}>
                  Limpar filtros
                </Button>
              }
            />
          ) : (
            <EmptyState
              title="Nenhuma manutenção registrada"
              description="Registre solicitações de reparo dos imóveis locados ou administrados."
              action={
                canWrite && (
                  <Button size="sm" onClick={() => setCreating(true)}>
                    <Wrench /> Nova manutenção
                  </Button>
                )
              }
            />
          )
        }
      />
      {creating && <MaintenanceFormDialog maintenance={null} onClose={() => setCreating(false)} onSaved={(m) => void navigate(`/manutencoes/${m.id}`)} />}
    </div>
  )
}
