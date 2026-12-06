import { X } from 'lucide-react'
import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { DataTable, type Column } from '@/components/data/DataTable'
import { StatTile } from '@/components/data/StatTile'
import { EmptyState, ErrorState, LoadingBlock } from '@/components/feedback/States'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Table, TableBody, TableCell, TableFooter, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { LEAD_SOURCE_LABEL } from '@/features/commercial/schemas'
import { ContractStatusBadge, TransferStatusBadge } from '@/features/rentals/components/badges'
import { formatCompetence, RENTAL_PAYMENT_METHOD_LABEL } from '@/features/rentals/schemas'
import {
  REPORT_PAGE_SIZE,
  useAdjustmentsReport,
  useCommercialReport,
  useContractsReport,
  useDelinquencyReport,
  useFinancialReport,
  useReceiptsReport,
  useTransfersReport,
} from '@/features/reports/hooks'
import {
  AGING_BUCKET_LABEL,
  agingBucketSchema,
  transferViewSchema,
  type AdjustmentReportRow,
  type ContractReportRow,
  type DelinquencyReport,
  type DelinquencyRow,
  type PeriodParams,
  type ReceiptRow,
  type TransferReportRow,
} from '@/features/reports/schemas'
import { useUrlFilters } from '@/hooks/use-url-filters'
import { formatCurrency, formatDate, formatDateTime, formatNumber } from '@/lib/format'
import { positiveInt } from '@/lib/paging'
import { cn } from '@/lib/utils'

const DATE = /^\d{4}-\d{2}-\d{2}$/
const MONTH = /^\d{4}-\d{2}$/

function readDate(value: string | null): string | null {
  return value && DATE.test(value) ? value : null
}

/** Período em `?de=&ate=` (datas civis). Vazio = padrão do servidor (mês corrente até hoje). */
function usePeriod(): { period: PeriodParams; filters: ReturnType<typeof useUrlFilters> } {
  const filters = useUrlFilters()
  const { searchParams } = filters
  return {
    period: {
      from: readDate(searchParams.get('de')),
      to: readDate(searchParams.get('ate')),
      page: positiveInt(searchParams.get('page'), 1),
      pageSize: REPORT_PAGE_SIZE,
    },
    filters,
  }
}

function PeriodFilter({ from, to, onChange, type = 'date', children }: {
  from: string | null
  to: string | null
  onChange: (from: string | null, to: string | null) => void
  type?: 'date' | 'month'
  children?: ReactNode
}) {
  return (
    <div className="mb-4 flex flex-col gap-3 sm:flex-row sm:flex-wrap sm:items-end">
      <div className="space-y-1.5">
        <Label htmlFor="report-from">De</Label>
        <Input id="report-from" type={type} value={from ?? ''} onChange={(e) => onChange(e.target.value || null, to)} className="w-full sm:w-44" />
      </div>
      <div className="space-y-1.5">
        <Label htmlFor="report-to">Até</Label>
        <Input id="report-to" type={type} value={to ?? ''} onChange={(e) => onChange(from, e.target.value || null)} className="w-full sm:w-44" />
      </div>
      {(from || to) && (
        <Button variant="outline" size="sm" onClick={() => onChange(null, null)}>
          <X /> Período padrão
        </Button>
      )}
      {children}
    </div>
  )
}

function Tiles({ children }: { children: ReactNode }) {
  return <div className="mb-4 grid gap-3 sm:grid-cols-2 xl:grid-cols-4">{children}</div>
}

function PeriodNote({ from, to }: { from: string | null; to: string | null }) {
  return from && to ? <p className="mb-3 text-xs text-muted-foreground">Período: {formatDate(from)} a {formatDate(to)}.</p> : null
}

function pagination(data: { page: number; pageSize: number; totalCount: number } | undefined, onPageChange: (page: number) => void) {
  return data && { page: data.page, pageSize: data.pageSize, totalCount: data.totalCount, onPageChange }
}

const money = (n: number) => <span className="tabular-nums">{formatCurrency(n)}</span>

// ---------------- Visão financeira ----------------

