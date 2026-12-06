import { DocumentsCard } from '@/features/documents/components/Documents'
import { ArrowLeft, ArrowRightLeft, BadgeCheck, CalendarPlus, ChevronDown, FilePlus2, FileSignature, Loader2, MoreHorizontal, Pencil } from 'lucide-react'
import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { toast } from 'sonner'
import { ConfirmDialog } from '@/components/feedback/ConfirmDialog'
import { EmptyState, ErrorState, LoadingBlock } from '@/components/feedback/States'
import { PageHeader } from '@/components/page/PageHeader'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuLabel, DropdownMenuSeparator, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { hasPermission, useSession } from '@/features/auth/hooks'
import { NegotiationStatusBadge, ProposalStatusBadge } from '@/features/commercial/components/badges'
import { ProposalFormDialog, ProposalStatusDialog } from '@/features/commercial/components/ProposalDialogs'
import { ReasonDialog } from '@/features/commercial/components/ReasonDialog'
import { VisitFormDialog } from '@/features/commercial/components/VisitFormDialog'
import { VisitList } from '@/features/commercial/components/VisitList'
import { useChangeNegotiationStatus, useConvertSale, useNegotiation } from '@/features/commercial/hooks'
import {
  isOpenNegotiation,
  isOpenProposal,
  NEGOTIATION_STATUS_LABEL,
  NEGOTIATION_TYPE_LABEL,
  negotiationTransitions,
  PAYMENT_METHOD_LABEL,
  PROPOSAL_STATUS_LABEL,
  proposalTransitions,
  type NegotiationDetail,
  type NegotiationStatus,
  type Proposal,
  type ProposalStatus,
} from '@/features/commercial/schemas'
import { OfferStatusBadge } from '@/features/properties/components/badges'
import { OFFER_PURPOSE_LABEL } from '@/features/shared/real-estate'
import { errorMessage } from '@/lib/errors'
import { formatCurrency, formatDate, formatDateTime } from '@/lib/format'

export function NegotiationDetailPage() {
  const id = Number(useParams().id)
  const negotiation = useNegotiation(id)
  if (negotiation.isPending) return <LoadingBlock rows={6} />
  if (negotiation.error || !negotiation.data) return <ErrorState error={negotiation.error} onRetry={() => void negotiation.refetch()} />
  return <NegotiationView n={negotiation.data} />
}

