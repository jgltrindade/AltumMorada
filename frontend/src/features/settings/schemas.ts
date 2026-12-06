import { z } from 'zod'
import { decimalPlaces, isValidCnpj, parseDecimal } from '@/lib/brazil'

/** Espelha Application/Settings/SettingsService.cs. */

export const companyProfileSchema = z.object({
  name: z.string(),
  legalName: z.string().nullable(),
  cnpj: z.string().nullable(),
  creci: z.string().nullable(),
  phone: z.string().nullable(),
  email: z.string().nullable(),
  address: z.string().nullable(),
})
export type CompanyProfile = z.infer<typeof companyProfileSchema>

const section = <T extends z.ZodType>(value: T) =>
  z.object({ value, updatedAt: z.string().nullable(), updatedByName: z.string().nullable() })

export const settingsSchema = z.object({
  company: section(companyProfileSchema),
  presence: section(z.object({ validityHours: z.number().int(), qrTtlMinutes: z.number().int(), publicBaseUrl: z.string().nullable() })),
  rentals: section(z.object({ lateFeePercent: z.number(), interestPercentMonthly: z.number() })),
  uploads: section(z.object({ maxImageMb: z.number().int(), maxDocumentMb: z.number().int(), maxImagesPerProperty: z.number().int() })),
})
export type Settings = z.infer<typeof settingsSchema>

/** Teto do servidor (o proxy aceita corpos de até 25 MB). */
export const MAX_UPLOAD_MB = 24
export const MAX_IMAGES_PER_PROPERTY = 40

function requiredInt(min: number, max: number, label: string) {
  return z.string().superRefine((v, ctx) => {
    const n = Number(v.trim())
    if (!v.trim() || !Number.isInteger(n) || n < min || n > max) ctx.addIssue({ code: 'custom', message: `${label}: inteiro entre ${min} e ${max}.` })
  })
}

function requiredPercent(label: string) {
  return z.string().superRefine((v, ctx) => {
    const n = parseDecimal(v)
    if (n === null || Number.isNaN(n)) ctx.addIssue({ code: 'custom', message: `Informe ${label}.` })
    else if (n < 0 || n > 100) ctx.addIssue({ code: 'custom', message: `${label} deve ficar entre 0% e 100%.` })
    else if (decimalPlaces(n) > 6) ctx.addIssue({ code: 'custom', message: 'Use no máximo 6 casas decimais.' })
  })
}

export const companyFormSchema = z.object({
  name: z.string().trim().min(1, 'Informe o nome da empresa.').max(150),
  legalName: z.string().trim().max(200),
  cnpj: z
    .string()
    .trim()
    .refine((v) => v === '' || isValidCnpj(v.replace(/\D/g, '')), 'CNPJ inválido.'),
  creci: z.string().trim().max(30),
  phone: z.string().trim().max(30),
  email: z
    .string()
    .trim()
    .max(200)
    .refine((v) => v === '' || z.email().safeParse(v).success, 'E-mail inválido.'),
  address: z.string().trim().max(300),
})
export type CompanyForm = z.infer<typeof companyFormSchema>

export const presenceFormSchema = z.object({
  validityHours: requiredInt(1, 24, 'Validade da presença'),
  qrTtlMinutes: requiredInt(1, 60, 'Validade do QR Code'),
  publicBaseUrl: z
    .string()
    .trim()
    .max(200)
    .refine((v) => {
      if (v === '') return true
      try {
        const url = new URL(v)
        return (url.protocol === 'http:' || url.protocol === 'https:') && !url.search && !url.hash
      } catch {
        return false
      }
    }, 'Informe uma URL http(s) completa, sem parâmetros (ex.: https://192.168.0.10).'),
})
export type PresenceForm = z.infer<typeof presenceFormSchema>

export const rentalsFormSchema = z.object({
  lateFeePercent: requiredPercent('a multa'),
  interestPercentMonthly: requiredPercent('os juros'),
})
export type RentalsForm = z.infer<typeof rentalsFormSchema>

export const uploadsFormSchema = z.object({
  maxImageMb: requiredInt(1, MAX_UPLOAD_MB, 'Limite por imagem (MB)'),
  maxDocumentMb: requiredInt(1, MAX_UPLOAD_MB, 'Limite por documento (MB)'),
  maxImagesPerProperty: requiredInt(1, MAX_IMAGES_PER_PROPERTY, 'Imagens por imóvel'),
})
export type UploadsForm = z.infer<typeof uploadsFormSchema>

const blankToNull = (v: string) => (v.trim() === '' ? null : v.trim())

export function companyToBody(f: CompanyForm, expectedUpdatedAt: string | null) {
  return {
    name: f.name.trim(),
    legalName: blankToNull(f.legalName),
    cnpj: blankToNull(f.cnpj.replace(/\D/g, '')),
    creci: blankToNull(f.creci),
    phone: blankToNull(f.phone),
    email: blankToNull(f.email),
    address: blankToNull(f.address),
    expectedUpdatedAt,
  }
}