export function FinancialTab() {
  const { searchParams, update } = useUrlFilters()
  const fromMonth = MONTH.test(searchParams.get('de') ?? '') ? (searchParams.get('de') as string) : null
  const toMonth = MONTH.test(searchParams.get('ate') ?? '') ? (searchParams.get('ate') as string) : null
  const report = useFinancialReport(fromMonth ? `${fromMonth}-01` : null, toMonth ? `${toMonth}-01` : null)

  return (
    <>
      <PeriodFilter type="month" from={fromMonth} to={toMonth} onChange={(de, ate) => update({ de, ate })} />
      {report.isPending ? (
        <LoadingBlock rows={6} />
      ) : report.isError ? (
        <ErrorState error={report.error} onRetry={() => void report.refetch()} />
      ) : (
        <div className={cn('transition-opacity', report.isFetching && 'opacity-60')}>
          <p className="mb-3 text-xs text-muted-foreground">
            {formatCompetence(report.data.from)} a {formatCompetence(report.data.to)}. Previsto por competência; recebido, aluguel e taxa pela data do
            pagamento; repassado pela data da baixa. Atraso e repasses pendentes são a posição de hoje.
          </p>
          <Tiles>
            <StatTile label="Previsto" value={formatCurrency(report.data.totals.expected)} detail="Cobranças não canceladas das competências" />
            <StatTile label="Recebido" value={formatCurrency(report.data.totals.received)} detail="Pagamentos menos estornos" tone="positive" />
            <StatTile
              label="Em atraso hoje"
              value={formatCurrency(report.data.totals.overdueAmount)}
              detail={`${formatNumber(report.data.totals.overdueCount)} cobrança(s) vencida(s)`}
              tone={report.data.totals.overdueCount > 0 ? 'negative' : undefined}
            />
            <StatTile
              label="Repassado"
              value={formatCurrency(report.data.totals.transferred)}
              detail={`${formatNumber(report.data.totals.pendingTransfers)} pendente(s): ${formatCurrency(report.data.totals.pendingTransfersAmount)}`}
            />
            <StatTile label="Receita bruta de aluguel" value={formatCurrency(report.data.totals.rentReceived)} />
            <StatTile label="Taxa de administração" value={formatCurrency(report.data.totals.adminFees)} detail="Apurada nos repasses" />
          </Tiles>
          <div className="overflow-hidden rounded-lg border bg-card">
            <Table aria-label="Visão financeira por mês">
              <TableHeader>
                <TableRow>
                  <TableHead>Mês</TableHead>
                  <TableHead className="text-right">Previsto</TableHead>
                  <TableHead className="text-right">Recebido</TableHead>
                  <TableHead className="hidden text-right md:table-cell">Aluguel recebido</TableHead>
                  <TableHead className="hidden text-right md:table-cell">Taxa de adm.</TableHead>
                  <TableHead className="text-right">Repassado</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {report.data.months.map((m) => (
                  <TableRow key={m.month}>
                    <TableCell className="font-medium">{formatCompetence(m.month)}</TableCell>
                    <TableCell className="text-right">{money(m.expected)}</TableCell>
                    <TableCell className="text-right">{money(m.received)}</TableCell>
                    <TableCell className="hidden text-right md:table-cell">{money(m.rentReceived)}</TableCell>
                    <TableCell className="hidden text-right md:table-cell">{money(m.adminFees)}</TableCell>
                    <TableCell className="text-right">{money(m.transferred)}</TableCell>
                  </TableRow>
                ))}
              </TableBody>
              <TableFooter>
                <TableRow>
                  <TableCell>Total</TableCell>
                  <TableCell className="text-right">{money(report.data.totals.expected)}</TableCell>
                  <TableCell className="text-right">{money(report.data.totals.received)}</TableCell>
                  <TableCell className="hidden text-right md:table-cell">{money(report.data.totals.rentReceived)}</TableCell>
                  <TableCell className="hidden text-right md:table-cell">{money(report.data.totals.adminFees)}</TableCell>
                  <TableCell className="text-right">{money(report.data.totals.transferred)}</TableCell>
                </TableRow>
              </TableFooter>
            </Table>
          </div>
        </div>
      )}
    </>
  )
}

// ---------------- Recebimentos ----------------

