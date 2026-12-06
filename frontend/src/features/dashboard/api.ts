import { apiRequest } from '@/services/http'
import { dashboardSchema, type Dashboard } from './schemas'

export async function getDashboard(signal?: AbortSignal): Promise<Dashboard> {
  return dashboardSchema.parse(await apiRequest<unknown>('/api/dashboard', { signal }))
}
