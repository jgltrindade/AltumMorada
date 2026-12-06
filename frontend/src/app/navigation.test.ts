import { describe, expect, it } from 'vitest'
import { visibleNavigation } from './navigation'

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

  it('exibe o comercial conforme as permissões (corretor sem leads não vê a roleta)', () => {
    const groups = visibleNavigation(['negotiations.read', 'visits.read'])
    expect(groups.find((g) => g.label === 'Comercial')?.items.map((i) => i.label)).toEqual(['Negociações', 'Visitas'])
    const leads = visibleNavigation(['leads.read']).find((g) => g.label === 'Comercial')
    expect(leads?.items.map((i) => i.label)).toEqual(['Leads', 'Roleta'])
  })
})