export function ReceiptsTab() {
  const { period, filters } = usePeriod()
  const report = useReceiptsReport(period)
  const columns: Column<ReceiptRow>[] = [
    { id: 'date', header: 'Data', cell: (r) => formatDate(r.paymentDate) },
    {
      id: 'charge',
      header: 'Cobrança',
      cell: (r) => (
        <div className="min-w-0">
          <Link to={`/cobrancas/${r.chargeId}`} className="font-medium hover:underline">
            {r.contractCode} · {formatCompetence(r.competence)}
          </Link>
          <div className="truncate text-xs text-muted-foreground">
            {r.propertyCode} · {r.tenantName ?? '—'}
          </div>
        </div>
      ),
    },
    {
      id: 'method',
      header: 'Forma',
      className: 'hidden sm:table-cell',
      cell: (r) => (
        <div className="text-sm">
          {RENTAL_PAYMENT_METHOD_LABEL[r.method]}
          {r.reference && <div className="truncate text-xs text-muted-foreground">{r.reference}</div>}
        </div>
      ),
    },
    {
      id: 'amount',
      header: <span className="block text-right">Valor</span>,
      className: 'text-right',
      cell: (r) => (
        <div className={cn('tabular-nums', r.kind === 'Estorno' && 'text-destructive')}>
          {formatCurrency(r.amount)}
          {r.kind === 'Estorno' && <div className="text-xs">estorno</div>}
        </div>
      ),
    },
  ]
  return (
    <>
      <PeriodFilter from={period.from} to={period.to} onChange={(de, ate) => filters.update({ de, ate })} />
      {report.data && (
        <>
          <PeriodNote from={report.data.from} to={report.data.to} />
          <Tiles>
            <StatTile label="Recebido" value={formatCurrency(report.data.received)} tone="positive" />
            <StatTile label="Estornado" value={formatCurrency(report.data.reversed)} tone={report.data.reversed > 0 ? 'negative' : undefined} />
            <StatTile label="Líquido" value={formatCurrency(report.data.net)} detail={`${formatNumber(report.data.rows.totalCount)} lançamento(s)`} />
          </Tiles>
        </>
      )}
      <DataTable
        label="Recebimentos"
        columns={columns}
        rows={report.data?.rows.items}
        getRowId={(r) => r.paymentId}
        isPending={report.isPending}
        isFetching={report.isFetching}
        error={report.error}
        onRetry={() => void report.refetch()}
        pagination={pagination(report.data?.rows, (page) => filters.update({ page }))}
        empty={<EmptyState title="Nenhum recebimento no período" description="Escolha outro período." />}
      />
    </>
  )
}

// ---------------- Inadimplência ----------------

export function DelinquencyTab() {
  const { searchParams, update } = useUrlFilters()
  const parsed = agingBucketSchema.safeParse(searchParams.get('faixa'))
  const bucket = parsed.success ? parsed.data : null
  const page = positiveInt(searchParams.get('page'), 1)
  const report = useDelinquencyReport(bucket, page)

  const columns: Column<DelinquencyRow>[] = [
    {
      id: 'charge',
      header: 'Cobrança',
      cell: (r) => (
        <div className="min-w-0">
          <Link to={`/cobrancas/${r.chargeId}`} className="font-medium hover:underline">
            {r.contractCode} · {formatCompetence(r.competence)}
          </Link>
          <div className="truncate text-xs text-muted-foreground">
            {r.propertyCode} · {r.tenantName ?? '—'}
          </div>
        </div>
      ),
    },
    {
      id: 'due',
      header: 'Vencimento',
      cell: (r) => (
        <div className="text-sm">
          <div>{formatDate(r.dueDate)}</div>
          <div className="text-xs text-destructive">{r.daysOverdue} dia(s) de atraso</div>
        </div>
      ),
    },
    { id: 'total', header: 'Total', className: 'hidden sm:table-cell tabular-nums', cell: (r) => formatCurrency(r.totalAmount) },
    { id: 'paid', header: 'Pago', className: 'hidden md:table-cell tabular-nums', cell: (r) => formatCurrency(r.paidAmount) },
    { id: 'balance', header: 'Saldo', className: 'tabular-nums font-medium text-destructive', cell: (r) => formatCurrency(r.balance) },
  ]

  return (
    <>
      {report.data && <AgingCard report={report.data} selected={bucket} onSelect={(faixa) => update({ faixa })} />}
      <DataTable
        label="Cobranças em atraso"
        columns={columns}
        rows={report.data?.rows.items}
        getRowId={(r) => r.chargeId}
        isPending={report.isPending}
        isFetching={report.isFetching}
        error={report.error}
        onRetry={() => void report.refetch()}
        pagination={pagination(report.data?.rows, (p) => update({ page: p }))}
        empty={<EmptyState title="Nenhuma cobrança em atraso" description={bucket ? 'Nenhuma nesta faixa de atraso.' : 'Todas as cobranças vencidas estão quitadas.'} />}
      />
    </>
  )
}

