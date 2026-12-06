import { FileSignature, Plus } from 'lucide-react'
import { Link } from 'react-router'
import { DataTable, type Column } from '@/components/data/DataTable'
import { SearchInput } from '@/components/data/SearchInput'
import { EmptyState } from '@/components/feedback/States'
import { PageHeader } from '@/components/page/PageHeader'
import { Button } from '@/components/ui/button'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { hasPermission, useSession } from '@/features/auth/hooks'
import { ContractStatusBadge } from '@/features/rentals/components/badges'
import { useContracts } from '@/features/rentals/hooks'
import { CONTRACT_STATUS_LABEL, CONTRACT_STATUSES, contractStatusSchema, type ContractListItem, type ContractListParams } from '@/features/rentals/schemas'
import { useClampPage, useSearchText, useUrlFilters } from '@/hooks/use-url-filters'
import { formatCurrency, formatDate } from '@/lib/format'
import { positiveInt } from '@/lib/paging'

const PAGE_SIZE = 20
const ALL = 'all'

export function ContractsPage() {
  const { data: me } = useSession()
  const canWrite = hasPermission(me, 'rentals.contracts.write')
  const { searchParams, update } = useUrlFilters()
  const status = contractStatusSchema.safeParse(searchParams.get('situacao'))
  const params: ContractListParams = {
    search: searchParams.get('q') ?? '',
    status: status.success ? status.data : null,
    page: positiveInt(searchParams.get('page'), 1),
    pageSize: PAGE_SIZE,
  }
  const [searchText, setSearchText] = useSearchText(params.search, (q) => update({ q }))
  const contracts = useContracts(params)
  useClampPage(contracts.data?.totalCount, PAGE_SIZE, params.page, contracts.isFetching, (page) => update({ page }))

  const hasFilters = params.search !== '' || params.status !== null
  const clearFilters = () => {
    setSearchText('')
    update({ q: null, situacao: null })
  }

  const columns: Column<ContractListItem>[] = [
    {
      id: 'code',
      header: 'Contrato',
      cell: (c) => (
        <div className="min-w-0">
          <Link to={`/contratos/${c.id}`} className="font-medium hover:underline">
            {c.code}
          </Link>
          <div className="truncate text-xs text-muted-foreground">{c.tenantName ?? 'Locatário a definir'}</div>
        </div>
      ),
    },
    {
      id: 'property',
      header: 'Imóvel',
      className: 'hidden md:table-cell',
      cell: (c) => (
        <div className="min-w-0">
          <div className="font-medium">{c.propertyCode}</div>
          <div className="truncate text-xs text-muted-foreground">{c.propertyTitle}</div>
        </div>
      ),
    },
    { id: 'status', header: 'Situação', cell: (c) => <ContractStatusBadge status={c.status} /> },
    {
      id: 'rent',
      header: 'Aluguel',
      className: 'hidden sm:table-cell tabular-nums',
      cell: (c) => (
        <div className="text-sm">
          <div>{formatCurrency(c.currentRent)}</div>
          <div className="text-xs text-muted-foreground">Vence dia {c.dueDay}</div>
        </div>
      ),
    },
    {
      id: 'period',
      header: 'Vigência',
      className: 'hidden lg:table-cell text-sm',
      cell: (c) => (
        <div>
          <div>
            {formatDate(c.startDate)} a {formatDate(c.terminatedAt ?? c.endDate)}
          </div>
          <div className="text-xs text-muted-foreground">Reajuste {formatDate(c.nextAdjustmentDate)}</div>
        </div>
      ),
    },
    { id: 'broker', header: 'Corretor', className: 'hidden xl:table-cell', cell: (c) => c.brokerName },
  ]

  return (
    <div className="animate-in fade-in duration-300">
      <PageHeader
        title="Contratos de locação"
        description="Partes, garantias, vigência e situação dos contratos."
        actions={
          canWrite && (
            <Button asChild>
              <Link to="/contratos/novo">
                <Plus /> Novo contrato
              </Link>
            </Button>
          )
        }
      />
      <div className="mb-4 flex flex-col gap-3 sm:flex-row sm:items-center">
        <SearchInput value={searchText} onChange={setSearchText} placeholder="Contrato, imóvel ou parte" label="Buscar contratos" className="sm:max-w-sm sm:flex-1" />
        <Select value={params.status ?? ALL} onValueChange={(v) => update({ situacao: v === ALL ? null : v })}>
          <SelectTrigger className="w-full sm:w-56" aria-label="Filtrar por situação">
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value={ALL}>Todas as situações</SelectItem>
            {CONTRACT_STATUSES.map((s) => (
              <SelectItem key={s} value={s}>
                {CONTRACT_STATUS_LABEL[s]}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
      </div>
      <DataTable
        label="Contratos"
        columns={columns}
        rows={contracts.data?.items}
        getRowId={(c) => c.id}
        isPending={contracts.isPending}
        isFetching={contracts.isFetching}
        error={contracts.error}
        onRetry={() => void contracts.refetch()}
        pagination={
          contracts.data && {
            page: contracts.data.page,
            pageSize: contracts.data.pageSize,
            totalCount: contracts.data.totalCount,
            onPageChange: (page) => update({ page }),
          }
        }
        empty={
          hasFilters ? (
            <EmptyState
              title="Nenhum contrato encontrado"
              description="Ajuste a busca ou o filtro."
              action={
                <Button variant="outline" size="sm" onClick={clearFilters}>
                  Limpar filtros
                </Button>
              }
            />
          ) : (
            <EmptyState
              title="Nenhum contrato ainda"
              description="Cadastre um contrato a partir de uma negociação de locação ganha ou de uma oferta de locação."
              action={
                canWrite && (
                  <Button size="sm" asChild>
                    <Link to="/contratos/novo">
                      <FileSignature /> Novo contrato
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
