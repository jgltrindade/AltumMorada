import { apiRequest } from '@/services/http'
import { companyProfileSchema, settingsSchema, type CompanyProfile, type Settings } from './schemas'

export type SettingsSection = 'company' | 'presence' | 'rentals' | 'uploads'

export async function getSettings(signal?: AbortSignal): Promise<Settings> {
  return settingsSchema.parse(await apiRequest<unknown>('/api/settings', { signal }))
}

export async function getCompanyProfile(signal?: AbortSignal): Promise<CompanyProfile> {
  return companyProfileSchema.parse(await apiRequest<unknown>('/api/settings/company', { signal }))
}

export async function updateSettings(section: SettingsSection, body: object): Promise<Settings> {
  return settingsSchema.parse(await apiRequest<unknown>(`/api/settings/${section}`, { method: 'PUT', body }))
}
