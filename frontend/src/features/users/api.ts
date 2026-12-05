import { z } from 'zod'
import { sessionInfoSchema, type SessionInfo } from '@/features/auth/schemas'
import { pagedResultSchema, toQueryString, type PagedResult } from '@/lib/paging'
import { apiRequest } from '@/services/http'
import {
  userDetailSchema,
  userListItemSchema,
  userWithTemporaryPasswordSchema,
  type UserDetail,
  type UserListItem,
  type UserListParams,
  type UserRequestBody,
  type UserWithTemporaryPassword,
} from './schemas'

const userPageSchema = pagedResultSchema(userListItemSchema)

export async function listUsers(params: UserListParams, signal?: AbortSignal): Promise<PagedResult<UserListItem>> {
  const qs = toQueryString({
    search: params.search.trim(),
    isActive: params.status === 'all' ? undefined : params.status === 'active',
    roleId: params.roleId,
    page: params.page,
    pageSize: params.pageSize,
  })
  return userPageSchema.parse(await apiRequest<unknown>(`/api/users${qs}`, { signal }))
}

export async function getUser(id: number, signal?: AbortSignal): Promise<UserDetail> {
  return userDetailSchema.parse(await apiRequest<unknown>(`/api/users/${id}`, { signal }))
}

export async function createUser(body: UserRequestBody): Promise<UserWithTemporaryPassword> {
  return userWithTemporaryPasswordSchema.parse(await apiRequest<unknown>('/api/users', { method: 'POST', body }))
}

export async function updateUser(id: number, body: UserRequestBody & { version: number }): Promise<UserDetail> {
  return userDetailSchema.parse(await apiRequest<unknown>(`/api/users/${id}`, { method: 'PUT', body }))
}

export async function deactivateUser(id: number): Promise<UserDetail> {
  return userDetailSchema.parse(await apiRequest<unknown>(`/api/users/${id}/deactivate`, { method: 'POST' }))
}

export async function activateUser(id: number): Promise<UserDetail> {
  return userDetailSchema.parse(await apiRequest<unknown>(`/api/users/${id}/activate`, { method: 'POST' }))
}

export async function resetUserPassword(id: number): Promise<UserWithTemporaryPassword> {
  return userWithTemporaryPasswordSchema.parse(await apiRequest<unknown>(`/api/users/${id}/reset-password`, { method: 'POST' }))
}

export async function listUserSessions(id: number, signal?: AbortSignal): Promise<SessionInfo[]> {
  return z.array(sessionInfoSchema).parse(await apiRequest<unknown>(`/api/users/${id}/sessions`, { signal }))
}

export async function revokeUserSession(id: number, sessionId: string): Promise<void> {
  await apiRequest<unknown>(`/api/users/${id}/sessions/${encodeURIComponent(sessionId)}`, { method: 'DELETE' })
}
