import { z } from 'zod'

export const sessionUserSchema = z.object({
  id: z.number(),
  name: z.string(),
  email: z.string(),
  mustChangePassword: z.boolean(),
  roles: z.array(z.string()),
  permissions: z.array(z.string()),
})
export type SessionUser = z.infer<typeof sessionUserSchema>

export const sessionInfoSchema = z.object({
  sessionId: z.string(),
  startedAt: z.string(),
  lastActivityAt: z.string(),
  expiresAt: z.string(),
  userAgent: z.string().nullable(),
  ipAddress: z.string().nullable(),
  isCurrent: z.boolean(),
})
export type SessionInfo = z.infer<typeof sessionInfoSchema>

export const loginFormSchema = z.object({
  email: z.string().trim().min(1, 'Informe o e-mail.').email('E-mail inválido.'),
  password: z.string().min(1, 'Informe a senha.'),
})
export type LoginForm = z.infer<typeof loginFormSchema>

/** Espelha as regras do backend (User.MinPasswordLength = 10, letras e números). O backend continua validando. */
export const changePasswordFormSchema = z
  .object({
    currentPassword: z.string().min(1, 'Informe a senha atual.'),
    newPassword: z
      .string()
      .min(10, 'A senha deve ter ao menos 10 caracteres.')
      .max(128, 'A senha deve ter no máximo 128 caracteres.')
      .refine((v) => /\p{L}/u.test(v) && /\d/.test(v), 'A senha deve conter letras e números.'),
    confirmPassword: z.string().min(1, 'Confirme a nova senha.'),
  })
  .refine((v) => v.newPassword === v.confirmPassword, { message: 'As senhas não conferem.', path: ['confirmPassword'] })
  .refine((v) => v.newPassword !== v.currentPassword, { message: 'A nova senha deve ser diferente da atual.', path: ['newPassword'] })
export type ChangePasswordForm = z.infer<typeof changePasswordFormSchema>
