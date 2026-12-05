import { z } from 'zod'

/** Espelha Application/Users/UserDtos.cs. Datas são instantes UTC em ISO 8601. */
export const roleRefSchema = z.object({ id: z.number(), name: z.string() })

export const userListItemSchema = z.object({
  id: z.number(),
  name: z.string(),
  email: z.string(),
  phone: z.string().nullable(),
  creci: z.string().nullable(),
  creciState: z.string().nullable(),
  jobTitle: z.string().nullable(),
  isActive: z.boolean(),
  roles: z.array(z.string()),
  lastLoginAt: z.string().nullable(),
})
export type UserListItem = z.infer<typeof userListItemSchema>

export const userDetailSchema = z.object({
  id: z.number(),
  name: z.string(),
  email: z.string(),
  phone: z.string().nullable(),
  creci: z.string().nullable(),
  creciState: z.string().nullable(),
  jobTitle: z.string().nullable(),
  isActive: z.boolean(),
  deactivatedAt: z.string().nullable(),
  mustChangePassword: z.boolean(),
  isLockedOut: z.boolean(),
  roles: z.array(roleRefSchema),
  lastLoginAt: z.string().nullable(),
  createdAt: z.string(),
  version: z.number(),
})
export type UserDetail = z.infer<typeof userDetailSchema>

export const userWithTemporaryPasswordSchema = z.object({ user: userDetailSchema, temporaryPassword: z.string() })
export type UserWithTemporaryPassword = z.infer<typeof userWithTemporaryPasswordSchema>

export const BRAZIL_STATES = [
  'AC', 'AL', 'AP', 'AM', 'BA', 'CE', 'DF', 'ES', 'GO', 'MA', 'MT', 'MS', 'MG', 'PA',
  'PB', 'PR', 'PE', 'PI', 'RJ', 'RN', 'RS', 'RO', 'RR', 'SC', 'SP', 'SE', 'TO',
] as const

/** Nome do perfil de corretor (SystemRoles.Broker): exige CRECI e UF. */
export const BROKER_ROLE_NAME = 'Corretor'

/**
 * Formulário de usuário. Espelha os validadores do backend (UserValidators.cs + regra de CRECI do UserAdminService),
 * que continuam sendo a fonte da verdade.
 */
export function makeUserFormSchema(brokerRoleId: number | undefined) {
  return z
    .object({
      name: z.string().trim().min(1, 'Informe o nome.').max(150, 'Máximo de 150 caracteres.'),
      email: z.string().trim().min(1, 'Informe o e-mail.').max(200, 'Máximo de 200 caracteres.').email('E-mail inválido.'),
      phone: z.string().trim().max(30, 'Máximo de 30 caracteres.'),
      jobTitle: z.string().trim().max(100, 'Máximo de 100 caracteres.'),
      creci: z.string().trim().max(20, 'Máximo de 20 caracteres.'),
      creciState: z.union([z.enum(BRAZIL_STATES), z.literal('')]),
      roleIds: z.array(z.number()).min(1, 'Selecione ao menos um perfil.'),
    })
    .superRefine((v, ctx) => {
      if (brokerRoleId === undefined || !v.roleIds.includes(brokerRoleId)) return
      if (!v.creci) ctx.addIssue({ code: 'custom', path: ['creci'], message: 'CRECI é obrigatório para corretores.' })
      if (!v.creciState) ctx.addIssue({ code: 'custom', path: ['creciState'], message: 'Informe a UF.' })
    })
}
export type UserFormValues = z.input<ReturnType<typeof makeUserFormSchema>>

export const emptyUserForm: UserFormValues = { name: '', email: '', phone: '', jobTitle: '', creci: '', creciState: '', roleIds: [] }

export function userToForm(user: UserDetail): UserFormValues {
  const state = BRAZIL_STATES.find((s) => s === user.creciState?.toUpperCase()) ?? ''
  return {
    name: user.name,
    email: user.email,
    phone: user.phone ?? '',
    jobTitle: user.jobTitle ?? '',
    creci: user.creci ?? '',
    creciState: state,
    roleIds: user.roles.map((r) => r.id),
  }
}

export interface UserRequestBody {
  name: string
  email: string
  phone: string | null
  jobTitle: string | null
  creci: string | null
  creciState: string | null
  roleIds: number[]
}

/** Converte o formulário no corpo da API (campos opcionais vazios viram null). */
export function formToRequest(v: UserFormValues): UserRequestBody {
  const opt = (s: string) => (s.trim() ? s.trim() : null)
  return {
    name: v.name.trim(),
    email: v.email.trim(),
    phone: opt(v.phone),
    jobTitle: opt(v.jobTitle),
    creci: opt(v.creci),
    creciState: v.creciState || null,
    roleIds: v.roleIds,
  }
}

export type UserStatusFilter = 'all' | 'active' | 'inactive'

export interface UserListParams {
  search: string
  status: UserStatusFilter
  roleId: number | null
  page: number
  pageSize: number
}
