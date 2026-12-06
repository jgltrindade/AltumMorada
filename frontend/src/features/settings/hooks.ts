import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import * as api from './api'

export const settingsKeys = {
  all: ['settings'] as const,
  company: ['settings', 'company'] as const,
}

export function useSettings() {
  return useQuery({ queryKey: settingsKeys.all, queryFn: ({ signal }) => api.getSettings(signal) })
}

/** Dados institucionais (qualquer usuário autenticado), usados em cabeçalhos de impressos. */
export function useCompanyProfile() {
  return useQuery({ queryKey: settingsKeys.company, queryFn: ({ signal }) => api.getCompanyProfile(signal), staleTime: 5 * 60_000 })
}

export function useUpdateSettings(section: api.SettingsSection) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (body: object) => api.updateSettings(section, body),
    onSuccess: (data) => {
      queryClient.setQueryData(settingsKeys.all, data)
      return queryClient.invalidateQueries({ queryKey: settingsKeys.company })
    },
  })
}
