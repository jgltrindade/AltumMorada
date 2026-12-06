import { z } from 'zod'

/** Espelha Application/Audit/AuditQueryService.cs. */

export const auditListItemSchema = z.object({
  id: z.number().int(),
  occurredAt: z.string(),
  userId: z.number().int().nullable(),
  userName: z.string().nullable(),
  action: z.string(),
  entityType: z.string(),
  entityId: z.string().nullable(),
  summary: z.string().nullable(),
  hasChanges: z.boolean(),
})
export type AuditListItem = z.infer<typeof auditListItemSchema>

export const auditDetailSchema = z.object({
  id: z.number().int(),
  occurredAt: z.string(),
  userId: z.number().int().nullable(),
  userName: z.string().nullable(),
  action: z.string(),
  entityType: z.string(),
  entityId: z.string().nullable(),
  summary: z.string().nullable(),
  changes: z.string().nullable(),
  ipAddress: z.string().nullable(),
  correlationId: z.string().nullable(),
})
export type AuditDetail = z.infer<typeof auditDetailSchema>

export const auditOptionsSchema = z.object({
  actions: z.array(z.string()),
  entityTypes: z.array(z.string()),
  users: z.array(z.object({ id: z.number().int(), name: z.string() })),
})
export type AuditOptions = z.infer<typeof auditOptionsSchema>

export interface AuditListParams {
  from: string | null
  to: string | null
  userId: number | null
  entityType: string | null
  entityId: string | null
  action: string | null
  search: string
  page: number
  pageSize: number
}

/** Rótulos das ações gravadas pelo backend (valores desconhecidos aparecem como vieram). */
const ACTION_LABEL: Record<string, string> = {
  Create: 'Cadastro',
  Update: 'Alteração',
  Delete: 'Exclusão',
  StatusChanged: 'Mudança de situação',
  PriceChanged: 'Mudança de preço',
  OwnersChanged: 'Proprietários alterados',
  BrokersChanged: 'Corretores alterados',
  ImageAdded: 'Imagem adicionada',
  ImageRemoved: 'Imagem removida',
  Login: 'Login',
  LoginFailed: 'Falha de login',
  Logout: 'Logout',
  RefreshTokenReuse: 'Reuso de sessão bloqueado',
  SessionRevoked: 'Sessão encerrada',
  PasswordChanged: 'Senha alterada',
  PasswordReset: 'Senha redefinida',
  UserActivated: 'Usuário ativado',
  UserDeactivated: 'Usuário desativado',
  RolePermissionsChanged: 'Permissões do perfil alteradas',
  SettingsChanged: 'Configurações alteradas',
  ClientLinked: 'Cliente vinculado',
  LeadAssigned: 'Lead atribuído',
  LeadDistributed: 'Lead distribuído pela roleta',
  PresenceConfirmed: 'Presença confirmada',
  VisitScheduled: 'Visita agendada',
  VisitRescheduled: 'Visita reagendada',
  ProposalCreated: 'Proposta registrada',
  ProposalStatusChanged: 'Situação da proposta alterada',
  SaleConverted: 'Venda concluída',
  RentalConverted: 'Locação convertida',
  ContractActivated: 'Contrato ativado',
  ContractTerminated: 'Contrato encerrado',
  ContractPartiesChanged: 'Partes do contrato alteradas',
  GuaranteeAdded: 'Garantia registrada',
  GuaranteeStatusChanged: 'Situação da garantia alterada',
  ChargeGenerated: 'Cobrança gerada',
  ChargeCancelled: 'Cobrança cancelada',
  ChargeItemAdded: 'Item de cobrança incluído',
  PaymentRegistered: 'Pagamento registrado',
  PaymentReversed: 'Pagamento estornado',
  AdjustmentProposed: 'Reajuste proposto',
  AdjustmentApproved: 'Reajuste aprovado',
  AdjustmentRejected: 'Reajuste rejeitado',
  AdjustmentApplied: 'Reajuste aplicado',
  AdjustmentCancelled: 'Reajuste cancelado',
  TransferCalculated: 'Repasse calculado',
  TransferApproved: 'Repasse aprovado',
  TransferPaid: 'Repasse pago',
  TransferCancelled: 'Repasse cancelado',
  TransferDeductionAdded: 'Dedução incluída no repasse',
  TransferDeductionRemoved: 'Dedução removida do repasse',
  DocumentAdded: 'Documento anexado',
  DocumentRemoved: 'Documento removido',
  DocumentDownloaded: 'Documento baixado',
}

const ENTITY_LABEL: Record<string, string> = {
  User: 'Usuário',
  Role: 'Perfil de acesso',
  SystemSetting: 'Configuração',
  Auth: 'Autenticação',
  Property: 'Imóvel',
  PropertyOffer: 'Oferta',
  Owner: 'Proprietário',
  Client: 'Cliente',
  Lead: 'Lead',
  BrokerPresence: 'Presença',
  Negotiation: 'Negociação',
  Proposal: 'Proposta',
  PropertyVisit: 'Visita',
  RentalContract: 'Contrato',
  RentalGuarantee: 'Garantia',
  RentalOccurrence: 'Ocorrência',
  RentalCharge: 'Cobrança',
  RentalPayment: 'Pagamento',
  RentalAdjustment: 'Reajuste',
  OwnerTransfer: 'Repasse',
  MaintenanceRequest: 'Manutenção',
  Document: 'Documento',
}

export const auditActionLabel = (action: string) => ACTION_LABEL[action] ?? action
export const auditEntityLabel = (entityType: string) => ENTITY_LABEL[entityType] ?? entityType

const ENTITY_ROUTE: Record<string, string> = {
  Property: '/imoveis',
  Client: '/clientes',
  Lead: '/leads',
  Negotiation: '/negociacoes',
  RentalContract: '/contratos',
  RentalCharge: '/cobrancas',
  OwnerTransfer: '/repasses',
  MaintenanceRequest: '/manutencoes',
}

/** Rota da tela do registro auditado, quando existe uma (a tela continua validando permissão e escopo). */
export function auditEntityRoute(entityType: string, entityId: string | null): string | null {
  const base = ENTITY_ROUTE[entityType]
  return base && entityId && /^\d+$/.test(entityId) ? `${base}/${entityId}` : null
}

/** JSON de alterações formatado para leitura; texto original se não for JSON válido. */
export function prettyChanges(changes: string | null): string | null {
  if (!changes) return null
  try {
    return JSON.stringify(JSON.parse(changes) as unknown, null, 2)
  } catch {
    return changes
  }
}
