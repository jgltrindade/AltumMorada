import { z } from 'zod'

/** Espelha Application/Roles/RoleService.cs. */
export const roleItemSchema = z.object({
  id: z.number(),
  name: z.string(),
  description: z.string().nullable(),
  isSystem: z.boolean(),
  userCount: z.number(),
  permissions: z.array(z.string()),
})
export type RoleItem = z.infer<typeof roleItemSchema>

export const permissionItemSchema = z.object({ code: z.string(), module: z.string(), description: z.string() })
export type PermissionItem = z.infer<typeof permissionItemSchema>

/** Perfil e permissões que o backend não deixa remover (RoleService.AdminLocked). */
export const ADMIN_ROLE_NAME = 'Administrador'
export const ADMIN_LOCKED_PERMISSIONS: readonly string[] = ['users.manage', 'roles.manage']

/** Permissões agrupadas por módulo, na ordem em que o backend as devolve. */
export function groupByModule(permissions: PermissionItem[]): { module: string; items: PermissionItem[] }[] {
  const groups = new Map<string, PermissionItem[]>()
  for (const p of permissions) {
    const list = groups.get(p.module) ?? []
    list.push(p)
    groups.set(p.module, list)
  }
  return [...groups].map(([module, items]) => ({ module, items }))
}
