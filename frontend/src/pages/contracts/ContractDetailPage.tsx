import { DocumentsCard, DocumentsDialogButton } from '@/features/documents/components/Documents'
import { ArrowLeft, Ban, CheckCircle2, ChevronDown, FilePlus2, Loader2, Pause, Pencil, Play, Plus, Send, ShieldPlus, Trash2, Undo2, Users } from 'lucide-react'
import { useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { toast } from 'sonner'
import { DataTable, type Column } from '@/components/data/DataTable'
import { ConfirmDialog } from '@/components/feedback/ConfirmDialog'
import { EmptyState, ErrorState, LoadingBlock } from '@/components/feedback/States'
import { PageHeader } from '@/components/page/PageHeader'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuLabel, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs'
import { hasPermission, useSession } from '@/features/auth/hooks'
import { ReasonDialog } from '@/features/commercial/components/ReasonDialog'
import { AdjustmentStatusBadge, ChargeStatusBadge, ContractStatusBadge, GuaranteeStatusBadge, MaintenanceStatusBadge, OccurrenceStatusBadge } from '@/features/rentals/components/badges'
import { ActivateContractDialog, GuaranteeDialog, OccurrenceDialog, PartiesDialog, TerminateContractDialog } from '@/features/rentals/components/ContractDialogs'
import {
  useAdjustments,
  useChangeGuaranteeStatus,
  useCharges,
  useCloseOccurrence,
  useContract,
  useDeleteContract,
  useMaintenanceList,
  useOccurrences,
  useTransitionContract,
} from '@/features/rentals/hooks'
import {
  ADJUSTMENT_STATUS_LABEL,
  formatCompetence,
  GUARANTEE_STATUS_LABEL,
  GUARANTEE_TYPE_LABEL,
  isTerminatedContract,
  OCCURRENCE_TYPE_LABEL,
  PARTY_ROLE_LABEL,
  type ChargeListItem,
  type ContractDetail,
  type GuaranteeStatus,
  type Occurrence,
} from '@/features/rentals/schemas'
import type { ContractTransition } from '@/features/rentals/api'
import { OFFER_STATUS_LABEL } from '@/features/shared/real-estate'
import { errorMessage } from '@/lib/errors'
import { formatCurrency, formatDate, formatDateTime, formatPercent } from '@/lib/format'

export function ContractDetailPage() {
  const id = Number(useParams().id)
  const contract = useContract(id)
  if (contract.isPending) return <LoadingBlock rows={8} />
  if (contract.error || !contract.data) return <ErrorState error={contract.error} onRetry={() => void contract.refetch()} />
  return <ContractView c={contract.data} />
}

type DialogState = 'activate' | 'terminate' | 'guarantee' | 'parties' | 'delete' | null

const TRANSITION_MESSAGE: Record<ContractTransition, string> = {
  'send-for-signature': 'enviado para assinatura',
  'back-to-draft': 'devolvido para elaboração',
  suspend: 'suspenso',
  resume: 'reativado',
}

function ContractView({ c }: { c: ContractDetail }) {
  const navigate = useNavigate()
  const { data: me } = useSession()
  const canWrite = hasPermission(me, 'rentals.contracts.write')
  const canActivate = hasPermission(me, 'rentals.contracts.activate')
  const canTerminate = hasPermission(me, 'rentals.contracts.terminate')
  const canPropose = hasPermission(me, 'rentals.adjustments.propose')
  const transition = useTransitionContract(c.id)
  const remove = useDeleteContract()
  const [dialog, setDialog] = useState<DialogState>(null)

  const terminated = isTerminatedContract(c.status)
  const run = async (action: ContractTransition) => {
    try {
      await transition.mutateAsync({ action, version: c.version })
      toast.success(`Contrato ${TRANSITION_MESSAGE[action]}.`)
    } catch (e) {
      toast.error(errorMessage(e))
    }
  }

  const landlords = c.parties.filter((p) => p.endDate === null && p.role === 'Locador')
  const others = c.parties.filter((p) => p.endDate === null && p.role !== 'Locador')
  const history = c.parties.filter((p) => p.endDate !== null)

  return (
    <div className="animate-in fade-in duration-300">
      <Button variant="ghost" size="sm" className="mb-2 -ml-2" asChild>
        <Link to="/contratos">
          <ArrowLeft /> Contratos
        </Link>
      </Button>
      <PageHeader
        title={`${c.code} · ${c.propertyCode}`}
        description={
          <span className="flex flex-wrap items-center gap-2">
            <ContractStatusBadge status={c.status} />
            <span>
              {c.propertyTitle} · corretor {c.brokerName}
            </span>
          </span>
        }
        actions={
          <>
            {c.status === 'EmElaboracao' && canWrite && (
              <>
                <Button variant="outline" asChild>
                  <Link to={`/contratos/${c.id}/editar`}>
                    <Pencil /> Editar
                  </Link>
                </Button>
                <Button variant="outline" onClick={() => setDialog('delete')}>
                  <Trash2 /> Excluir rascunho
                </Button>
                <Button onClick={() => void run('send-for-signature')} disabled={transition.isPending}>
                  {transition.isPending ? <Loader2 className="animate-spin" /> : <Send />} Enviar para assinatura
                </Button>
              </>
            )}
            {c.status === 'AguardandoAssinatura' && (
              <>
                {canWrite && (
                  <Button variant="outline" onClick={() => void run('back-to-draft')} disabled={transition.isPending}>
                    <Undo2 /> Voltar para elaboração
                  </Button>
                )}
                {canActivate && (
                  <Button onClick={() => setDialog('activate')}>
                    <CheckCircle2 /> Ativar contrato
                  </Button>
                )}
              </>
            )}
            {(c.status === 'Ativo' || c.status === 'Suspenso') && (canActivate || canTerminate || canPropose) && (
              <DropdownMenu>
                <DropdownMenuTrigger asChild>
                  <Button variant="outline" disabled={transition.isPending}>
                    {transition.isPending ? <Loader2 className="animate-spin" /> : <ChevronDown />} Ações
                  </Button>
                </DropdownMenuTrigger>
                <DropdownMenuContent align="end" className="w-56">
                  <DropdownMenuLabel>Contrato</DropdownMenuLabel>
                  {canPropose && c.status === 'Ativo' && !c.pendingAdjustmentId && (
                    <DropdownMenuItem onSelect={() => void navigate(`/reajustes?propor=${c.id}`)}>
                      <FilePlus2 /> Propor reajuste
                    </DropdownMenuItem>
                  )}
                  {canActivate && c.status === 'Ativo' && (
                    <DropdownMenuItem onSelect={() => void run('suspend')}>
                      <Pause /> Suspender
                    </DropdownMenuItem>
                  )}
                  {canActivate && c.status === 'Suspenso' && (
                    <DropdownMenuItem onSelect={() => void run('resume')}>
                      <Play /> Reativar
                    </DropdownMenuItem>
                  )}
                  {canTerminate && (
                    <DropdownMenuItem variant="destructive" onSelect={() => setDialog('terminate')}>
                      <Ban /> Encerrar ou rescindir
                    </DropdownMenuItem>
                  )}
                </DropdownMenuContent>
              </DropdownMenu>
            )}
          </>
        }
      />

      {terminated && (
        <p className="mb-4 rounded-lg border px-4 py-3 text-sm">
          {c.status === 'Rescindido' ? 'Rescindido' : 'Encerrado'} em {formatDate(c.terminatedAt)}
          {c.terminationReason ? ` · ${c.terminationReason}` : ''}
        </p>
      )}
      {c.pendingAdjustmentId && c.pendingAdjustmentStatus && (
        <p className="mb-4 flex flex-wrap items-center gap-2 rounded-lg border border-dashed px-4 py-3 text-sm">
          Reajuste pendente: <AdjustmentStatusBadge status={c.pendingAdjustmentStatus} />
          <Link to={`/reajustes?contrato=${c.id}`} className="text-primary hover:underline">
            ver reajustes
          </Link>
        </p>
      )}

      <div className="grid gap-4 lg:grid-cols-3">
        <Card className="lg:col-span-2">
          <CardHeader>
            <CardTitle className="text-base">Condições</CardTitle>
          </CardHeader>
          <CardContent>
            <dl className="grid gap-x-6 gap-y-3 text-sm sm:grid-cols-3">
              <Info label="Aluguel atual" value={formatCurrency(c.currentRent)} strong />
              <Info label="Aluguel inicial" value={formatCurrency(c.initialRent)} />
              <Info label="Vencimento" value={`Dia ${c.dueDay}`} />
              <Info label="Vigência" value={`${formatDate(c.startDate)} a ${formatDate(c.endDate)}`} />
              <Info label="Reajuste" value={`${c.adjustmentIndexName} · a cada ${c.adjustmentPeriodMonths} meses`} />
              <Info label="Próximo reajuste" value={formatDate(c.nextAdjustmentDate)} />
              <Info label="Multa / juros" value={`${formatPercent(c.lateFeePercent)} · ${formatPercent(c.interestPercentMonthly)} a.m.`} />
              <Info label="Taxa de administração" value={formatPercent(c.adminFeePercent)} />
              <Info label="Pró-rata no 1º mês" value={c.proRata ? 'Sim' : 'Não'} />
              <Info label="Condomínio na cobrança" value={c.tenantPaysCondo ? formatCurrency(c.condoAmount) : 'Não'} />
              <Info label="IPTU na cobrança" value={c.tenantPaysIptu ? formatCurrency(c.iptuMonthlyAmount) : 'Não'} />
              <Info label="Assinatura" value={c.signedAt ? formatDate(c.signedAt) : '—'} />
              <Info label="Endereço" value={c.propertyAddress} className="sm:col-span-2" />
              <Info
                label="Origem"
                value={
                  c.negotiationId ? (
                    <Link to={`/negociacoes/${c.negotiationId}`} className="text-primary hover:underline">
                      Negociação {c.negotiationCode}
                    </Link>
                  ) : c.offerStatus ? (
                    `Oferta (${OFFER_STATUS_LABEL[c.offerStatus].toLowerCase()})`
                  ) : (
                    '—'
                  )
                }
              />
              {c.notes && <Info label="Observações" value={c.notes} className="sm:col-span-3" />}
            </dl>
          </CardContent>
        </Card>

        <Card>
          <CardHeader>
            <CardTitle className="text-base">Financeiro</CardTitle>
          </CardHeader>
          <CardContent className="space-y-3 text-sm">
            <div className="flex justify-between">
              <span className="text-muted-foreground">Em aberto ({c.financial.openCharges})</span>
              <span className="font-medium tabular-nums">{formatCurrency(c.financial.openBalance)}</span>
            </div>
            <div className="flex justify-between">
              <span className="text-muted-foreground">Em atraso ({c.financial.overdueCharges})</span>
              <span className={c.financial.overdueBalance > 0 ? 'font-medium text-destructive tabular-nums' : 'tabular-nums'}>{formatCurrency(c.financial.overdueBalance)}</span>
            </div>
            <Button variant="outline" size="sm" className="w-full" asChild>
              <Link to={`/cobrancas?contrato=${c.id}`}>Ver cobranças do contrato</Link>
            </Button>
          </CardContent>
        </Card>

        <Card className="lg:col-span-2">
          <CardHeader className="flex flex-row items-center justify-between gap-2 space-y-0">
            <CardTitle className="text-base">Partes</CardTitle>
            {canWrite && !terminated && (
              <Button variant="outline" size="sm" onClick={() => setDialog('parties')}>
                <Users /> Alterar partes
              </Button>
            )}
          </CardHeader>
          <CardContent className="space-y-3 text-sm">
            {landlords.length + others.length === 0 ? (
              <EmptyState title="Sem partes" description="Informe locadores e locatários antes de enviar para assinatura." />
            ) : (
              <ul className="divide-y rounded-md border">
                {[...landlords, ...others].map((p) => (
                  <li key={p.id} className="flex flex-wrap items-center gap-2 px-3 py-2">
                    <span className="min-w-0 flex-1">
                      <span className="block truncate font-medium">{p.name}</span>
                      <span className="text-xs text-muted-foreground">
                        {PARTY_ROLE_LABEL[p.role]}
                        {p.isPrimary && p.role === 'Locatario' ? ' principal' : ''}
                        {p.documentMasked ? ` · ${p.documentMasked}` : ''}
                        {` · desde ${formatDate(p.startDate)}`}
                      </span>
                    </span>
                    {p.sharePercent !== null && <span className="tabular-nums">{formatPercent(p.sharePercent)}</span>}
                  </li>
                ))}
              </ul>
            )}
            {history.length > 0 && (
              <details className="text-xs text-muted-foreground">
                <summary className="cursor-pointer">Histórico de partes ({history.length})</summary>
                <ul className="mt-2 space-y-1">
                  {history.map((p) => (
                    <li key={p.id}>
                      {PARTY_ROLE_LABEL[p.role]} · {p.name} · {formatDate(p.startDate)} a {formatDate(p.endDate)}
                    </li>
                  ))}
                </ul>
              </details>
            )}
          </CardContent>
        </Card>

        <GuaranteesCard c={c} canWrite={canWrite && !terminated} onAdd={() => setDialog('guarantee')} />
      </div>

      <div className="mt-4">
        <DocumentsCard target="Contrato" targetId={c.id} defaultCategory="Contrato" description="Contrato assinado, aditivos, vistorias e laudos." />
      </div>

      <Tabs defaultValue="charges" className="mt-6">
        <TabsList>
          <TabsTrigger value="charges">Cobranças</TabsTrigger>
          <TabsTrigger value="occurrences">Ocorrências</TabsTrigger>
          <TabsTrigger value="adjustments">Reajustes</TabsTrigger>
          <TabsTrigger value="maintenance">Manutenções</TabsTrigger>
        </TabsList>
        <TabsContent value="charges">
          <ContractCharges contractId={c.id} />
        </TabsContent>
        <TabsContent value="occurrences">
          <ContractOccurrences contractId={c.id} />
        </TabsContent>
        <TabsContent value="adjustments">
          <ContractAdjustments contractId={c.id} />
        </TabsContent>
        <TabsContent value="maintenance">
          <ContractMaintenance contractId={c.id} />
        </TabsContent>
      </Tabs>

      {dialog === 'activate' && <ActivateContractDialog contract={c} onClose={() => setDialog(null)} />}
      {dialog === 'terminate' && <TerminateContractDialog contract={c} onClose={() => setDialog(null)} />}
      {dialog === 'guarantee' && <GuaranteeDialog contract={c} onClose={() => setDialog(null)} />}
      {dialog === 'parties' && <PartiesDialog contract={c} onClose={() => setDialog(null)} />}
      <ConfirmDialog
        open={dialog === 'delete'}
        onOpenChange={(o) => !o && setDialog(null)}
        title={`Excluir ${c.code}?`}
        description="O rascunho é removido. Contratos com ocorrências ou manutenções não podem ser excluídos."
        confirmLabel="Excluir rascunho"
        destructive
        onConfirm={async () => {
          await remove.mutateAsync(c.id)
          toast.success(`Rascunho ${c.code} excluído.`)
          void navigate('/contratos')
        }}
      />
    </div>
  )
}

function Info({ label, value, strong = false, className }: { label: string; value: React.ReactNode; strong?: boolean; className?: string }) {
  return (
    <div className={className}>
      <dt className="text-xs text-muted-foreground">{label}</dt>
      <dd className={strong ? 'text-base font-semibold tabular-nums' : ''}>{value}</dd>
    </div>
  )
}

const GUARANTEE_NEXT: GuaranteeStatus[] = ['Vencida', 'Devolvida', 'Executada', 'Cancelada']

function GuaranteesCard({ c, canWrite, onAdd }: { c: ContractDetail; canWrite: boolean; onAdd: () => void }) {
  const change = useChangeGuaranteeStatus(c.id)
  const move = async (guaranteeId: number, status: GuaranteeStatus) => {
    try {
      await change.mutateAsync({ guaranteeId, status, version: c.version })
      toast.success(`Garantia ${GUARANTEE_STATUS_LABEL[status].toLowerCase()}.`)
    } catch (e) {
      toast.error(errorMessage(e))
    }
  }
  return (
    <Card>
      <CardHeader className="flex flex-row items-center justify-between gap-2 space-y-0">
        <CardTitle className="text-base">Garantias</CardTitle>
        {canWrite && (
          <Button variant="outline" size="sm" onClick={onAdd}>
            <ShieldPlus /> Nova
          </Button>
        )}
      </CardHeader>
      <CardContent className="space-y-2 text-sm">
        {c.guarantees.length === 0 ? (
          <p className="text-muted-foreground">Nenhuma garantia registrada. A ativação exige garantia vigente ou "sem garantia".</p>
        ) : (
          c.guarantees.map((g) => (
            <div key={g.id} className="rounded-md border px-3 py-2">
              <div className="flex items-center justify-between gap-2">
                <span className="font-medium">{GUARANTEE_TYPE_LABEL[g.type]}</span>
                <GuaranteeStatusBadge status={g.status} />
              </div>
              <div className="text-xs text-muted-foreground">
                {g.amount !== null && `${formatCurrency(g.amount)} · `}
                {g.guarantorName && `${g.guarantorName} · `}
                {g.insurer && `${g.insurer}${g.policyNumber ? ` nº ${g.policyNumber}` : ''} · `}
                {formatDate(g.validFrom)}
                {g.validTo ? ` a ${formatDate(g.validTo)}` : ''}
              </div>
              {g.expiresSoon && g.status === 'Vigente' && <p className="mt-1 text-xs text-destructive">Vence nos próximos 30 dias.</p>}
              <DocumentsDialogButton
                target="Garantia"
                targetId={g.id}
                defaultCategory="Apolice"
                label="Anexos"
                dialogTitle={`Anexos da garantia · ${GUARANTEE_TYPE_LABEL[g.type]}`}
              />
              {canWrite && g.status === 'Vigente' && (
                <DropdownMenu>
                  <DropdownMenuTrigger asChild>
                    <Button variant="ghost" size="sm" className="mt-1 -ml-2 h-7" disabled={change.isPending}>
                      Mudar situação <ChevronDown />
                    </Button>
                  </DropdownMenuTrigger>
                  <DropdownMenuContent align="start">
                    {GUARANTEE_NEXT.map((s) => (
                      <DropdownMenuItem key={s} onSelect={() => void move(g.id, s)}>
                        {GUARANTEE_STATUS_LABEL[s]}
                      </DropdownMenuItem>
                    ))}
                  </DropdownMenuContent>
                </DropdownMenu>
              )}
            </div>
          ))
        )}
      </CardContent>
    </Card>
  )
}

function ContractCharges({ contractId }: { contractId: number }) {
  const [page, setPage] = useState(1)
  const charges = useCharges({ search: '', status: null, contractId, competence: null, overdueOnly: false, openOnly: false, page, pageSize: 12 })
  const columns: Column<ChargeListItem>[] = [
    {
      id: 'competence',
      header: 'Competência',
      cell: (ch) => (
        <Link to={`/cobrancas/${ch.id}`} className="font-medium hover:underline">
          {formatCompetence(ch.competence)}
        </Link>
      ),
    },
    { id: 'due', header: 'Vencimento', cell: (ch) => formatDate(ch.dueDate) },
    { id: 'status', header: 'Situação', cell: (ch) => <ChargeStatusBadge status={ch.status} overdue={ch.isOverdue} /> },
    { id: 'total', header: 'Total', className: 'tabular-nums', cell: (ch) => formatCurrency(ch.totalAmount) },
    { id: 'balance', header: 'Saldo', className: 'hidden sm:table-cell tabular-nums', cell: (ch) => formatCurrency(ch.balance) },
  ]
  return (
    <DataTable
      label="Cobranças do contrato"
      columns={columns}
      rows={charges.data?.items}
      getRowId={(ch) => ch.id}
      isPending={charges.isPending}
      isFetching={charges.isFetching}
      error={charges.error}
      onRetry={() => void charges.refetch()}
      pagination={charges.data && { page: charges.data.page, pageSize: charges.data.pageSize, totalCount: charges.data.totalCount, onPageChange: setPage }}
      empty={<EmptyState title="Nenhuma cobrança gerada" description="As cobranças mensais são geradas em Financeiro › Cobranças." />}
    />
  )
}

function ContractOccurrences({ contractId }: { contractId: number }) {
  const { data: me } = useSession()
  const canWrite = hasPermission(me, 'occurrences.write')
  const occurrences = useOccurrences(contractId, hasPermission(me, 'occurrences.read'))
  const close = useCloseOccurrence(contractId)
  const [editing, setEditing] = useState<{ occurrence: Occurrence | null } | null>(null)
  const [closing, setClosing] = useState<{ occurrence: Occurrence; status: 'Resolvida' | 'Cancelada' } | null>(null)

  if (!hasPermission(me, 'occurrences.read')) return <EmptyState title="Sem acesso às ocorrências" />
  return (
    <div className="space-y-3">
      {canWrite && (
        <div className="flex justify-end">
          <Button size="sm" onClick={() => setEditing({ occurrence: null })}>
            <Plus /> Nova ocorrência
          </Button>
        </div>
      )}
      {occurrences.isPending ? (
        <LoadingBlock rows={3} />
      ) : occurrences.error ? (
        <ErrorState error={occurrences.error} onRetry={() => void occurrences.refetch()} />
      ) : !occurrences.data?.length ? (
        <EmptyState title="Nenhuma ocorrência" description="Registre notificações, reclamações, vistorias e acordos." />
      ) : (
        <ul className="space-y-2">
          {occurrences.data.map((o) => (
            <li key={o.id} className="rounded-md border px-4 py-3 text-sm">
              <div className="flex flex-wrap items-center gap-2">
                <span className="font-medium">{OCCURRENCE_TYPE_LABEL[o.type]}</span>
                <OccurrenceStatusBadge status={o.status} />
                <span className="text-xs text-muted-foreground">
                  {formatDate(o.occurredOn)} · {o.createdByName ?? 'Sistema'}
                </span>
                {canWrite && o.status === 'Aberta' && (
                  <span className="ml-auto flex gap-1">
                    <Button variant="ghost" size="sm" onClick={() => setEditing({ occurrence: o })}>
                      Editar
                    </Button>
                    <Button variant="ghost" size="sm" onClick={() => setClosing({ occurrence: o, status: 'Resolvida' })}>
                      Resolver
                    </Button>
                    <Button variant="ghost" size="sm" className="text-destructive" onClick={() => setClosing({ occurrence: o, status: 'Cancelada' })}>
                      Cancelar
                    </Button>
                  </span>
                )}
              </div>
              <p className="mt-1 whitespace-pre-line">{o.description}</p>
              {o.resolution && <p className="mt-1 text-xs text-muted-foreground">Desfecho: {o.resolution}</p>}
            </li>
          ))}
        </ul>
      )}
      {editing && <OccurrenceDialog contractId={contractId} occurrence={editing.occurrence} onClose={() => setEditing(null)} />}
      <ReasonDialog
        open={closing !== null}
        onOpenChange={(o) => !o && setClosing(null)}
        title={closing?.status === 'Cancelada' ? 'Cancelar ocorrência' : 'Resolver ocorrência'}
        label={closing?.status === 'Cancelada' ? 'Motivo' : 'Desfecho'}
        maxLength={1000}
        confirmLabel={closing?.status === 'Cancelada' ? 'Cancelar ocorrência' : 'Marcar como resolvida'}
        destructive={closing?.status === 'Cancelada'}
        onConfirm={async (text) => {
          if (!closing) return
          await close.mutateAsync({ id: closing.occurrence.id, status: closing.status, resolution: text, version: closing.occurrence.version })
          toast.success(closing.status === 'Cancelada' ? 'Ocorrência cancelada.' : 'Ocorrência resolvida.')
        }}
      />
    </div>
  )
}

function ContractAdjustments({ contractId }: { contractId: number }) {
  const adjustments = useAdjustments({ contractId, status: null, page: 1, pageSize: 50 })
  if (adjustments.isPending) return <LoadingBlock rows={3} />
  if (adjustments.error) return <ErrorState error={adjustments.error} onRetry={() => void adjustments.refetch()} />
  if (!adjustments.data?.items.length) return <EmptyState title="Nenhum reajuste" description="Reajustes são propostos e aprovados em Financeiro › Reajustes." />
  return (
    <ul className="space-y-2">
      {adjustments.data.items.map((a) => (
        <li key={a.id} className="flex flex-wrap items-center gap-2 rounded-md border px-4 py-3 text-sm">
          <AdjustmentStatusBadge status={a.status} />
          <span className="font-medium">
            {a.adjustmentIndexName} {formatPercent(a.percent)} · {formatCurrency(a.previousRent)} → {formatCurrency(a.newRent)}
          </span>
          <span className="text-xs text-muted-foreground">
            a partir de {formatCompetence(a.effectiveCompetence)} · {ADJUSTMENT_STATUS_LABEL[a.status].toLowerCase()} · proposto por {a.proposedByName} em {formatDateTime(a.proposedAt)}
          </span>
        </li>
      ))}
    </ul>
  )
}

function ContractMaintenance({ contractId }: { contractId: number }) {
  const { data: me } = useSession()
  const allowed = hasPermission(me, 'maintenance.read')
  const list = useMaintenanceList({ search: '', status: null, priority: null, contractId, openOnly: false, page: 1, pageSize: 50 }, allowed)
  if (!allowed) return <EmptyState title="Sem acesso às manutenções" />
  if (list.isPending) return <LoadingBlock rows={3} />
  if (list.error) return <ErrorState error={list.error} onRetry={() => void list.refetch()} />
  if (!list.data?.items.length) return <EmptyState title="Nenhuma manutenção" description="Solicitações de manutenção vinculadas a este contrato aparecem aqui." />
  return (
    <ul className="space-y-2">
      {list.data.items.map((m) => (
        <li key={m.id} className="flex flex-wrap items-center gap-2 rounded-md border px-4 py-3 text-sm">
          <Link to={`/manutencoes/${m.id}`} className="font-medium hover:underline">
            {m.code}
          </Link>
          <span className="min-w-0 flex-1 truncate">{m.title}</span>
          <MaintenanceStatusBadge status={m.status} />
          {m.costAmount !== null && <span className="tabular-nums">{formatCurrency(m.costAmount)}</span>}
        </li>
      ))}
    </ul>
  )
}
