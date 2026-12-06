import { describe, expect, it } from 'vitest'
import { clientFormSchema, clientFormToRequest, duplicateProbe, emptyClientForm, newContact, newInterest, type ClientFormValues } from './schemas'

const form = (changes: Partial<ClientFormValues>): ClientFormValues => ({ ...emptyClientForm, name: 'Maria', contacts: [], ...changes })

describe('clientFormSchema', () => {
  it('documento é opcional, mas validado quando informado', () => {
    expect(clientFormSchema.safeParse(form({})).success).toBe(true)
    expect(clientFormSchema.safeParse(form({ document: '529.982.247-25' })).success).toBe(true)
    expect(clientFormSchema.safeParse(form({ document: '529.982.247-24' })).success).toBe(false)
    expect(clientFormSchema.safeParse(form({ personType: 'Juridica', document: '529.982.247-25' })).success).toBe(false)
  })

  it('valida contatos por tipo', () => {
    const contact = (type: 'Email' | 'WhatsApp', value: string) => form({ contacts: [{ ...newContact(type), value }] })
    expect(clientFormSchema.safeParse(contact('Email', 'maria@exemplo.com')).success).toBe(true)
    expect(clientFormSchema.safeParse(contact('Email', 'maria@')).success).toBe(false)
    expect(clientFormSchema.safeParse(contact('WhatsApp', '(41) 99999-0000')).success).toBe(true)
    expect(clientFormSchema.safeParse(contact('WhatsApp', '+55 41 99999-0000')).success).toBe(true)
    expect(clientFormSchema.safeParse(contact('WhatsApp', '9999-0000')).success).toBe(false)
  })

  it('preço máximo do interesse não pode ser menor que o mínimo', () => {
    const v = form({ interests: [{ ...newInterest(), priceMin: '500.000', priceMax: '400.000' }] })
    expect(clientFormSchema.safeParse(v).success).toBe(false)
  })
})

describe('clientFormToRequest', () => {
  it('normaliza documento, listas e campos opcionais', () => {
    const body = clientFormToRequest(
      form({ document: '529.982.247-25', interests: [{ ...newInterest(), cities: 'Curitiba, , Pinhais ', priceMax: '1.200,00', bedroomsMin: '2' }] }),
    )
    expect(body.document).toBe('52998224725')
    expect(body.tradeName).toBeNull()
    expect(body.interests[0]).toMatchObject({ cities: ['Curitiba', 'Pinhais'], districts: [], priceMin: null, priceMax: 1200, bedroomsMin: 2 })
  })
})

describe('duplicateProbe', () => {
  it('só consulta valores completos e válidos', () => {
    const probe = duplicateProbe(
      form({
        document: '529.982',
        contacts: [
          { ...newContact('Email'), value: 'Maria@Exemplo.com ' },
          { ...newContact('Email'), value: 'incompleto@' },
          { ...newContact('WhatsApp'), value: '(41) 99999-0000' },
          { ...newContact('Telefone'), value: '3333' },
        ],
      }),
    )
    expect(probe).toEqual({ document: '', emails: 'maria@exemplo.com', phones: '41999990000' })
    expect(duplicateProbe(form({ document: '529.982.247-25' })).document).toBe('52998224725')
  })
})