function NegotiationView({ n }: { n: NegotiationDetail }) {
  const { data: me } = useSession()
  const canWrite = hasPermission(me, 'negotiations.write')
  const canPropose = hasPermission(me, 'proposals.write')
  const canVisit = hasPermission(me, 'visits.write')
  const seesAll = hasPermission(me, 'records.all')
  const canCreateContract = hasPermission(me, 'rentals.contracts.write')
  const changeStatus = useChangeNegotiationStatus(n.id)
  const convert = useConvertSale(n.id)

  const [statusTarget, setStatusTarget] = useState<NegotiationStatus | null>(null)
  const [converting, setConverting] = useState(false)
  const [proposalForm, setProposalForm] = useState<{ proposal: Proposal | null } | null>(null)
  const [proposalStatus, setProposalStatus] = useState<{ proposal: Proposal; status: ProposalStatus } | null>(null)
  const [visiting, setVisiting] = useState(false)

  const open = isOpenNegotiation(n.status)
  const accepted = n.proposals.find((p) => p.status === 'Aceita')
  const canConvert = canWrite && open && !!accepted && n.type !== 'Locacao'

  const moveTo = async (to: NegotiationStatus) => {
    if (to !== 'EmAndamento') return setStatusTarget(to)
    try {
      await changeStatus.mutateAsync({ status: to, reason: null, version: n.version })
      toast.success(`Negociação: ${NEGOTIATION_STATUS_LABEL[to].toLowerCase()}.`)
    } catch (e) {
      toast.error(errorMessage(e))
    }
  }

  return (
    <div className="animate-in fade-in duration-300">
      <Button variant="ghost" size="sm" className="mb-2 -ml-2" asChild>
        <Link to="/negociacoes">
          <ArrowLeft /> Negociações
        </Link>
      </Button>
      <PageHeader
        title={`${n.code} · ${NEGOTIATION_TYPE_LABEL[n.type]}`}
        description={
          <span className="flex flex-wrap items-center gap-2">
            <NegotiationStatusBadge status={n.status} />
            <span>
              {n.clientName} · aberta em {formatDateTime(n.openedAt)}
              {n.closedAt && ` · encerrada em ${formatDateTime(n.closedAt)}`}
            </span>
          </span>
        }
        actions={
          canWrite &&
          open && (
            <>
              {negotiationTransitions(n.status).length > 0 && (
                <DropdownMenu>
                  <DropdownMenuTrigger asChild>
                    <Button variant="outline" disabled={changeStatus.isPending}>
                      {changeStatus.isPending ? <Loader2 className="animate-spin" /> : <ArrowRightLeft />} Situação
                    </Button>
                  </DropdownMenuTrigger>
                  <DropdownMenuContent align="end" className="w-48">
                    <DropdownMenuLabel>Mover para</DropdownMenuLabel>
                    {negotiationTransitions(n.status).map((s) => (
                      <DropdownMenuItem key={s} variant={s === 'EmAndamento' ? 'default' : 'destructive'} onSelect={() => void moveTo(s)}>
                        {NEGOTIATION_STATUS_LABEL[s]}
                      </DropdownMenuItem>
                    ))}
                  </DropdownMenuContent>
                </DropdownMenu>
              )}
              {n.type !== 'Locacao' && (
                <Button onClick={() => setConverting(true)} disabled={!canConvert} title={canConvert ? undefined : 'Exige uma proposta aceita.'}>
                  <BadgeCheck /> Converter em venda
                </Button>
              )}
            </>
          )
        }
      />
      {open && n.type === 'Locacao' && accepted && (
        <div className="mb-4 flex flex-wrap items-center gap-3 rounded-lg border border-dashed px-4 py-3 text-sm text-muted-foreground">
          <span className="flex-1">Proposta aceita. A negociação é ganha quando o contrato de locação for ativado.</span>
          {canCreateContract && (
            <Button size="sm" asChild>
              <Link to={`/contratos/novo?negociacao=${n.id}`}>
                <FileSignature /> Abrir contrato de locação
              </Link>
            </Button>
          )}
        </div>
      )}
      {n.status === 'Perdida' && n.lostReason && (
        <p className="mb-4 rounded-lg border border-destructive/30 bg-destructive/5 px-4 py-3 text-sm">Motivo da perda: {n.lostReason}</p>
      )}

      <div className="grid gap-6 lg:grid-cols-[minmax(0,1fr)_minmax(0,360px)]">
        <div className="space-y-6">
          <Card>
            <CardHeader className="flex flex-row items-center justify-between gap-2">
              <CardTitle>Propostas</CardTitle>
              {canPropose && open && (
                <Button size="sm" onClick={() => setProposalForm({ proposal: null })}>
                  <FilePlus2 /> Nova proposta
                </Button>
              )}
            </CardHeader>
            <CardContent>
              {n.proposals.length === 0 ? (
                <EmptyState title="Nenhuma proposta" description="Registre a primeira proposta do cliente." />
              ) : (
                <ul className="space-y-3">
                  {n.proposals.map((p) => (
                    <ProposalItem
                      key={p.id}
                      proposal={p}
                      canWrite={canPropose && open}
                      onEdit={() => setProposalForm({ proposal: p })}
                      onStatus={(status) => setProposalStatus({ proposal: p, status })}
                    />
                  ))}
                </ul>
              )}
            </CardContent>
          </Card>

          <section className="space-y-3" aria-labelledby="neg-visits">
            <div className="flex items-center justify-between gap-2">
              <h2 id="neg-visits" className="font-semibold">
                Visitas
              </h2>
              {canVisit && open && (
                <Button size="sm" variant="outline" onClick={() => setVisiting(true)}>
                  <CalendarPlus /> Agendar visita
                </Button>
              )}
            </div>
            {n.visits.length === 0 ? (
              <EmptyState title="Nenhuma visita" />
            ) : (
              <VisitList visits={n.visits} canWrite={canVisit} seesAll={seesAll} showNegotiation={false} />
            )}
          </section>

          <DocumentsCard target="Negociacao" targetId={n.id} description="Propostas assinadas, comprovantes e documentos das partes." />
        </div>

        <Card className="h-fit">
          <CardHeader>
            <CardTitle>Resumo</CardTitle>
          </CardHeader>
          <CardContent>
            <dl className="space-y-3 text-sm">
              <div>
                <dt className="text-muted-foreground">Imóvel</dt>
                <dd>
                  <span className="font-medium">{n.propertyCode}</span> · {n.propertyTitle}
                  {n.propertyAddress && <div className="text-xs text-muted-foreground">{n.propertyAddress}</div>}
                </dd>
              </div>
              <div>
                <dt className="text-muted-foreground">Oferta</dt>
                <dd className="flex flex-wrap items-center gap-2">
                  {OFFER_PURPOSE_LABEL[n.offerPurpose]} · {formatCurrency(n.offerPrice)} <OfferStatusBadge status={n.offerStatus} />
                </dd>
              </div>
              <div>
                <dt className="text-muted-foreground">Cliente</dt>
                <dd>{n.clientName}</dd>
              </div>
              <div>
                <dt className="text-muted-foreground">Corretor</dt>
                <dd>{n.brokerName}</dd>
              </div>
              {n.leadId && (
                <div>
                  <dt className="text-muted-foreground">Lead</dt>
                  <dd>
                    <Link to={`/leads/${n.leadId}`} className="hover:underline">
                      {n.leadName ?? `#${n.leadId}`}
                    </Link>
                  </dd>
                </div>
              )}
              <div>
                <dt className="text-muted-foreground">Valor pretendido</dt>
                <dd>{formatCurrency(n.targetAmount)}</dd>
              </div>
              {n.closedAmount !== null && (
                <div>
                  <dt className="text-muted-foreground">Valor fechado</dt>
                  <dd className="text-lg font-semibold text-success">{formatCurrency(n.closedAmount)}</dd>
                </div>
              )}
              {n.notes && (
                <div>
                  <dt className="text-muted-foreground">Observações</dt>
                  <dd className="whitespace-pre-line">{n.notes}</dd>
                </div>
              )}
            </dl>
          </CardContent>
        </Card>
      </div>

      {proposalForm && <ProposalFormDialog negotiationId={n.id} proposal={proposalForm.proposal} onClose={() => setProposalForm(null)} />}
      {proposalStatus && (
        <ProposalStatusDialog negotiationId={n.id} proposal={proposalStatus.proposal} status={proposalStatus.status} onClose={() => setProposalStatus(null)} />
      )}
      {visiting && (
        <VisitFormDialog
          fixedProperty={{ id: n.propertyId, label: `${n.propertyCode} · ${n.propertyTitle}` }}
          fixedClient={{ id: n.clientId, name: n.clientName }}
          negotiationId={n.id}
          leadId={n.leadId}
          seesAll={seesAll}
          onClose={() => setVisiting(false)}
        />
      )}
      <ReasonDialog
        open={statusTarget !== null}
        onOpenChange={(o) => !o && setStatusTarget(null)}
        title={statusTarget === 'Perdida' ? 'Marcar negociação como perdida?' : 'Cancelar negociação?'}
        description="Propostas em aberto serão canceladas."
        label={statusTarget === 'Perdida' ? 'Motivo da perda' : 'Motivo (opcional)'}
        required={statusTarget === 'Perdida'}
        confirmLabel={statusTarget ? NEGOTIATION_STATUS_LABEL[statusTarget] : ''}
        destructive
        onConfirm={async (reason) => {
          if (!statusTarget) return
          await changeStatus.mutateAsync({ status: statusTarget, reason, version: n.version })
          toast.success(`Negociação: ${NEGOTIATION_STATUS_LABEL[statusTarget].toLowerCase()}.`)
        }}
      />
      <ConfirmDialog
        open={converting}
        onOpenChange={setConverting}
        title="Converter em venda?"
        description={
          accepted
            ? `A negociação será concluída por ${formatCurrency(accepted.amount)}; a oferta do imóvel ${n.propertyCode} passa a Vendida e as demais negociações em aberto dela são encerradas como perdidas. Esta ação não pode ser desfeita.`
            : ''
        }
        confirmLabel="Converter em venda"
        onConfirm={async () => {
          await convert.mutateAsync(n.version)
          toast.success('Venda registrada.')
        }}
      />
    </div>
  )
}

