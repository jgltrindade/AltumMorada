import { z } from 'zod'
import { apiRequest } from '@/services/http'
import { permissionItemSchema, roleItemSchema, type PermissionItem, type RoleItem } from './schemas'

export async function listRoles(signal?: AbortSignal): Promise<RoleItem[]> {
  return z.array(roleItemSchema).parse(await apiRequest<unknown>('/api/roles', { signal }))
}

export async function listPermissions(signal?: AbortSignal): Promise<PermissionItem[]> {
  return z.array(permissionItemSchema).parse(await apiRequest<unknown>('/api/permissions', { signal }))
}

export async function updateRolePermissions(id: number, permissions: string[]): Promise<RoleItem> {
  return roleItemSchema.parse(await apiRequest<unknown>(`/api/roles/${id}/permissions`, { method: 'PUT', body: { permissions } }))
}
