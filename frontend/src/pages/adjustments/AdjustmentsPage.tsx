import { CalendarClock, Check, FilePlus2, Play, X } from 'lucide-react'
import { useState } from 'react'
import { Link } from 'react-router'
import { toast } from 'sonner'
import { DataTable, type Column } from '@/components/data/DataTable'
import { ConfirmDialog } from '@/components/feedback/ConfirmDialog'
import { EmptyState, ErrorState, LoadingBlock } from '@/components/feedback/States'
import { PageHeader } from '@/components/page/PageHeader'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Dialog, DialogContent, DialogTitle } from '@/components/ui/dialog'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { hasPermission, useSession } from '@/features/auth/hooks'
import { ReasonDialog } from '@/features/commercial/components/ReasonDialog'
import { AdjustmentStatusBadge } from '@/features/rentals/components/badges'
import { ProposeAdjustmentDialog, type AdjustmentTarget } from '@/features/rentals/components/ProposeAdjustmentDialog'
import { useAdjustments, useContract, useDecideAdjustment, useDueAdjustments } from '@/features/rentals/hooks'
import {
  ADJUSTMENT_STATUS_LABEL,
  ADJUSTMENT_STATUSES,
  adjustmentStatusSchema,
  formatCompetence,
  monthStart,
  todayCivil,
  type Adjustment,
  type AdjustmentListParams,
} from '@/features/rentals/schemas'
import { useClampPage, useUrlFilters } from '@/hooks/use-url-filters'
import { formatCurrency, formatDate, formatDateTime, formatPercent } from '@/lib/format'
import { positiveInt } from '@/lib/paging'

const PAGE_SIZE = 20
const ALL = 'all'

type Decision = { adjustment: Adjustment; kind: 'approve' | 'apply' | 'reject' | 'cancel' }

