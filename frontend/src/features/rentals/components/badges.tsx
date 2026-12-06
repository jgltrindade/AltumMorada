import { Badge } from '@/components/ui/badge'
import {
  ADJUSTMENT_STATUS_LABEL,
  CHARGE_STATUS_LABEL,
  CONTRACT_STATUS_LABEL,
  GUARANTEE_STATUS_LABEL,
  MAINTENANCE_PRIORITY_LABEL,
  MAINTENANCE_STATUS_LABEL,
  OCCURRENCE_STATUS_LABEL,
  TRANSFER_STATUS_LABEL,
  type AdjustmentStatus,
  type ChargeStatus,
  type ContractStatus,
  type GuaranteeStatus,
  type MaintenancePriority,
  type MaintenanceStatus,
  type OccurrenceStatus,
  type TransferStatus,
} from '../schemas'

const muted = 'bg-muted text-muted-foreground'
const info = 'bg-primary/10 text-primary'
const warn = 'bg-warning/15 text-foreground'
const ok = 'bg-success/10 text-success'
const bad = 'bg-destructive/10 text-destructive'

const contractStyle: Record<ContractStatus, string> = {
  EmElaboracao: muted,
  AguardandoAssinatura: warn,
  Ativo: ok,
  Suspenso: 'bg-secondary text-secondary-foreground',
  Encerrado: muted,
  Rescindido: bad,
}

export function ContractStatusBadge({ status }: { status: ContractStatus }) {
  return <Badge className={contractStyle[status]}>{CONTRACT_STATUS_LABEL[status]}</Badge>
}

const guaranteeStyle: Record<GuaranteeStatus, string> = { Vigente: ok, Vencida: warn, Devolvida: muted, Executada: bad, Cancelada: muted }

export function GuaranteeStatusBadge({ status }: { status: GuaranteeStatus }) {
  return <Badge className={guaranteeStyle[status]}>{GUARANTEE_STATUS_LABEL[status]}</Badge>
}

const chargeStyle: Record<ChargeStatus, string> = { Pendente: info, ParcialmentePaga: warn, Paga: ok, Cancelada: muted }

/** Cobrança em aberto e vencida aparece como "Em atraso" (vermelho = alerta/atraso). */
export function ChargeStatusBadge({ status, overdue = false }: { status: ChargeStatus; overdue?: boolean }) {
  if (overdue && (status === 'Pendente' || status === 'ParcialmentePaga'))
    return <Badge className={bad}>{status === 'Pendente' ? 'Em atraso' : 'Parcial em atraso'}</Badge>
  return <Badge className={chargeStyle[status]}>{CHARGE_STATUS_LABEL[status]}</Badge>
}

const adjustmentStyle: Record<AdjustmentStatus, string> = { Proposto: warn, Aprovado: info, Aplicado: ok, Rejeitado: bad, Cancelado: muted }

export function AdjustmentStatusBadge({ status }: { status: AdjustmentStatus }) {
  return <Badge className={adjustmentStyle[status]}>{ADJUSTMENT_STATUS_LABEL[status]}</Badge>
}

const transferStyle: Record<TransferStatus, string> = { Calculado: warn, Aprovado: info, Pago: ok, Cancelado: muted }

export function TransferStatusBadge({ status }: { status: TransferStatus }) {
  return <Badge className={transferStyle[status]}>{TRANSFER_STATUS_LABEL[status]}</Badge>
}

const occurrenceStyle: Record<OccurrenceStatus, string> = { Aberta: warn, Resolvida: ok, Cancelada: muted }

export function OccurrenceStatusBadge({ status }: { status: OccurrenceStatus }) {
  return <Badge className={occurrenceStyle[status]}>{OCCURRENCE_STATUS_LABEL[status]}</Badge>
}

const maintenanceStyle: Record<MaintenanceStatus, string> = {
  Aberta: info,
  EmAnalise: 'bg-secondary text-secondary-foreground',
  Aprovada: warn,
  EmExecucao: warn,
  Concluida: ok,
  Cancelada: muted,
}

export function MaintenanceStatusBadge({ status }: { status: MaintenanceStatus }) {
  return <Badge className={maintenanceStyle[status]}>{MAINTENANCE_STATUS_LABEL[status]}</Badge>
}

const priorityStyle: Record<MaintenancePriority, string> = { Baixa: muted, Media: info, Alta: warn, Urgente: bad }

export function MaintenancePriorityBadge({ priority }: { priority: MaintenancePriority }) {
  return <Badge className={priorityStyle[priority]}>{MAINTENANCE_PRIORITY_LABEL[priority]}</Badge>
}
