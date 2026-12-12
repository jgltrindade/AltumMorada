import { BarChart3, Building2, ScrollText, Settings, CalendarClock, Contact, FileSignature, Handshake, House, KeyRound, Landmark, Receipt, ShieldCheck, Shuffle, Target, TrendingUp, Users, Wrench, type LucideIcon } from 'lucide-react'

export interface NavItem {
  label: string
  to: string
  icon: LucideIcon
  /** Permissão exigida para exibir o item (lista = qualquer uma delas). O backend continua sendo quem autoriza. */
  permission?: string | readonly string[]
  /** Marca o item como ativo apenas na rota exata. */
  end?: boolean
  /** Códigos de alerta do dashboard somados no contador do item (ver `ALERTS` em `features/dashboard/schemas.ts`). */
  alerts?: readonly string[]
}

export interface NavGroup {
  label: string
  items: NavItem[]
}

/**
 * Navegação principal. Somente módulos já implementados aparecem aqui (sem itens "em breve"):
 * cada fase acrescenta seus grupos (Imóveis, Comercial, Locações, Financeiro…).
 */
export const navigation: NavGroup[] = [
  {
    label: 'Geral',
    items: [
      { label: 'Início', to: '/', icon: House, end: true },
      { label: 'Relatórios', to: '/relatorios', icon: BarChart3, permission: ['reports.financial', 'reports.commercial'] },
    ],
  },
  {
    label: 'Cadastros',
    items: [
      { label: 'Imóveis', to: '/imoveis', icon: Building2, permission: 'properties.read' },
      { label: 'Proprietários', to: '/proprietarios', icon: KeyRound, permission: 'owners.read' },
      { label: 'Clientes', to: '/clientes', icon: Contact, permission: 'clients.read' },
    ],
  },
  {
    label: 'Comercial',
    items: [
      { label: 'Leads', to: '/leads', icon: Target, permission: 'leads.read', alerts: ['leads_unassigned'] },
      { label: 'Negociações', to: '/negociacoes', icon: Handshake, permission: 'negotiations.read' },
      { label: 'Visitas', to: '/visitas', icon: CalendarClock, permission: 'visits.read' },
      { label: 'Roleta', to: '/roleta', icon: Shuffle, permission: 'leads.read' },
    ],
  },
  {
    label: 'Locações',
    items: [
      { label: 'Contratos', to: '/contratos', icon: FileSignature, permission: 'rentals.contracts.read', alerts: ['contracts_expiring', 'guarantees_expiring', 'guarantees_expired'] },
      { label: 'Manutenções', to: '/manutencoes', icon: Wrench, permission: 'maintenance.read', alerts: ['maintenance_urgent'] },
    ],
  },
  {
    label: 'Financeiro',
    items: [
      { label: 'Cobranças', to: '/cobrancas', icon: Receipt, permission: 'rentals.contracts.read', alerts: ['charges_overdue'] },
      { label: 'Reajustes', to: '/reajustes', icon: TrendingUp, permission: 'rentals.contracts.read', alerts: ['adjustments_due', 'adjustments_to_approve'] },
      { label: 'Repasses', to: '/repasses', icon: Landmark, permission: 'transfers.calculate', alerts: ['transfers_to_approve', 'transfers_to_pay'] },
    ],
  },
  {
    label: 'Administração',
    items: [
      { label: 'Usuários', to: '/usuarios', icon: Users, permission: 'users.read' },
      { label: 'Perfis de acesso', to: '/perfis', icon: ShieldCheck, permission: 'roles.manage' },
      { label: 'Auditoria', to: '/auditoria', icon: ScrollText, permission: 'audit.read' },
      { label: 'Configurações', to: '/configuracoes', icon: Settings, permission: 'settings.manage' },
    ],
  },
]

function allowed(item: NavItem, permissions: readonly string[]): boolean {
  if (!item.permission) return true
  const required = typeof item.permission === 'string' ? [item.permission] : item.permission
  return required.some((p) => permissions.includes(p))
}

/** Grupos visíveis para o conjunto de permissões do usuário (grupos vazios são omitidos). */
export function visibleNavigation(permissions: readonly string[]): NavGroup[] {
  return navigation
    .map((group) => ({ ...group, items: group.items.filter((item) => allowed(item, permissions)) }))
    .filter((group) => group.items.length > 0)
}

export type AlertSeverity = 'danger' | 'warning' | 'info'

const SEVERITY_RANK: Record<AlertSeverity, number> = { info: 0, warning: 1, danger: 2 }

/** Contador do item no menu: soma dos alertas associados e a severidade mais alta entre eles (nulo quando zero). */
export function navBadge(
  item: NavItem,
  alerts: readonly { code: string; severity: AlertSeverity; count: number }[],
): { count: number; severity: AlertSeverity } | null {
  if (!item.alerts) return null
  let count = 0
  let severity: AlertSeverity = 'info'
  for (const alert of alerts) {
    if (!item.alerts.includes(alert.code) || alert.count <= 0) continue
    count += alert.count
    if (SEVERITY_RANK[alert.severity] > SEVERITY_RANK[severity]) severity = alert.severity
  }
  return count > 0 ? { count, severity } : null
}
