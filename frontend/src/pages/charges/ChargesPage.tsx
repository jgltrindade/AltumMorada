import { Receipt, X } from 'lucide-react'
import { useState } from 'react'
import { Link } from 'react-router'
import { DataTable, type Column } from '@/components/data/DataTable'
import { SearchInput } from '@/components/data/SearchInput'
import { EmptyState } from '@/components/feedback/States'
import { PageHeader } from '@/components/page/PageHeader'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { hasPermission, useSession } from '@/features/auth/hooks'
import { ChargeStatusBadge } from '@/features/rentals/components/badges'
import { GenerateChargesDialog } from '@/features/rentals/components/GenerateChargesDialog'
import { useCharges } from '@/features/rentals/hooks'
import { CHARGE_STATUS_LABEL, CHARGE_STATUSES, chargeStatusSchema, formatCompetence, monthStart, type ChargeListItem, type ChargeListParams } from '@/features/rentals/schemas'
import { useClampPage, useSearchText, useUrlFilters } from '@/hooks/use-url-filters'
import { formatCurrency, formatDate } from '@/lib/format'
import { positiveInt } from '@/lib/paging'

const PAGE_SIZE = 20
const ALL = 'all'
const OPEN = 'aberto'
const OVERDUE = 'atraso'

export function ChargesPage() {
  const { data: me } = useSession()
  const canGenerate = hasPermission(me, 'rentals.charges.generate')
  const { searchParams, update } = useUrlFilters()
  const situation = searchParams.get('situacao')
  const status = chargeStatusSchema.safeParse(situation)
  const month = /^\d{4}-\d{2}$/.test(searchParams.get('competencia') ?? '') ? (searchParams.get('competencia') as string) : ''
  const contractId = positiveInt(searchParams.get('contrato'), 0) || null
  const params: ChargeListParams = {
    search: searchParams.get('q') ?? '',
    status: status.success ? status.data : null,
    contractId,
    competence: month ? monthStart(month) : null,
    overdueOnly: situation === OVERDUE,
    openOnly: situation === OPEN,
    page: positiveInt(searchParams.get('page'), 1),
    pageSize: PAGE_SIZE,
  }
  const [searchText, setSearchText] = useSearchText(params.search, (q) => update({ q }))
  const [generating, setGenerating] = useState(false)
  const charges = useCharges(params)
  useClampPage(charges.data?.totalCount, PAGE_SIZE, params.page, charges.isFetching, (page) => update({ page }))

  const hasFilters = params.search !== '' || situation !== null || month !== '' || contractId !== null
  const clearFilters = () => {
    setSearchText('')
    update({ q: null, situacao: null, competencia: null, contrato: null })
  }

  const columns: Column<ChargeListItem>[] = [
    {
      id: 'contract',
      header: 'Cobrança',
      cell: (c) => (
        <div className="min-w-0">
          <Link to={`/cobrancas/${c.id}`} className="font-medium hover:underline">
            {c.contractCode} · {formatCompetence(c.competence)}
          </Link>
          <div className="truncate text-xs text-muted-foreground">
            {c.propertyCode} · {c.tenantName ?? '—'}
          </div>
        </div>
      ),
    },
    {
      id: 'due',
      header: 'Vencimento',
      cell: (c) => (
        <div className="text-sm">
          <div>{formatDate(c.dueDate)}</div>
          {c.isOverdue && <div className="text-xs text-destructive">{c.daysOverdue} dia(s) de atraso</div>}
        </div>
      ),
    },
    { id: 'status', header: 'Situação', cell: (c) => <ChargeStatusBadge status={c.status} overdue={c.isOverdue} /> },
    { id: 'total', header: 'Total', className: 'hidden sm:table-cell tabular-nums', cell: (c) => formatCurrency(c.totalAmount) },
    { id: 'paid', header: 'Pago', className: 'hidden md:table-cell tabular-nums', cell: (c) => formatCurrency(c.paidAmount) },
    { id: 'balance', header: 'Saldo', className: 'tabular-nums', cell: (c) => <span className={c.isOverdue ? 'font-medium text-destructive' : ''}>{formatCurrency(c.balance)}</span> },
  ]

  return (
    <div className="animate-in fade-in duration-300">
      <PageHeader
        title="Cobranças"
        description="Cobranças mensais dos contratos, pagamentos e atrasos."
        actions={
          canGenerate && (
            <Button onClick={() => setGenerating(true)}>
              <Receipt /> Gerar cobranças
            </Button>
          )
        }
      />
      <div className="mb-4 flex flex-col gap-3 sm:flex-row sm:flex-wrap sm:items-center">
        <SearchInput value={searchText} onChange={setSearchText} placeholder="Contrato, imóvel ou locatário" label="Buscar cobranças" className="sm:max-w-xs sm:flex-1" />
        <Select value={situation ?? ALL} onValueChange={(v) => update({ situacao: v === ALL ? null : v })}>
          <SelectTrigger className="w-full sm:w-48" aria-label="Filtrar por situação">
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value={ALL}>Todas as situações</SelectItem>
            <SelectItem value={OPEN}>Em aberto</SelectItem>
            <SelectItem value={OVERDUE}>Em atraso</SelectItem>
            {CHARGE_STATUSES.map((s) => (
              <SelectItem key={s} value={s}>
                {CHARGE_STATUS_LABEL[s]}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
        <Input type="month" value={month} onChange={(e) => update({ competencia: e.target.value || null })} className="w-full sm:w-44" aria-label="Competência" />
        {contractId !== null && (
          <Button variant="outline" size="sm" onClick={() => update({ contrato: null })}>
            <X /> Remover filtro de contrato
          </Button>
        )}
      </div>
      <DataTable
        label="Cobranças"
        columns={columns}
        rows={charges.data?.items}
        getRowId={(c) => c.id}
        isPending={charges.isPending}
        isFetching={charges.isFetching}
        error={charges.error}
        onRetry={() => void charges.refetch()}
        pagination={
          charges.data && {
            page: charges.data.page,
            pageSize: charges.data.pageSize,
            totalCount: charges.data.totalCount,
            onPageChange: (page) => update({ page }),
          }
        }
        empty={
          hasFilters ? (
            <EmptyState
              title="Nenhuma cobrança encontrada"
              description="Ajuste a busca ou os filtros."
              action={
                <Button variant="outline" size="sm" onClick={clearFilters}>
                  Limpar filtros
                </Button>
              }
            />
          ) : (
            <EmptyState
              title="Nenhuma cobrança ainda"
              description="Gere as cobranças do mês a partir dos contratos ativos."
              action={
                canGenerate && (
                  <Button size="sm" onClick={() => setGenerating(true)}>
                    <Receipt /> Gerar cobranças
                  </Button>
                )
              }
            />
          )
        }
      />
      {generating && <GenerateChargesDialog onClose={() => setGenerating(false)} />}
    </div>
  )
}
