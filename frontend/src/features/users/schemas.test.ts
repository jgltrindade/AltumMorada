import { describe, expect, it } from 'vitest'
import { emptyUserForm, formToRequest, makeUserFormSchema, userToForm, type UserDetail } from './schemas'

const BROKER_ID = 3

describe('makeUserFormSchema', () => {
  const schema = makeUserFormSchema(BROKER_ID)
  const valid = { ...emptyUserForm, name: 'Ana Souza', email: 'ana@altum.local', roleIds: [2] }

  it('aceita usuário sem perfil de corretor e sem CRECI', () => {
    expect(schema.safeParse(valid).success).toBe(true)
  })

  it('exige ao menos um perfil', () => {
    const result = schema.safeParse({ ...valid, roleIds: [] })
    expect(result.success).toBe(false)
    expect(result.error?.issues[0]?.path).toEqual(['roleIds'])
  })

  it('exige CRECI e UF para corretores (espelha o backend)', () => {
    const result = schema.safeParse({ ...valid, roleIds: [BROKER_ID] })
    expect(result.success).toBe(false)
    expect(result.error?.issues.map((i) => i.path[0]).sort()).toEqual(['creci', 'creciState'])
    expect(schema.safeParse({ ...valid, roleIds: [BROKER_ID], creci: '12345-F', creciState: 'SP' }).success).toBe(true)
  })

  it('rejeita e-mail inválido e UF fora da lista', () => {
    expect(schema.safeParse({ ...valid, email: 'ana' }).success).toBe(false)
    expect(schema.safeParse({ ...valid, creciState: 'XX' }).success).toBe(false)
  })
})

describe('conversões do formulário', () => {
  it('envia campos opcionais vazios como null e remove espaços', () => {
    expect(formToRequest({ ...emptyUserForm, name: '  Ana ', email: ' ana@altum.local ', phone: '  ', roleIds: [1] })).toEqual({
      name: 'Ana',
      email: 'ana@altum.local',
      phone: null,
      jobTitle: null,
      creci: null,
      creciState: null,
      roleIds: [1],
    })
  })

  it('preenche o formulário a partir do detalhe do usuário', () => {
    const user: UserDetail = {
      id: 7, name: 'Caio', email: 'caio@altum.local', phone: null, creci: '999', creciState: 'rj', jobTitle: 'Corretor',
      isActive: true, deactivatedAt: null, mustChangePassword: false, isLockedOut: false,
      roles: [{ id: 3, name: 'Corretor' }], lastLoginAt: null, createdAt: '2026-12-05T10:00:00Z', version: 4,
    }
    expect(userToForm(user)).toEqual({ name: 'Caio', email: 'caio@altum.local', phone: '', jobTitle: 'Corretor', creci: '999', creciState: 'RJ', roleIds: [3] })
  })
})
