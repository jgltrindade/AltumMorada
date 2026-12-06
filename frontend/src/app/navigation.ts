import { Building2, Contact, House, KeyRound, ShieldCheck, Users, type LucideIcon } from 'lucide-react'

export interface NavItem {
  label: string
  to: string
  icon: LucideIcon
  /** Permissão exigida para exibir o item (o backend continua sendo quem autoriza). */
  permission?: string
  /** Marca o item como ativo apenas na rota exata. */
  end?: boolean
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
    items: [{ label: 'Início', to: '/', icon: House, end: true }],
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
    label: 'Administração',
    items: [
      { label: 'Usuários', to: '/usuarios', icon: Users, permission: 'users.read' },
      { label: 'Perfis de acesso', to: '/perfis', icon: ShieldCheck, permission: 'roles.manage' },
    ],
  },
]

/** Grupos visíveis para o conjunto de permissões do usuário (grupos vazios são omitidos). */
export function visibleNavigation(permissions: readonly string[]): NavGroup[] {
  return navigation
    .map((group) => ({ ...group, items: group.items.filter((item) => !item.permission || permissions.includes(item.permission)) }))
    .filter((group) => group.items.length > 0)
}