function ProposalItem({
  proposal: p,
  canWrite,
  onEdit,
  onStatus,
}: {
  proposal: Proposal
  canWrite: boolean
  onEdit: () => void
  onStatus: (status: ProposalStatus) => void
}) {
  const [expanded, setExpanded] = useState(false)
  // Vencida mas ainda não consolidada: exibida como Expirada e sem ações (o servidor consolida ao alterar).
  const actionable = canWrite && isOpenProposal(p.effectiveStatus)
  return (
    <li className="rounded-lg border p-3">
      <div className="flex items-start justify-between gap-2">
        <div className="min-w-0 space-y-0.5">
          <div className="flex flex-wrap items-center gap-2">
            <span className="text-lg font-semibold tabular-nums">{formatCurrency(p.amount)}</span>
            <ProposalStatusBadge status={p.effectiveStatus} />
          </div>
          <div className="text-xs text-muted-foreground">
            {PAYMENT_METHOD_LABEL[p.paymentMethod]} · válida até {formatDate(p.validUntil)} · registrada em {formatDateTime(p.createdAt)}
          </div>
        </div>
        {actionable && (
          <DropdownMenu>
            <DropdownMenuTrigger asChild>
              <Button variant="ghost" size="icon-sm" aria-label={`Ações da proposta de ${formatCurrency(p.amount)}`}>
                <MoreHorizontal />
              </Button>
            </DropdownMenuTrigger>
            <DropdownMenuContent align="end" className="w-48">
              {p.status === 'Rascunho' && (
                <>
                  <DropdownMenuItem onSelect={onEdit}>
                    <Pencil /> Editar rascunho
                  </DropdownMenuItem>
                  <DropdownMenuSeparator />
                </>
              )}
              <DropdownMenuLabel>Marcar como</DropdownMenuLabel>
              {proposalTransitions(p.status).map((s) => (
                <DropdownMenuItem key={s} variant={s === 'Recusada' || s === 'Cancelada' ? 'destructive' : 'default'} onSelect={() => onStatus(s)}>
                  {PROPOSAL_STATUS_LABEL[s]}
                </DropdownMenuItem>
              ))}
            </DropdownMenuContent>
          </DropdownMenu>
        )}
      </div>
      {p.conditions && <p className="mt-2 rounded-md bg-muted/50 p-2 text-sm whitespace-pre-line">{p.conditions}</p>}
      <Button variant="ghost" size="sm" className="mt-1 -ml-2 h-7 text-xs" aria-expanded={expanded} onClick={() => setExpanded((e) => !e)}>
        <ChevronDown className={expanded ? 'rotate-180 transition-transform' : 'transition-transform'} /> Histórico ({p.events.length})
      </Button>
      {expanded && (
        <ol className="mt-1 space-y-1 border-l pl-3 text-xs">
          {p.events.map((e) => (
            <li key={e.id}>
              <span className="text-muted-foreground">{formatDateTime(e.createdAt)}</span> —{' '}
              {e.fromStatus ? `${PROPOSAL_STATUS_LABEL[e.fromStatus]} → ` : ''}
              {PROPOSAL_STATUS_LABEL[e.toStatus]}
              {e.amount !== null && ` · ${formatCurrency(e.amount)}`}
              {e.createdByName && ` · ${e.createdByName}`}
              {e.comment && <span className="block text-muted-foreground">“{e.comment}”</span>}
            </li>
          ))}
        </ol>
      )}
    </li>
  )
}
