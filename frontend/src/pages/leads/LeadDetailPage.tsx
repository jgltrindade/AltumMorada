import { ArrowLeft, ArrowRightLeft, CalendarPlus, Handshake, Loader2, MessageSquarePlus, Pencil, Trash2, UserCheck, UserPlus } from 'lucide-react'
import { useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { toast } from 'sonner'
import { ConfirmDialog } from '@/components/feedback/ConfirmDialog'
import { EmptyState, ErrorState, LoadingBlock } from '@/components/feedback/States'
import { PageHeader } from '@/components/page/PageHeader'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuLabel, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Textarea } from '@/components/ui/textarea'
import { hasPermission, useSession } from '@/features/auth/hooks'
import { LeadStageBadge, NegotiationStatusBadge } from '@/features/commercial/components/badges'
import { LeadFormDialog } from '@/features/commercial/components/LeadFormDialog'
import { NegotiationFormDialog } from '@/features/commercial/components/NegotiationFormDialog'
import { ReasonDialog } from '@/features/commercial/components/ReasonDialog'
import { VisitFormDialog } from '@/features/commercial/components/VisitFormDialog'
import { useAddLeadNote, useAssignLead, useChangeLeadStage, useClientMatches, useDeleteLead, useLead, useLinkLeadClient } from '@/features/commercial/hooks'
import {
  ASSIGNMENT_MODE_LABEL,
  DISTRIBUTION_TRIGGER_LABEL,
  isClosedStage,
  LEAD_INTEREST_LABEL,
  LEAD_NOTE_KIND_LABEL,
  LEAD_SOURCE_LABEL,
  LEAD_STAGE_LABEL,
  LEAD_STAGES,
  MANUAL_NOTE_KINDS,
  NEGOTIATION_TYPE_LABEL,
  type LeadDetail,
  type LeadNoteKind,
  type LeadStage,
} from '@/features/commercial/schemas'
import { useBrokers } from '@/features/properties/hooks'
import { errorMessage } from '@/lib/errors'
import { formatCurrency, formatDateTime } from '@/lib/format'
import { cn } from '@/lib/utils'

export function LeadDetailPage() {
  const id = Number(useParams().id)
  const lead = useLead(id)
  if (lead.isPending) return <LoadingBlock rows={6} />
  if (lead.error || !lead.data) return <ErrorState error={lead.error} onRetry={() => void lead.refetch()} />
  return <LeadView lead={lead.data} />
}

