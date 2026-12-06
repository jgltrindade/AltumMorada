import { Badge } from '@/components/ui/badge'
import {
  LEAD_STAGE_LABEL,
  NEGOTIATION_STATUS_LABEL,
  PROPOSAL_STATUS_LABEL,
  VISIT_STATUS_LABEL,
  type LeadStage,
  type NegotiationStatus,
  type ProposalStatus,
  type VisitStatus,
} from '../schemas'

const stageStyle: Record<LeadStage, string> = {
  Novo: 'bg-primary/10 text-primary',
  EmContato: 'bg-secondary text-secondary-foreground',
  VisitaAgendada: 'bg-warning/15 text-foreground',
  Proposta: 'bg-primary/15 text-primary',
  Ganho: 'bg-success/10 text-success',
  Perdido: 'bg-destructive/10 text-destructive',
}

export function LeadStageBadge({ stage }: { stage: LeadStage }) {
  return <Badge className={stageStyle[stage]}>{LEAD_STAGE_LABEL[stage]}</Badge>
}

const negotiationStyle: Record<NegotiationStatus, string> = {
  Aberta: 'bg-primary/10 text-primary',
  EmAndamento: 'bg-secondary text-secondary-foreground',
  Proposta: 'bg-warning/15 text-foreground',
  Ganha: 'bg-success/10 text-success',
  Perdida: 'bg-destructive/10 text-destructive',
  Cancelada: 'bg-muted text-muted-foreground',
}

export function NegotiationStatusBadge({ status }: { status: NegotiationStatus }) {
  return <Badge className={negotiationStyle[status]}>{NEGOTIATION_STATUS_LABEL[status]}</Badge>
}

const proposalStyle: Record<ProposalStatus, string> = {
  Rascunho: 'bg-muted text-muted-foreground',
  Enviada: 'bg-primary/10 text-primary',
  ContraProposta: 'bg-warning/15 text-foreground',
  Aceita: 'bg-success/10 text-success',
  Recusada: 'bg-destructive/10 text-destructive',
  Expirada: 'bg-muted text-muted-foreground',
  Cancelada: 'bg-muted text-muted-foreground line-through decoration-muted-foreground/40',
}

export function ProposalStatusBadge({ status }: { status: ProposalStatus }) {
  return <Badge className={proposalStyle[status]}>{PROPOSAL_STATUS_LABEL[status]}</Badge>
}

const visitStyle: Record<VisitStatus, string> = {
  Agendada: 'bg-primary/10 text-primary',
  Confirmada: 'bg-secondary text-secondary-foreground',
  Realizada: 'bg-success/10 text-success',
  Cancelada: 'bg-muted text-muted-foreground',
  NaoCompareceu: 'bg-destructive/10 text-destructive',
}

export function VisitStatusBadge({ status }: { status: VisitStatus }) {
  return <Badge className={visitStyle[status]}>{VISIT_STATUS_LABEL[status]}</Badge>
}
