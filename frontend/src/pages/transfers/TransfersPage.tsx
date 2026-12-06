import { Calculator, X } from 'lucide-react'
import { useState } from 'react'
import { Link } from 'react-router'
import { DataTable, type Column } from '@/components/data/DataTable'
import { EmptyState } from '@/components/feedback/States'
import { PageHeader } from '@/components/page/PageHeader'
import { Button } from '@/components/ui/button'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { TransferStatusBadge } from '@/features/rentals/components/badges'
import { CalculateTransfersDialog } from '@/features/rentals/components/TransferDialogs'
import { useTransfers } from '@/features/rentals/hooks'
import { TRANSFER_STATUS_LABEL, TRANSFER_STATUSES, transferStatusSchema, type TransferListItem, type TransferListParams } from '@/features/rentals/schemas'
import { useClampPage, useUrlFilters } from '@/hooks/use-url-filters'
import { formatCurrency, formatDate } from '@/lib/format'
import { positiveInt } from '@/lib/paging'

const PAGE_SIZE = 20
const ALL = 'all'

export function TransfersPage() {
  const { searchParams, update } = useUrlFilters()
  const status = transferStatusSchema.safeParse(searchParams.get('situacao'))
  const contractId = positiveInt(searchParams.get('contrato'), 0) || null
  const params: TransferListParams = { status: status.success ? status.data : null, contractId, page: positiveInt(searchParams.get('page'), 1), pageSize: PAGE_SIZE }
  const transfers = useTransfers(params)
  const [calculating, setCalculating] = useState(false)
  useClampPage(transfers.data?.totalCount, PAGE_SIZE, params.page, transfers.isFetching, (page) => update({ page }))

  const columns: Column<TransferListItem>[] = [
    {
      id: 'code',
      header: 'Repasse',
      cell: (t) => (
        <div className="min-w-0">
          <Link to={`/repasses/${t.id}`} className="font-medium hover:underline">
            {t.code}
          </Link>
          <div className="truncate text-xs text-muted-foreground">{t.ownerName}</div>
        </div>
      ),
    },
    {
      id: 'contract',
      header: 'Contrato',
      className: 'hidden md:table-cell',
      cell: (t) => (
        <div className="text-sm">
          <div>{t.contractCode}</div>
          <div className="text-xs text-muted-foreground">{t.propertyCode}</div>
        </div>
      ),
    },
    { id: 'period', header: 'Recebimentos', className: 'hidden lg:table-cell text-sm', cell: (t) => `${formatDate(t.periodStart)} a ${formatDate(t.periodEnd)}` },
    { id: 'status', header: 'Situação', cell: (t) => <TransferStatusBadge status={t.status} /> },
    {
      id: 'values',
      header: 'Bruto / deduções',
      className: 'hidden sm:table-cell tabular-nums text-sm',
      cell: (t) => (
        <div>
          <div>{formatCurrency(t.grossAmount)}</div>
          <div className="text-xs text-muted-foreground">
            taxa −{formatCurrency(t.adminFeeAmount)}
            {t.deductionsAmount > 0 ? ` · deduções −${formatCurrency(t.deductionsAmount)}` : ''}
          </div>
        </div>
      ),
    },
    { id: 'net', header: 'Líquido', className: 'tabular-nums font-medium', cell: (t) => formatCurrency(t.netAmount) },
  ]

  return (
    <div className="animate-in fade-in duration-300">
      <PageHeader
        title="Repasses"
        description="Valores recebidos dos locatários a repassar aos proprietários, com taxa de administração e deduções."
        actions={
          <Button onClick={() => setCalculating(true)}>
            <Calculator /> Calcular repasses
          </Button>
        }
      />
      <div className="mb-4 flex flex-col gap-3 sm:flex-row sm:items-center">
        <Select value={params.status ?? ALL} onValueChange={(v) => update({ situacao: v === ALL ? null : v })}>
          <SelectTrigger className="w-full sm:w-48" aria-label="Filtrar por situação">
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value={ALL}>Todas as situações</SelectItem>
            {TRANSFER_STATUSES.map((s) => (
              <SelectItem key={s} value={s}>
                {TRANSFER_STATUS_LABEL[s]}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
        {contractId !== null && (
          <Button variant="outline" size="sm" onClick={() => update({ contrato: null })}>
            <X /> Remover filtro de contrato
          </Button>
        )}
      </div>
      <DataTable
        label="Repasses"
        columns={columns}
        rows={transfers.data?.items}
        getRowId={(t) => t.id}
        isPending={transfers.isPending}
        isFetching={transfers.isFetching}
        error={transfers.error}
        onRetry={() => void transfers.refetch()}
        pagination={
          transfers.data && {
            page: transfers.data.page,
            pageSize: transfers.data.pageSize,
            totalCount: transfers.data.totalCount,
            onPageChange: (page) => update({ page }),
          }
        }
        empty={
          params.status || contractId ? (
            <EmptyState
              title="Nenhum repasse encontrado"
              description="Ajuste os filtros."
              action={
                <Button variant="outline" size="sm" onClick={() => update({ situacao: null, contrato: null })}>
                  Limpar filtros
                </Button>
              }
            />
          ) : (
            <EmptyState
              title="Nenhum repasse ainda"
              description="Calcule os repasses a partir dos pagamentos recebidos."
              action={
                <Button size="sm" onClick={() => setCalculating(true)}>
                  <Calculator /> Calcular repasses
                </Button>
              }
            />
          )
        }
      />
      {calculating && <CalculateTransfersDialog onClose={() => setCalculating(false)} />}
    </div>
  )
}
