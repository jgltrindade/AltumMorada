import { describe, expect, it } from 'vitest'
import { changePasswordFormSchema, loginFormSchema } from './schemas'

describe('schemas de autenticação', () => {
  it('login exige e-mail válido e senha', () => {
    expect(loginFormSchema.safeParse({ email: 'x', password: '' }).success).toBe(false)
    expect(loginFormSchema.safeParse({ email: 'ana@altum.local', password: 'a' }).success).toBe(true)
  })

  it('nova senha segue a política do backend', () => {
    const base = { currentPassword: 'Antiga12345', confirmPassword: '' }
    const check = (newPassword: string) => changePasswordFormSchema.safeParse({ ...base, newPassword, confirmPassword: newPassword }).success
    expect(check('curta1')).toBe(false)
    expect(check('somenteletras')).toBe(false)
    expect(check('1234567890')).toBe(false)
    expect(check('Antiga12345')).toBe(false)
    expect(check('NovaSenha2026')).toBe(true)
  })

  it('confirmação precisa conferir', () => {
    const result = changePasswordFormSchema.safeParse({ currentPassword: 'a', newPassword: 'NovaSenha2026', confirmPassword: 'Outra2026xx' })
    expect(result.success).toBe(false)
  })
})
