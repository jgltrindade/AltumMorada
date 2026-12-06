import { useQuery } from '@tanstack/react-query'
import { getDashboard } from './api'

export const dashboardKeys = { all: ['dashboard'] as const }

/** Indicadores do painel; atualiza ao voltar para a aba e a cada 2 minutos. */
export function useDashboard() {
  return useQuery({ queryKey: dashboardKeys.all, queryFn: ({ signal }) => getDashboard(signal), refetchInterval: 120_000 })
}
