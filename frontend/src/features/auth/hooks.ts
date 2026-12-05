import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ApiError } from '@/services/http'
import * as authApi from './api'
import type { SessionUser } from './schemas'

export const authKeys = {
  me: ['auth', 'me'] as const,
  sessions: ['auth', 'sessions'] as const,
}

/** Sessão atual. `data === null` significa "não autenticado" (401), distinto de erro de rede. */
export function useSession() {
  return useQuery<SessionUser | null>({
    queryKey: authKeys.me,
    queryFn: async ({ signal }) => {
      try {
        return await authApi.fetchCurrentUser(signal)
      } catch (error) {
        if (error instanceof ApiError && error.status === 401) return null
        throw error
      }
    },
    staleTime: 60_000,
    retry: (count, error) => !(error instanceof ApiError && error.status > 0) && count < 2,
  })
}

export function hasPermission(user: SessionUser | null | undefined, permission: string): boolean {
  return !!user?.permissions.includes(permission)
}

export function useLogin() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ email, password }: { email: string; password: string }) => authApi.login(email, password),
    onSuccess: (user) => {
      queryClient.clear()
      queryClient.setQueryData(authKeys.me, user)
    },
  })
}

export function useLogout() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: authApi.logout,
    onSettled: () => {
      queryClient.clear()
      queryClient.setQueryData(authKeys.me, null)
    },
  })
}

export function useChangePassword() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ currentPassword, newPassword }: { currentPassword: string; newPassword: string }) =>
      authApi.changePassword(currentPassword, newPassword),
    onSuccess: (user) => {
      queryClient.setQueryData(authKeys.me, user)
      void queryClient.invalidateQueries({ queryKey: authKeys.sessions })
    },
  })
}

export function useSessions() {
  return useQuery({ queryKey: authKeys.sessions, queryFn: ({ signal }) => authApi.fetchSessions(signal) })
}

export function useRevokeSession() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: authApi.revokeSession,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: authKeys.sessions }),
  })
}