export function AdjustmentsPage() {
  const { data: me } = useSession()
  const canPropose = hasPermission(me, 'rentals.adjustments.propose')
  const canApprove = hasPermission(me, 'rentals.adjustments.approve')
  const { searchParams, update } = useUrlFilters()
  const status = adjustmentStatusSchema.safeParse(searchParams.get('situacao'))
  const contractId = positiveInt(searchParams.get('contrato'), 0) || null
  const proposeFor = positiveInt(searchParams.get('propor'), 0) || null
  const params: AdjustmentListParams = { contractId, status: status.success ? status.data : null, page: positiveInt(searchParams.get('page'), 1), pageSize: PAGE_SIZE }
  const adjustments = useAdjustments(params)
  const due = useDueAdjustments()
  const decide = useDecideAdjustment()
  const [target, setTarget] = useState<AdjustmentTarget | null>(null)
  const [decision, setDecision] = useState<Decision | null>(null)
  useClampPage(adjustments.data?.totalCount, PAGE_SIZE, params.page, adjustments.isFetching, (page) => update({ page }))

  const run = async (d: Decision, reason: string | null) => {
    await decide.mutateAsync({ id: d.adjustment.id, decision: d.kind, reason, version: d.adjustment.version })
    const done = { approve: 'aprovado', apply: 'aplicado ao contrato', reject: 'rejeitado', cancel: 'cancelado' }[d.kind]
    toast.success(`Reajuste ${done}.`)
  }

  const columns: Column<Adjustment>[] = [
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
        <div className="text-sm">
          <div>
            {a.adjustmentIndexName} {formatPercent(a.percent)}
          </div>
          <div className="text-xs text-muted-foreground" title={a.source}>
            {a.referencePeriod} · base {formatDate(a.baseDate)}
          </div>
        </div>
      ),
    },
    {
      id: 'rent',
      header: 'Aluguel',
      className: 'hidden md:table-cell tabular-nums',
      cell: (a) => (
        <div className="text-sm">
          <div>
            {formatCurrency(a.previousRent)} → <strong>{formatCurrency(a.newRent)}</strong>
          </div>
          <div className="text-xs text-muted-foreground">a partir de {formatCompetence(a.effectiveCompetence)}</div>
        </div>
      ),
    },
    { id: 'status', header: 'Situação', cell: (a) => <AdjustmentStatusBadge status={a.status} /> },
    {
      id: 'who',
      header: 'Responsáveis',
      className: 'hidden lg:table-cell text-xs text-muted-foreground',
      cell: (a) => (
        <div>
          <div>
            Proposto por {a.proposedByName} em {formatDateTime(a.proposedAt)}
          </div>
          {a.approvedByName && a.approvedAt && (
            <div>
              {a.status === 'Rejeitado' ? 'Rejeitado' : 'Aprovado'} por {a.approvedByName} em {formatDateTime(a.approvedAt)}
            </div>
          )}
          {a.rejectionReason && <div>Motivo: {a.rejectionReason}</div>}
        </div>
      ),
    },
    {
      id: 'actions',
      header: <span className="sr-only">Ações</span>,
      className: 'text-right',
      cell: (a) => {
        const own = a.proposedById === me?.id
        // A API recusa aplicar antes da competência de vigência (adjustments.not_yet_effective).
        const early = monthStart(todayCivil()) < a.effectiveCompetence
        return (
          <div className="flex justify-end gap-1">
            {a.status === 'Proposto' && canApprove && (
              <>
                <Button
                  size="sm"
                  variant="outline"
                  disabled={own}
                  title={own ? 'A aprovação exige outro usuário.' : undefined}
                  onClick={() => setDecision({ adjustment: a, kind: 'approve' })}
                >
                  <Check /> Aprovar
                </Button>
                <Button size="sm" variant="ghost" className="text-destructive" disabled={own} onClick={() => setDecision({ adjustment: a, kind: 'reject' })}>
                  Rejeitar
                </Button>
              </>
            )}
            {a.status === 'Aprovado' && canApprove && (
              <Button
                size="sm"
                disabled={early}
                title={early ? `Aplicável a partir de ${formatCompetence(a.effectiveCompetence)}.` : undefined}
                onClick={() => setDecision({ adjustment: a, kind: 'apply' })}
              >
                <Play /> Aplicar
              </Button>
            )}
            {(a.status === 'Proposto' || a.status === 'Aprovado') && canPropose && (
              <Button size="sm" variant="ghost" onClick={() => setDecision({ adjustment: a, kind: 'cancel' })} aria-label="Cancelar reajuste">
                <X />
              </Button>
            )}
          </div>
        )
      },
    },
  ]

  return (
    <div className="animate-in fade-in duration-300">
      <PageHeader title="Reajustes" description="Proposta com índice oficial, aprovação por outro usuário e aplicação no aluguel." />

      <Card className="mb-6">
        <CardHeader>
          <CardTitle className="flex items-center gap-2 text-base">
            <CalendarClock className="size-4" /> Aniversários nos próximos 30 dias
          </CardTitle>
        </CardHeader>
        <CardContent>
          {due.isPending ? (
            <LoadingBlock rows={2} />
          ) : due.error ? (
            <ErrorState error={due.error} onRetry={() => void due.refetch()} />
          ) : !due.data?.length ? (
            <p className="text-sm text-muted-foreground">Nenhum contrato com reajuste vencido ou próximo.</p>
          ) : (
            <ul className="divide-y rounded-md border">
              {due.data.map((d) => (
                <li key={d.contractId} className="flex flex-wrap items-center gap-3 px-3 py-2 text-sm">
                  <span className="min-w-0 flex-1">
                    <Link to={`/contratos/${d.contractId}`} className="font-medium hover:underline">
                      {d.contractCode}
                    </Link>{' '}
                    <span className="text-muted-foreground">
                      · {d.propertyCode} · {d.tenantName ?? '—'}
                    </span>
                    <span className="block text-xs text-muted-foreground">
                      {d.adjustmentIndexName} · {formatCurrency(d.currentRent)} · aniversário {formatDate(d.nextAdjustmentDate)}{' '}
                      <span className={d.daysUntil < 0 ? 'text-destructive' : ''}>
                        ({d.daysUntil < 0 ? `${-d.daysUntil} dia(s) em atraso` : d.daysUntil === 0 ? 'hoje' : `em ${d.daysUntil} dia(s)`})
                      </span>
                    </span>
                  </span>
                  {d.pendingStatus ? (
                    <AdjustmentStatusBadge status={d.pendingStatus} />
                  ) : (
                    canPropose && (
                      <Button size="sm" variant="outline" onClick={() => setTarget(d)}>
                        <FilePlus2 /> Propor
                      </Button>
                    )
                  )}
                </li>
              ))}
            </ul>
          )}
        </CardContent>
      </Card>

      <div className="mb-4 flex flex-col gap-3 sm:flex-row sm:items-center">
        <Select value={params.status ?? ALL} onValueChange={(v) => update({ situacao: v === ALL ? null : v })}>
          <SelectTrigger className="w-full sm:w-48" aria-label="Filtrar por situação">
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value={ALL}>Todas as situações</SelectItem>
            {ADJUSTMENT_STATUSES.map((s) => (
              <SelectItem key={s} value={s}>
                {ADJUSTMENT_STATUS_LABEL[s]}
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
        label="Reajustes"
        columns={columns}
        rows={adjustments.data?.items}
        getRowId={(a) => a.id}
        isPending={adjustments.isPending}
        isFetching={adjustments.isFetching}
        error={adjustments.error}
        onRetry={() => void adjustments.refetch()}
        pagination={
          adjustments.data && {
            page: adjustments.data.page,
            pageSize: adjustments.data.pageSize,
            totalCount: adjustments.data.totalCount,
            onPageChange: (page) => update({ page }),
          }
        }
        empty={<EmptyState title="Nenhum reajuste" description={params.status || contractId ? 'Ajuste os filtros.' : 'Proponha reajustes a partir dos aniversários de contrato.'} />}
      />

      {target && <ProposeAdjustmentDialog target={target} onClose={() => setTarget(null)} />}
      {proposeFor !== null && <ProposeFromContract contractId={proposeFor} onClose={() => update({ propor: null })} />}
      <ConfirmDialog
        open={decision?.kind === 'approve' || decision?.kind === 'apply'}
        onOpenChange={(o) => !o && setDecision(null)}
        title={decision?.kind === 'apply' ? 'Aplicar reajuste?' : 'Aprovar reajuste?'}
        description={
          decision &&
          (decision.kind === 'apply'
            ? `O aluguel de ${decision.adjustment.contractCode} passa de ${formatCurrency(decision.adjustment.previousRent)} para ${formatCurrency(decision.adjustment.newRent)} a partir de ${formatCompetence(decision.adjustment.effectiveCompetence)}. Cobranças já geradas não mudam.`
            : `${decision.adjustment.adjustmentIndexName} ${formatPercent(decision.adjustment.percent)} (${decision.adjustment.referencePeriod}). Fonte: ${decision.adjustment.source}`)
        }
        confirmLabel={decision?.kind === 'apply' ? 'Aplicar' : 'Aprovar'}
        onConfirm={async () => {
          if (decision) await run(decision, null)
        }}
      />
      <ReasonDialog
        open={decision?.kind === 'reject' || decision?.kind === 'cancel'}
        onOpenChange={(o) => !o && setDecision(null)}
        title={decision?.kind === 'reject' ? 'Rejeitar reajuste' : 'Cancelar reajuste'}
        label="Motivo"
        required
        confirmLabel={decision?.kind === 'reject' ? 'Rejeitar' : 'Cancelar reajuste'}
        destructive
        onConfirm={async (text) => {
          if (decision) await run(decision, text)
        }}
      />
    </div>
  )
}

/** Atalho "Propor reajuste" vindo do detalhe do contrato (?propor=id). */
function ProposeFromContract({ contractId, onClose }: { contractId: number; onClose: () => void }) {
  const contract = useContract(contractId)
  if (contract.isPending) return null
  if (contract.error || !contract.data)
    return (
      <Dialog open onOpenChange={(o) => !o && onClose()}>
        <DialogContent>
          <DialogTitle>Propor reajuste</DialogTitle>
          <ErrorState error={contract.error} onRetry={() => void contract.refetch()} />
        </DialogContent>
      </Dialog>
    )
  const c = contract.data
  return (
    <ProposeAdjustmentDialog
      target={{ contractId: c.id, contractCode: c.code, currentRent: c.currentRent, nextAdjustmentDate: c.nextAdjustmentDate, adjustmentIndexId: c.adjustmentIndexId }}
      onClose={onClose}
    />
  )
}