function LeadView({ lead }: { lead: LeadDetail }) {
  const { data: me } = useSession()
  const canWrite = hasPermission(me, 'leads.write')
  const canAssign = hasPermission(me, 'leads.assign')
  const seesAll = hasPermission(me, 'records.all')
  const canNegotiate = hasPermission(me, 'negotiations.write')
  const canVisit = hasPermission(me, 'visits.write')
  const navigate = useNavigate()

  const changeStage = useChangeLeadStage()
  const remove = useDeleteLead()
  const [editing, setEditing] = useState(false)
  const [losing, setLosing] = useState(false)
  const [deleting, setDeleting] = useState(false)
  const [negotiating, setNegotiating] = useState(false)
  const [visiting, setVisiting] = useState(false)

  const closed = isClosedStage(lead.stage)
  const canMove = (to: LeadStage) => canWrite && to !== lead.stage && (!closed || canAssign)

  const move = async (to: LeadStage) => {
    if (to === 'Perdido') return setLosing(true)
    try {
      await changeStage.mutateAsync({ id: lead.id, stage: to, lostReason: null, version: lead.version })
      toast.success(`Etapa: ${LEAD_STAGE_LABEL[to]}.`)
    } catch (e) {
      toast.error(errorMessage(e))
    }
  }

  return (
    <div className="animate-in fade-in duration-300">
      <Button variant="ghost" size="sm" className="mb-2 -ml-2" asChild>
        <Link to="/leads">
          <ArrowLeft /> Leads
        </Link>
      </Button>
      <PageHeader
        title={lead.name}
        description={
          <span className="flex flex-wrap items-center gap-2">
            <LeadStageBadge stage={lead.stage} />
            <span>
              {LEAD_SOURCE_LABEL[lead.source]} · {LEAD_INTEREST_LABEL[lead.interest]} · cadastrado em {formatDateTime(lead.createdAt)}
            </span>
          </span>
        }
        actions={
          canWrite && (
            <>
              <DropdownMenu>
                <DropdownMenuTrigger asChild>
                  <Button variant="outline" disabled={changeStage.isPending}>
                    {changeStage.isPending ? <Loader2 className="animate-spin" /> : <ArrowRightLeft />} Mover etapa
                  </Button>
                </DropdownMenuTrigger>
                <DropdownMenuContent align="end" className="w-48">
                  <DropdownMenuLabel>Mover para</DropdownMenuLabel>
                  {LEAD_STAGES.filter((s) => s !== lead.stage).map((s) => (
                    <DropdownMenuItem key={s} disabled={!canMove(s)} variant={s === 'Perdido' ? 'destructive' : 'default'} onSelect={() => void move(s)}>
                      {LEAD_STAGE_LABEL[s]}
                    </DropdownMenuItem>
                  ))}
                </DropdownMenuContent>
              </DropdownMenu>
              <Button variant="outline" onClick={() => setEditing(true)}>
                <Pencil /> Editar
              </Button>
              {canAssign && (
                <Button variant="outline" size="icon" aria-label="Excluir lead" onClick={() => setDeleting(true)}>
                  <Trash2 />
                </Button>
              )}
            </>
          )
        }
      />
      {closed && !canAssign && canWrite && (
        <p className="mb-4 rounded-lg border border-dashed px-4 py-3 text-sm text-muted-foreground">Lead encerrado: somente a gerência pode reabri-lo.</p>
      )}

      <div className="grid gap-6 lg:grid-cols-[minmax(0,1fr)_minmax(0,380px)]">
        <div className="space-y-6">
          <Card>
            <CardHeader>
              <CardTitle>Dados do lead</CardTitle>
            </CardHeader>
            <CardContent>
              <dl className="grid gap-x-6 gap-y-3 text-sm sm:grid-cols-2">
                <Item label="Telefone" value={lead.phone} />
                <Item label="E-mail" value={lead.email} />
                <Item label="Região de interesse" value={lead.desiredRegion} />
                <Item
                  label="Faixa de preço"
                  value={lead.priceMin !== null || lead.priceMax !== null ? `${formatCurrency(lead.priceMin)} a ${formatCurrency(lead.priceMax)}` : null}
                />
                <Item label="Imóvel de interesse" value={lead.propertyCode ? `${lead.propertyCode} · ${lead.propertyTitle ?? ''}` : null} />
                {lead.stage === 'Perdido' && <Item label="Motivo da perda" value={lead.lostReason} />}
              </dl>
            </CardContent>
          </Card>

          <NotesCard lead={lead} canWrite={canWrite} />
        </div>

        <div className="space-y-6">
          <ResponsibleCard lead={lead} canAssign={canAssign} />
          <ClientCard lead={lead} canLink={canWrite && hasPermission(me, 'clients.write')} />
          <Card>
            <CardHeader className="flex flex-row items-center justify-between gap-2">
              <CardTitle>Negociações</CardTitle>
              <div className="flex gap-1">
                {canVisit && lead.clientId && !closed && (
                  <Button size="sm" variant="outline" onClick={() => setVisiting(true)}>
                    <CalendarPlus /> Visita
                  </Button>
                )}
                {canNegotiate && lead.clientId && !closed && (
                  <Button size="sm" onClick={() => setNegotiating(true)}>
                    <Handshake /> Negociar
                  </Button>
                )}
              </div>
            </CardHeader>
            <CardContent>
              {!lead.clientId && <p className="mb-3 text-sm text-muted-foreground">Vincule um cliente para agendar visitas e abrir negociações.</p>}
              {lead.negotiations.length === 0 ? (
                <p className="text-sm text-muted-foreground">Nenhuma negociação.</p>
              ) : (
                <ul className="divide-y rounded-md border text-sm">
                  {lead.negotiations.map((n) => (
                    <li key={n.id} className="flex items-center justify-between gap-2 px-3 py-2">
                      <Link to={`/negociacoes/${n.id}`} className="font-medium hover:underline">
                        {n.code}
                      </Link>
                      <span className="text-muted-foreground">
                        {NEGOTIATION_TYPE_LABEL[n.type]} · {n.propertyCode}
                      </span>
                      <NegotiationStatusBadge status={n.status} />
                    </li>
                  ))}
                </ul>
              )}
            </CardContent>
          </Card>
        </div>
      </div>

      {editing && <LeadFormDialog lead={lead} canAssign={canAssign} onClose={() => setEditing(false)} />}
      {negotiating && lead.clientId && (
        <NegotiationFormDialog
          fixedClient={{ id: lead.clientId, name: lead.clientName ?? lead.name }}
          leadId={lead.id}
          interest={lead.interest}
          seesAll={seesAll}
          onClose={() => setNegotiating(false)}
          onCreated={(n) => void navigate(`/negociacoes/${n.id}`)}
        />
      )}
      {visiting && lead.clientId && (
        <VisitFormDialog fixedClient={{ id: lead.clientId, name: lead.clientName ?? lead.name }} leadId={lead.id} seesAll={seesAll} onClose={() => setVisiting(false)} />
      )}
      <ReasonDialog
        open={losing}
        onOpenChange={setLosing}
        title="Marcar lead como perdido?"
        label="Motivo da perda"
        required
        confirmLabel="Marcar como perdido"
        destructive
        onConfirm={async (reason) => {
          await changeStage.mutateAsync({ id: lead.id, stage: 'Perdido', lostReason: reason, version: lead.version })
          toast.success('Lead marcado como perdido.')
        }}
      />
      <ConfirmDialog
        open={deleting}
        onOpenChange={setDeleting}
        title={`Excluir ${lead.name}?`}
        description="O lead deixa de aparecer nas listas; o histórico é preservado. Leads com negociação em aberto não podem ser excluídos."
        confirmLabel="Excluir"
        destructive
        onConfirm={async () => {
          await remove.mutateAsync(lead.id)
          toast.success('Lead excluído.')
          void navigate('/leads')
        }}
      />
    </div>
  )
}

