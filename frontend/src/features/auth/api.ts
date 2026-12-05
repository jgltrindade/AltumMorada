import { z } from 'zod'
import { apiRequest } from '@/services/http'
import { sessionInfoSchema, sessionUserSchema, type SessionUser, type SessionInfo } from './schemas'

export async function login(email: string, password: string): Promise<SessionUser> {
  const data = await apiRequest<unknown>('/api/auth/login', { method: 'POST', body: { email, password }, skipRefresh: true })
  return sessionUserSchema.parse(data)
}

export async function logout(): Promise<void> {
  await apiRequest<unknown>('/api/auth/logout', { method: 'POST', skipRefresh: true })
}

export async function fetchCurrentUser(signal?: AbortSignal): Promise<SessionUser> {
  return sessionUserSchema.parse(await apiRequest<unknown>('/api/auth/me', { signal }))
}

export async function changePassword(currentPassword: string, newPassword: string): Promise<SessionUser> {
  const data = await apiRequest<unknown>('/api/auth/change-password', { method: 'POST', body: { currentPassword, newPassword } })
  return sessionUserSchema.parse(data)
}

export async function fetchSessions(signal?: AbortSignal): Promise<SessionInfo[]> {
  return z.array(sessionInfoSchema).parse(await apiRequest<unknown>('/api/auth/sessions', { signal }))
}

export async function revokeSession(sessionId: string): Promise<void> {
  await apiRequest<unknown>(`/api/auth/sessions/${encodeURIComponent(sessionId)}`, { method: 'DELETE' })
}
