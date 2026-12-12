import { describe, expect, it } from 'vitest'
import { navBadge, navigation, visibleNavigation } from './navigation'

describe('visibleNavigation', () => {
  it('mostra apenas itens permitidos e omite grupos vazios', () => {
    const groups = visibleNavigation([])
    expect(groups.map((g) => g.label)).toEqual(['Geral'])
  })

  it('exibe administração conforme as permissões', () => {
    const labels = visibleNavigation(['users.read']).flatMap((g) => g.items.map((i) => i.label))
    expect(labels).toEqual(['Início', 'Usuários'])
    const all = visibleNavigation(['users.read', 'roles.manage']).flatMap((g) => g.items.map((i) => i.label))
    expect(all).toContain('Perfis de acesso')
  })

  it('exibe cadastros conforme as permissões', () => {
    const groups = visibleNavigation(['properties.read', 'clients.read'])
    expect(groups.map((g) => g.label)).toEqual(['Geral', 'Cadastros'])
    expect(groups[1]?.items.map((i) => i.label)).toEqual(['Imóveis', 'Clientes'])
  })

  it('exibe locações e financeiro conforme as permissões (corretor vê contratos e cobranças, não repasses)', () => {
    const broker = visibleNavigation(['rentals.contracts.read', 'maintenance.read'])
    expect(broker.find((g) => g.label === 'Locações')?.items.map((i) => i.label)).toEqual(['Contratos', 'Manutenções'])
    expect(broker.find((g) => g.label === 'Financeiro')?.items.map((i) => i.label)).toEqual(['Cobranças', 'Reajustes'])
    const finance = visibleNavigation(['transfers.calculate'])
    expect(finance.map((g) => g.label)).toEqual(['Geral', 'Financeiro'])
    expect(finance[1]?.items.map((i) => i.label)).toEqual(['Repasses'])
  })

  it('exibe o comercial conforme as permissões (corretor sem leads não vê a roleta)', () => {
    const groups = visibleNavigation(['negotiations.read', 'visits.read'])
    expect(groups.find((g) => g.label === 'Comercial')?.items.map((i) => i.label)).toEqual(['Negociações', 'Visitas'])
    const leads = visibleNavigation(['leads.read']).find((g) => g.label === 'Comercial')
    expect(leads?.items.map((i) => i.label)).toEqual(['Leads', 'Roleta'])
  })

  it('exibe relatórios com qualquer permissão de relatório e a administração da Fase 7', () => {
    const broker = visibleNavigation(['reports.commercial'])
    expect(broker[0]?.items.map((i) => i.label)).toEqual(['Início', 'Relatórios'])
    expect(visibleNavigation(['reports.financial'])[0]?.items.map((i) => i.label)).toContain('Relatórios')
    const admin = visibleNavigation(['audit.read', 'settings.manage']).find((g) => g.label === 'Administração')
    expect(admin?.items.map((i) => i.label)).toEqual(['Auditoria', 'Configurações'])
  })
})

describe('navBadge', () => {
  const item = (label: string) => {
    const found = navigation.flatMap((g) => g.items).find((i) => i.label === label)
    if (!found) throw new Error(label)
    return found
  }

  it('soma os alertas do item e usa a severidade mais alta', () => {
    const alerts = [
      { code: 'transfers_to_approve', severity: 'info' as const, count: 8 },
      { code: 'transfers_to_pay', severity: 'info' as const, count: 3 },
      { code: 'contracts_expiring', severity: 'warning' as const, count: 1 },
      { code: 'guarantees_expired', severity: 'danger' as const, count: 2 },
    ]
    expect(navBadge(item('Repasses'), alerts)).toEqual({ count: 11, severity: 'info' })
    expect(navBadge(item('Contratos'), alerts)).toEqual({ count: 3, severity: 'danger' })
  })

  it('não mostra contador sem alertas ou em itens sem mapeamento', () => {
    expect(navBadge(item('Cobranças'), [])).toBeNull()
    expect(navBadge(item('Cobranças'), [{ code: 'charges_overdue', severity: 'danger', count: 0 }])).toBeNull()
    expect(navBadge(item('Imóveis'), [{ code: 'charges_overdue', severity: 'danger', count: 2 }])).toBeNull()
  })
})