function Item({ label, value }: { label: string; value: string | null }) {
  return (
    <div>
      <dt className="text-muted-foreground">{label}</dt>
      <dd className="mt-0.5">{value || '—'}</dd>
    </div>
  )
}

function NotesCard({ lead, canWrite }: { lead: LeadDetail; canWrite: boolean }) {
  const add = useAddLeadNote(lead.id)
  const [kind, setKind] = useState<LeadNoteKind>('Nota')
  const [content, setContent] = useState('')
  const [error, setError] = useState<string | null>(null)

  const submit = async () => {
    if (!content.trim()) return setError('Escreva o conteúdo da nota.')
    setError(null)
    try {
      await add.mutateAsync({ kind, content: content.trim() })
      setContent('')
      toast.success('Registro adicionado ao histórico.')
    } catch (e) {
      setError(errorMessage(e))
    }
  }

  return (
    <Card>
      <CardHeader>
        <CardTitle>Histórico</CardTitle>
      </CardHeader>
      <CardContent className="space-y-4">
        {canWrite && (
          <div className="space-y-2 rounded-lg border p-3">
            <div className="flex flex-wrap items-center gap-2">
              <Select value={kind} onValueChange={(v) => setKind(v as LeadNoteKind)}>
                <SelectTrigger size="sm" className="w-36" aria-label="Tipo de registro">
                  <SelectValue />
                </SelectTrigger>
                <SelectContent>
                  {MANUAL_NOTE_KINDS.map((k) => (
                    <SelectItem key={k} value={k}>
                      {LEAD_NOTE_KIND_LABEL[k]}
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
              <span className="text-xs text-muted-foreground">{content.length}/2000</span>
            </div>
            <Textarea
              rows={3}
              maxLength={2000}
              value={content}
              placeholder="Registre ligações, mensagens e combinados com o cliente."
              aria-label="Conteúdo do registro"
              aria-invalid={error ? true : undefined}
              onChange={(e) => {
                setContent(e.target.value)
                setError(null)
              }}
            />
            {error && <p className="text-sm text-destructive">{error}</p>}
            <div className="flex justify-end">
              <Button size="sm" onClick={() => void submit()} disabled={add.isPending}>
                {add.isPending ? <Loader2 className="animate-spin" /> : <MessageSquarePlus />} Registrar
              </Button>
            </div>
          </div>
        )}
        {lead.notes.length === 0 ? (
          <EmptyState title="Sem registros" description="Notas, ligações e mudanças de etapa aparecem aqui." />
        ) : (
          <ol className="space-y-3">
            {lead.notes.map((n) => {
              const automatic = n.kind === 'MudancaEtapa' || n.kind === 'Atribuicao'
              return (
                <li key={n.id} className={cn('rounded-md border-l-2 py-1 pl-3', automatic ? 'border-muted-foreground/30' : 'border-primary')}>
                  <div className="flex flex-wrap items-center gap-2 text-xs text-muted-foreground">
                    <Badge variant={automatic ? 'outline' : 'secondary'}>{LEAD_NOTE_KIND_LABEL[n.kind]}</Badge>
                    <span>{formatDateTime(n.createdAt)}</span>
                    {n.createdByName && <span>· {n.createdByName}</span>}
                  </div>
                  <p className={cn('mt-1 text-sm whitespace-pre-line', automatic && 'text-muted-foreground')}>{n.content}</p>
                </li>
              )
            })}
          </ol>
        )}
      </CardContent>
    </Card>
  )
}

function ResponsibleCard({ lead, canAssign }: { lead: LeadDetail; canAssign: boolean }) {
  const brokers = useBrokers(canAssign)
  const assign = useAssignLead()
  const [target, setTarget] = useState('')

  const submit = async () => {
    try {
      await assign.mutateAsync({ id: lead.id, brokerId: Number(target), version: lead.version })
      setTarget('')
      toast.success('Responsável atualizado.')
    } catch (e) {
      toast.error(errorMessage(e))
    }
  }

  return (
    <Card>
      <CardHeader>
        <CardTitle>Responsável</CardTitle>
      </CardHeader>
      <CardContent className="space-y-3 text-sm">
        {lead.assignedBrokerName ? (
          <div>
            <div className="font-medium">{lead.assignedBrokerName}</div>
            <div className="text-xs text-muted-foreground">
              {lead.assignmentMode && ASSIGNMENT_MODE_LABEL[lead.assignmentMode]}
              {lead.assignedAt && ` · desde ${formatDateTime(lead.assignedAt)}`}
            </div>
          </div>
        ) : (
          <Badge variant="outline" className="border-warning">
            Aguardando distribuição
          </Badge>
        )}
        {lead.distribution && (
          <p className="text-xs text-muted-foreground">
            Roleta: {lead.distribution.brokerName} (posição {lead.distribution.queuePosition}) em {formatDateTime(lead.distribution.distributedAt)} ·{' '}
            {DISTRIBUTION_TRIGGER_LABEL[lead.distribution.trigger]}
          </p>
        )}
        {canAssign && (
          <div className="flex gap-2">
            <Select value={target} onValueChange={setTarget} disabled={brokers.isPending}>
              <SelectTrigger className="flex-1" aria-label="Novo responsável">
                <SelectValue placeholder="Atribuir a…" />
              </SelectTrigger>
              <SelectContent>
                {(brokers.data ?? [])
                  .filter((b) => b.id !== lead.assignedBrokerId)
                  .map((b) => (
                    <SelectItem key={b.id} value={String(b.id)}>
                      {b.name}
                    </SelectItem>
                  ))}
              </SelectContent>
            </Select>
            <Button variant="outline" onClick={() => void submit()} disabled={!target || assign.isPending}>
              {assign.isPending ? <Loader2 className="animate-spin" /> : <UserCheck />} Atribuir
            </Button>
          </div>
        )}
      </CardContent>
    </Card>
  )
}

function ClientCard({ lead, canLink }: { lead: LeadDetail; canLink: boolean }) {
  const matches = useClientMatches(lead.id, canLink && lead.clientId === null)
  const link = useLinkLeadClient(lead.id)
  const [confirmCreate, setConfirmCreate] = useState(false)

  const linkTo = async (clientId: number) => {
    try {
      await link.mutateAsync(clientId)
      toast.success('Cliente vinculado.')
    } catch (e) {
      toast.error(errorMessage(e))
    }
  }

  return (
    <Card>
      <CardHeader>
        <CardTitle>Cliente</CardTitle>
      </CardHeader>
      <CardContent className="space-y-3 text-sm">
        {lead.clientId ? (
          <Link to={`/clientes/${lead.clientId}`} className="font-medium hover:underline">
            {lead.clientName}
          </Link>
        ) : (
          <>
            <p className="text-muted-foreground">Nenhum cliente vinculado.</p>
            {canLink && (
              <>
                {matches.isPending ? (
                  <p className="text-xs text-muted-foreground">Procurando cadastros com o mesmo contato…</p>
                ) : matches.error ? (
                  <p className="text-xs text-destructive">{errorMessage(matches.error)}</p>
                ) : matches.data && matches.data.length > 0 ? (
                  <div className="space-y-2">
                    <p className="text-xs text-muted-foreground">Cadastros com o mesmo contato:</p>
                    <ul className="divide-y rounded-md border">
                      {matches.data.map((m) => (
                        <li key={m.id} className="flex items-center justify-between gap-2 px-3 py-2">
                          <span className="min-w-0">
                            <span className="block truncate font-medium">{m.name}</span>
                            <span className="text-xs text-muted-foreground">mesmo {m.matchedBy.join(' e ')}</span>
                          </span>
                          <Button size="sm" variant="outline" disabled={link.isPending} onClick={() => void linkTo(m.id)}>
                            Vincular
                          </Button>
                        </li>
                      ))}
                    </ul>
                  </div>
                ) : null}
                <Button size="sm" variant="outline" onClick={() => setConfirmCreate(true)} disabled={link.isPending}>
                  <UserPlus /> Cadastrar cliente com os dados do lead
                </Button>
              </>
            )}
          </>
        )}
      </CardContent>
      <ConfirmDialog
        open={confirmCreate}
        onOpenChange={setConfirmCreate}
        title="Cadastrar cliente a partir do lead?"
        description="Um cliente pessoa física será criado com nome, telefone e e-mail do lead. Complete o cadastro depois, se necessário."
        confirmLabel="Cadastrar e vincular"
        onConfirm={async () => {
          await link.mutateAsync(null)
          toast.success('Cliente cadastrado e vinculado.')
        }}
      />
    </Card>
  )
}
