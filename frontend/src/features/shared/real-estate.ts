import { z } from 'zod'

/** Espelha Domain/Properties/PropertyEnums.cs (enums trafegam como texto). */
export const PROPERTY_TYPES = ['Apartamento', 'Casa', 'Sobrado', 'Terreno', 'SalaComercial', 'LojaComercial', 'Galpao', 'Cobertura', 'Kitnet', 'Rural', 'Outro'] as const
export const propertyTypeSchema = z.enum(PROPERTY_TYPES)
export type PropertyType = z.infer<typeof propertyTypeSchema>
export const PROPERTY_TYPE_LABEL: Record<PropertyType, string> = {
  Apartamento: 'Apartamento', Casa: 'Casa', Sobrado: 'Sobrado', Terreno: 'Terreno', SalaComercial: 'Sala comercial',
  LojaComercial: 'Loja comercial', Galpao: 'Galpão', Cobertura: 'Cobertura', Kitnet: 'Kitnet', Rural: 'Rural', Outro: 'Outro',
}

export const PROPERTY_STATUSES = ['EmCaptacao', 'Ativo', 'Indisponivel', 'Inativo'] as const
export const propertyStatusSchema = z.enum(PROPERTY_STATUSES)
export type PropertyStatus = z.infer<typeof propertyStatusSchema>
export const PROPERTY_STATUS_LABEL: Record<PropertyStatus, string> = { EmCaptacao: 'Em captação', Ativo: 'Ativo', Indisponivel: 'Indisponível', Inativo: 'Inativo' }

/** Transições permitidas (Property.CanTransition). */
export const PROPERTY_TRANSITIONS: Record<PropertyStatus, PropertyStatus[]> = {
  EmCaptacao: ['Ativo', 'Inativo'],
  Ativo: ['Indisponivel', 'Inativo'],
  Indisponivel: ['Ativo', 'Inativo'],
  Inativo: ['EmCaptacao'],
}

export const offerPurposeSchema = z.enum(['Venda', 'Locacao'])
export type OfferPurpose = z.infer<typeof offerPurposeSchema>
export const OFFER_PURPOSE_LABEL: Record<OfferPurpose, string> = { Venda: 'Venda', Locacao: 'Locação' }

export const OFFER_STATUSES = ['Rascunho', 'Disponivel', 'Reservada', 'Suspensa', 'Vendida', 'Alugada', 'Encerrada'] as const
export const offerStatusSchema = z.enum(OFFER_STATUSES)
export type OfferStatus = z.infer<typeof offerStatusSchema>
export const OFFER_STATUS_LABEL: Record<OfferStatus, string> = {
  Rascunho: 'Rascunho', Disponivel: 'Disponível', Reservada: 'Reservada', Suspensa: 'Suspensa', Vendida: 'Vendida', Alugada: 'Alugada', Encerrada: 'Encerrada',
}
export const OPEN_OFFER_STATUSES: readonly OfferStatus[] = ['Rascunho', 'Disponivel', 'Reservada', 'Suspensa']

/** Transições de oferta (PropertyOffer.CanTransition); finalidade é conferida à parte. */
export function offerTransitions(status: OfferStatus, purpose: OfferPurpose): OfferStatus[] {
  const final: OfferStatus = purpose === 'Venda' ? 'Vendida' : 'Alugada'
  switch (status) {
    case 'Rascunho':
      return ['Disponivel', 'Encerrada']
    case 'Disponivel':
      return ['Reservada', 'Suspensa', final, 'Encerrada']
    case 'Reservada':
      return ['Disponivel', 'Suspensa', final, 'Encerrada']
    case 'Suspensa':
      return ['Disponivel', 'Encerrada']
    default:
      return []
  }
}

export const compositionSchema = z.enum(['SemProprietario', 'Pendente', 'Completa'])
export type Composition = z.infer<typeof compositionSchema>
export const COMPOSITION_LABEL: Record<Composition, string> = { SemProprietario: 'Sem proprietário', Pendente: 'Participação pendente', Completa: 'Composição completa' }

export const featureCategorySchema = z.enum(['Lazer', 'Seguranca', 'Infraestrutura', 'Interno', 'Outro'])
export type FeatureCategory = z.infer<typeof featureCategorySchema>
export const FEATURE_CATEGORY_LABEL: Record<FeatureCategory, string> = { Lazer: 'Lazer', Seguranca: 'Segurança', Infraestrutura: 'Infraestrutura', Interno: 'Interno', Outro: 'Outros' }

export const brokerRoleSchema = z.enum(['Captador', 'Responsavel'])
export type BrokerRole = z.infer<typeof brokerRoleSchema>
export const BROKER_ROLE_LABEL: Record<BrokerRole, string> = { Captador: 'Captador', Responsavel: 'Responsável' }