/** Lista de medidores por faixa de atraso: mesma cor (magnitude), barra proporcional ao saldo e valor escrito ao lado. */
function AgingCard({ report, selected, onSelect }: { report: DelinquencyReport; selected: string | null; onSelect: (bucket: string | null) => void }) {
  const max = Math.max(...report.buckets.map((b) => b.balance), 0)
  return (
    <Card className="mb-4">
      <CardHeader>
        <CardTitle className="text-base">Saldo em atraso por faixa</CardTitle>
        <CardDescription>
          {formatCurrency(report.balance)} em {formatNumber(report.count)} cobrança(s), posição de {formatDate(report.today)}. Clique numa faixa para filtrar.
        </CardDescription>
      </CardHeader>
      <CardContent>
        <ul className="space-y-1">
          {report.buckets.map((b) => {
            const active = selected === b.bucket
            const width = max > 0 ? Math.max((b.balance / max) * 100, b.balance > 0 ? 1.5 : 0) : 0
            return (
              <li key={b.bucket}>
                <button
                  type="button"
                  aria-pressed={active}
                  onClick={() => onSelect(active ? null : b.bucket)}
                  className={cn(
                    'grid w-full grid-cols-[7.5rem_1fr] items-center gap-x-3 gap-y-1 rounded-md px-2 py-2 text-left text-sm transition-colors hover:bg-accent sm:grid-cols-[7.5rem_1fr_11rem]',
                    active && 'bg-accent ring-1 ring-primary/30',
                  )}
                >
                  <span className="font-medium">{AGING_BUCKET_LABEL[b.bucket]}</span>
                  <span className="h-2 rounded-full bg-primary/10" aria-hidden="true">
                    <span className="block h-2 rounded-full bg-primary" style={{ width: `${width}%` }} />
                  </span>
                  <span className="col-span-2 text-xs text-muted-foreground sm:col-span-1 sm:text-right sm:text-sm sm:text-foreground">
                    <span className="tabular-nums">{formatCurrency(b.balance)}</span>
                    <span className="text-muted-foreground"> · {b.count}</span>
                  </span>
                </button>
              </li>
            )
          })}
        </ul>
      </CardContent>
    </Card>
  )
}

// ---------------- Contratos ----------------

const EXPIRING = ['30', '60', '90', '180'] as const
const ALL = 'todos'

