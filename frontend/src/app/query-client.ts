import { QueryClient } from '@tanstack/react-query'
import { ApiError } from '@/services/http'

export const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      staleTime: 30_000,
      refetchOnWindowFocus: true,
      // Não repetir erros do cliente (4xx); repetir falhas de rede/servidor até 2 vezes.
      retry: (count, error) => !(error instanceof ApiError && error.status >= 400 && error.status < 500) && count < 2,
    },
    mutations: { retry: false },
  },
})
