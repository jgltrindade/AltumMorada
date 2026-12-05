import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { authKeys } from '@/features/auth/hooks'
import { roleKeys } from '@/features/roles/hooks'
import * as usersApi from './api'
import type { UserListParams, UserRequestBody } from './schemas'

export const userKeys = {
  all: ['users'] as const,
  list: (params: UserListParams) => ['users', 'list', params] as const,
  detail: (id: number) => ['users', 'detail', id] as const,
  sessions: (id: number) => ['users', 'sessions', id] as const,
}

export function useUsers(params: UserListParams) {
  return useQuery({
    queryKey: userKeys.list(params),
    queryFn: ({ signal }) => usersApi.listUsers(params, signal),
    placeholderData: keepPreviousData,
  })
}

export function useUser(id: number | null) {
  return useQuery({
    queryKey: userKeys.detail(id ?? 0),
    queryFn: ({ signal }) => usersApi.getUser(id ?? 0, signal),
    enabled: id !== null,
    staleTime: 0,
    // Dados de edição: não recarregar ao voltar o foco da janela (remontaria o formulário e perderia o que foi digitado).
    refetchOnWindowFocus: false,
  })
}

/** Após alterar usuários: listas, detalhes, contagem por perfil e a própria sessão (perfis do usuário logado). */
function useInvalidateUsers() {
  const queryClient = useQueryClient()
  return () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: userKeys.all }),
      queryClient.invalidateQueries({ queryKey: roleKeys.all }),
      queryClient.invalidateQueries({ queryKey: authKeys.me }),
    ])
}

export function useCreateUser() {
  const invalidate = useInvalidateUsers()
  return useMutation({ mutationFn: (body: UserRequestBody) => usersApi.createUser(body), onSuccess: invalidate })
}

export function useUpdateUser() {
  const invalidate = useInvalidateUsers()
  return useMutation({
    mutationFn: ({ id, body }: { id: number; body: UserRequestBody & { version: number } }) => usersApi.updateUser(id, body),
    onSuccess: invalidate,
  })
}

export function useSetUserActive() {
  const invalidate = useInvalidateUsers()
  return useMutation({
    mutationFn: ({ id, active }: { id: number; active: boolean }) => (active ? usersApi.activateUser(id) : usersApi.deactivateUser(id)),
    onSuccess: invalidate,
  })
}

export function useResetUserPassword() {
  const invalidate = useInvalidateUsers()
  return useMutation({ mutationFn: (id: number) => usersApi.resetUserPassword(id), onSuccess: invalidate })
}

export function useUserSessions(id: number | null) {
  return useQuery({
    queryKey: userKeys.sessions(id ?? 0),
    queryFn: ({ signal }) => usersApi.listUserSessions(id ?? 0, signal),
    enabled: id !== null,
    staleTime: 0,
  })
}

export function useRevokeUserSession() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ userId, sessionId }: { userId: number; sessionId: string }) => usersApi.revokeUserSession(userId, sessionId),
    onSuccess: (_, { userId }) => queryClient.invalidateQueries({ queryKey: userKeys.sessions(userId) }),
  })
}