export function ContractsTab() {
  const { searchParams, update } = useUrlFilters()
  const raw = searchParams.get('vencendo')
  const days = EXPIRING.find((d) => d === raw) ?? null
  const page = positiveInt(searchParams.get('page'), 1)
  const report = useContractsReport(days ? Number(days) : null, page)

  const columns: Column<ContractReportRow>[] = [
    {
      id: 'contract',
      header: 'Contrato',
      cell: (c) => (
        <div className="min-w-0">
          <Link to={`/contratos/${c.id}`} className="font-medium hover:underline">
            {c.code}
          </Link>
          <div className="truncate text-xs text-muted-foreground">
            {c.propertyCode} · {c.tenantName ?? '—'}
          </div>
        </div>
      ),
    },
    { id: 'status', header: 'Situação', className: 'hidden sm:table-cell', cell: (c) => <ContractStatusBadge status={c.status} /> },
    {
      id: 'end',
      header: 'Término',
      cell: (c) => (
        <div className="text-sm">
          <div>{formatDate(c.endDate)}</div>
          <div className={cn('text-xs', c.daysToEnd <= 30 ? 'text-destructive' : 'text-muted-foreground')}>
            {c.daysToEnd < 0 ? `Venceu há ${-c.daysToEnd} dia(s)` : `Em ${c.daysToEnd} dia(s)`}
          </div>
        </div>
      ),
    },
    { id: 'adjust', header: 'Próximo reajuste', className: 'hidden md:table-cell', cell: (c) => formatDate(c.nextAdjustmentDate) },
    { id: 'rent', header: 'Aluguel', className: 'tabular-nums', cell: (c) => formatCurrency(c.currentRent) },
  ]

  return (
    <>
      <div className="mb-4">
        <Select value={days ?? ALL} onValueChange={(v) => update({ vencendo: v === ALL ? null : v })}>
          <SelectTrigger className="w-full sm:w-64" aria-label="Filtrar por término">
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value={ALL}>Todos os ativos e suspensos</SelectItem>
            {EXPIRING.map((d) => (
              <SelectItem key={d} value={d}>
                Terminam em até {d} dias
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
      </div>
      {report.data && (
        <Tiles>
          <StatTile label="Contratos ativos e suspensos" value={formatNumber(report.data.active)} />
          <StatTile label="Aluguel mensal vigente" value={formatCurrency(report.data.monthlyRent)} />
          <StatTile label="Terminam em 30 dias" value={formatNumber(report.data.expiring30)} tone={report.data.expiring30 > 0 ? 'negative' : undefined} />
          <StatTile label="Terminam em 60 / 90 dias" value={`${report.data.expiring60} / ${report.data.expiring90}`} />
        </Tiles>
      )}
      <DataTable
        label="Contratos"
        columns={columns}
        rows={report.data?.rows.items}
        getRowId={(c) => c.id}
        isPending={report.isPending}
        isFetching={report.isFetching}
        error={report.error}
        onRetry={() => void report.refetch()}
        pagination={pagination(report.data?.rows, (p) => update({ page: p }))}
        empty={<EmptyState title="Nenhum contrato" description={days ? `Nenhum contrato termina nos próximos ${days} dias.` : 'Não há contratos ativos.'} />}
      />
    </>
  )
}

// ---------------- Reajustes ----------------

export function AdjustmentsTab() {
  const { period, filters } = usePeriod()
  const report = useAdjustmentsReport(period)
  const columns: Column<AdjustmentReportRow>[] = [
    {
      id: 'contract',
      header: 'Contrato',
      cell: (a) => (
        <div className="min-w-0">
          <Link to={`/contratos/${a.contractId}`} className="font-medium hover:underline">
            {a.contractCode}
          </Link>
          <div className="truncate text-xs text-muted-foreground">{a.propertyCode}</div>
        </div>
      ),
    },
    {
      id: 'index',
      header: 'Índice',
      cell: (a) => (
        <span className="text-sm">
          {a.indexName} · {a.percent.toLocaleString('pt-BR', { maximumFractionDigits: 4 })}%
        </span>
      ),
    },
    { id: 'competence', header: 'Vigência', className: 'hidden sm:table-cell', cell: (a) => formatCompetence(a.effectiveCompetence) },
    {
      id: 'rent',
      header: 'Aluguel',
      cell: (a) => (
        <span className="text-sm tabular-nums">
          {formatCurrency(a.previousRent)} → <span className="font-medium">{formatCurrency(a.newRent)}</span>
        </span>
      ),
    },
    { id: 'applied', header: 'Aplicado em', className: 'hidden md:table-cell', cell: (a) => formatDateTime(a.appliedAt) },
  ]
  return (
    <>
      <PeriodFilter from={period.from} to={period.to} onChange={(de, ate) => filters.update({ de, ate })} />
      {report.data && (
        <>
          <PeriodNote from={report.data.from} to={report.data.to} />
          <Tiles>
            <StatTile label="Reajustes aplicados" value={formatNumber(report.data.applied)} />
            <StatTile label="Aumento mensal de aluguel" value={formatCurrency(report.data.monthlyIncrease)} tone="positive" />
            <StatTile label="Propostos ou aprovados" value={formatNumber(report.data.pending)} detail="Aguardando aplicação (posição de hoje)" />
            <StatTile
              label="Vencidos sem proposta"
              value={formatNumber(report.data.overdueWithoutProposal)}
              tone={report.data.overdueWithoutProposal > 0 ? 'negative' : undefined}
              detail="Data de reajuste passada"
            />
          </Tiles>
        </>
      )}
      <DataTable
        label="Reajustes aplicados"
        columns={columns}
        rows={report.data?.rows.items}
        getRowId={(a) => a.id}
        isPending={report.isPending}
        isFetching={report.isFetching}
        error={report.error}
        onRetry={() => void report.refetch()}
        pagination={pagination(report.data?.rows, (page) => filters.update({ page }))}
        empty={<EmptyState title="Nenhum reajuste aplicado no período" />}
      />
    </>
  )
}

// ---------------- Repasses ----------------

export function TransfersTab() {
  const { period, filters } = usePeriod()
  const parsed = transferViewSchema.safeParse(filters.searchParams.get('situacao'))
  const view = parsed.success ? parsed.data : 'Pendentes'
  const report = useTransfersReport(view, view === 'Pagos' ? period : { ...period, from: null, to: null })
  const columns: Column<TransferReportRow>[] = [
    {
      id: 'transfer',
      header: 'Repasse',
      cell: (t) => (
        <div className="min-w-0">
          <Link to={`/repasses/${t.id}`} className="font-medium hover:underline">
            {t.code} · {t.ownerName}
          </Link>
          <div className="truncate text-xs text-muted-foreground">
            {t.contractCode} · {t.propertyCode} · {formatDate(t.periodStart)} a {formatDate(t.periodEnd)}
          </div>
        </div>
      ),
    },
    { id: 'status', header: 'Situação', className: 'hidden sm:table-cell', cell: (t) => <TransferStatusBadge status={t.status} /> },
    { id: 'gross', header: 'Bruto', className: 'hidden md:table-cell tabular-nums', cell: (t) => formatCurrency(t.grossAmount) },
    { id: 'fee', header: 'Taxa', className: 'hidden md:table-cell tabular-nums', cell: (t) => formatCurrency(t.adminFeeAmount) },
    { id: 'deductions', header: 'Deduções', className: 'hidden lg:table-cell tabular-nums', cell: (t) => formatCurrency(t.deductionsAmount) },
    { id: 'net', header: 'Líquido', className: 'tabular-nums font-medium', cell: (t) => formatCurrency(t.netAmount) },
    ...(view === 'Pagos' ? [{ id: 'paid', header: 'Pago em', cell: (t: TransferReportRow) => formatDate(t.paidAt) }] : []),
  ]
  const viewSelect = (
    <Select value={view} onValueChange={(v) => filters.update({ situacao: v, de: v === 'Pagos' ? period.from : null, ate: v === 'Pagos' ? period.to : null })}>
      <SelectTrigger className="w-full sm:w-56" aria-label="Situação dos repasses">
        <SelectValue />
      </SelectTrigger>
      <SelectContent>
        <SelectItem value="Pendentes">Pendentes (calculados e aprovados)</SelectItem>
        <SelectItem value="Pagos">Pagos no período</SelectItem>
      </SelectContent>
    </Select>
  )
  return (
    <>
      {view === 'Pagos' ? (
        <PeriodFilter from={period.from} to={period.to} onChange={(de, ate) => filters.update({ de, ate })}>
          {viewSelect}
        </PeriodFilter>
      ) : (
        <div className="mb-4">{viewSelect}</div>
      )}
      {report.data && (
        <>
          {report.data.view === 'Pagos' && <PeriodNote from={report.data.from} to={report.data.to} />}
          <Tiles>
            <StatTile label={view === 'Pagos' ? 'Repasses pagos' : 'Repasses pendentes'} value={formatNumber(report.data.count)} />
            <StatTile label="Bruto recebido" value={formatCurrency(report.data.grossAmount)} />
            <StatTile label="Taxa de administração" value={formatCurrency(report.data.adminFeeAmount)} detail={`Deduções: ${formatCurrency(report.data.deductionsAmount)}`} />
            <StatTile label="Líquido aos proprietários" value={formatCurrency(report.data.netAmount)} />
          </Tiles>
        </>
      )}
      <DataTable
        label="Repasses"
        columns={columns}
        rows={report.data?.rows.items}
        getRowId={(t) => t.id}
        isPending={report.isPending}
        isFetching={report.isFetching}
        error={report.error}
        onRetry={() => void report.refetch()}
        pagination={pagination(report.data?.rows, (page) => filters.update({ page }))}
        empty={<EmptyState title={view === 'Pagos' ? 'Nenhum repasse pago no período' : 'Nenhum repasse pendente'} />}
      />
    </>
  )
}

// ---------------- Comercial ----------------

export function CommercialTab() {
  const { period, filters } = usePeriod()
  const report = useCommercialReport(period.from, period.to)
  return (
    <>
      <PeriodFilter from={period.from} to={period.to} onChange={(de, ate) => filters.update({ de, ate })} />
      {report.isPending ? (
        <LoadingBlock rows={6} />
      ) : report.isError ? (
        <ErrorState error={report.error} onRetry={() => void report.refetch()} />
      ) : (
        <div className={cn('space-y-4 transition-opacity', report.isFetching && 'opacity-60')}>
          <PeriodNote from={report.data.from} to={report.data.to} />
          <Card>
            <CardHeader>
              <CardTitle className="text-base">Desempenho por corretor</CardTitle>
              <CardDescription>Leads pela data de recebimento e de fechamento; negociações pela abertura e pelo fechamento; visitas realizadas.</CardDescription>
            </CardHeader>
            <CardContent>
              {report.data.brokers.length === 0 ? (
                <EmptyState title="Sem movimento no período" />
              ) : (
                <div className="overflow-x-auto">
                  <Table aria-label="Desempenho por corretor">
                    <TableHeader>
                      <TableRow>
                        <TableHead>Corretor</TableHead>
                        <TableHead className="text-right">Leads</TableHead>
                        <TableHead className="text-right">Ganhos / perdidos</TableHead>
                        <TableHead className="text-right">Negociações</TableHead>
                        <TableHead className="text-right">Ganhas / perdidas</TableHead>
                        <TableHead className="text-right">Valor ganho</TableHead>
                        <TableHead className="text-right">Visitas</TableHead>
                      </TableRow>
                    </TableHeader>
                    <TableBody>
                      {report.data.brokers.map((b) => (
                        <TableRow key={b.brokerId}>
                          <TableCell className="font-medium">{b.brokerName}</TableCell>
                          <TableCell className="text-right tabular-nums">{b.leadsReceived}</TableCell>
                          <TableCell className="text-right tabular-nums">
                            {b.leadsWon} / {b.leadsLost}
                          </TableCell>
                          <TableCell className="text-right tabular-nums">{b.negotiationsOpened}</TableCell>
                          <TableCell className="text-right tabular-nums">
                            {b.negotiationsWon} / {b.negotiationsLost}
                          </TableCell>
                          <TableCell className="text-right">{money(b.wonAmount)}</TableCell>
                          <TableCell className="text-right tabular-nums">{b.visitsDone}</TableCell>
                        </TableRow>
                      ))}
                    </TableBody>
                  </Table>
                </div>
              )}
            </CardContent>
          </Card>
          <Card>
            <CardHeader>
              <CardTitle className="text-base">Leads por origem</CardTitle>
              <CardDescription>Recebidos no período e quantos já foram ganhos.</CardDescription>
            </CardHeader>
            <CardContent>
              {report.data.sources.length === 0 ? (
                <EmptyState title="Nenhum lead no período" />
              ) : (
                <SourceList sources={report.data.sources} />
              )}
            </CardContent>
          </Card>
        </div>
      )}
    </>
  )
}

/** Barras horizontais ordenadas (uma cor): comparar origens entre si. */
function SourceList({ sources }: { sources: { source: keyof typeof LEAD_SOURCE_LABEL; leads: number; won: number }[] }) {
  const max = Math.max(...sources.map((s) => s.leads), 1)
  return (
    <ul className="space-y-2">
      {sources.map((s) => (
        <li key={s.source} className="grid grid-cols-[7rem_1fr_6.5rem] items-center gap-3 text-sm">
          <span className="truncate font-medium">{LEAD_SOURCE_LABEL[s.source]}</span>
          <span className="h-2 rounded-full bg-primary/10" aria-hidden="true">
            <span className="block h-2 rounded-full bg-primary" style={{ width: `${(s.leads / max) * 100}%` }} />
          </span>
          <span className="text-right tabular-nums">
            {s.leads} <span className="text-muted-foreground">· {s.won} ganho(s)</span>
          </span>
        </li>
      ))}
    </ul>
  )
}
