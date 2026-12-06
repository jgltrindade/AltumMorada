import { z } from 'zod'

/** Espelha Application/Reports/DashboardService.cs (cada seção é nula sem a permissão correspondente). */

export const dashboardSchema = z.object({
  today: z.string(),
  properties: z
    .object({ total: z.number(), forSale: z.number(), forRent: z.number(), reserved: z.number(), sold: z.number(), rented: z.number() })
    .nullable(),
  leads: z.object({ receivedThisMonth: z.number(), open: z.number(), new: z.number(), unassigned: z.number().nullable() }).nullable(),
  negotiations: z.object({ open: z.number(), openProposals: z.number(), wonThisMonth: z.number() }).nullable(),
  rentals: z
    .object({
      activeContracts: z.number(),
      expiring30: z.number(),
      expiring60: z.number(),
      expiring90: z.number(),
      chargesDueSoon: z.number(),
      chargesDueSoonAmount: z.number(),
      overdueCharges: z.number(),
      overdueAmount: z.number(),
    })
    .nullable(),
  financial: z
    .object({ expectedThisMonth: z.number(), receivedThisMonth: z.number(), pendingTransfers: z.number(), pendingTransfersAmount: z.number() })
    .nullable(),
  upcomingVisits: z
    .array(
      z.object({
        id: z.number().int(),
        scheduledStart: z.string(),
        propertyCode: z.string(),
        propertyTitle: z.string(),
        clientName: z.string(),
        brokerName: z.string(),
      }),
    )
    .nullable(),
  recentActivity: z.array(
    z.object({
      id: z.number().int(),
      occurredAt: z.string(),
      userName: z.string().nullable(),
      action: z.string(),
      entityType: z.string(),
      entityId: z.string().nullable(),
      summary: z.string().nullable(),
    }),
  ),
  alerts: z.array(z.object({ code: z.string(), severity: z.enum(['danger', 'warning', 'info']), count: z.number().int() })),
})
export type Dashboard = z.infer<typeof dashboardSchema>
export type DashboardAlert = Dashboard['alerts'][number]

interface AlertText {
  text: (n: number) => string
  to: string
}

const plural = (n: number, one: string, many: string) => `${n} ${n === 1 ? one : many}`

/** Texto e destino de cada alerta (o backend envia só o código e a contagem). */
export const ALERTS: Record<string, AlertText> = {
  charges_overdue: { text: (n) => `${plural(n, 'cobrança', 'cobranças')} em atraso`, to: '/cobrancas?situacao=atraso' },
  guarantees_expired: { text: (n) => `${plural(n, 'garantia vencida', 'garantias vencidas')} em contratos ativos`, to: '/contratos' },
  leads_unassigned: { text: (n) => `${plural(n, 'lead', 'leads')} sem corretor`, to: '/leads' },
  contracts_expiring: { text: (n) => `${plural(n, 'contrato termina', 'contratos terminam')} em até 30 dias`, to: '/contratos' },
  adjustments_due: { text: (n) => `${plural(n, 'contrato', 'contratos')} com reajuste em até 30 dias sem proposta`, to: '/reajustes' },
  guarantees_expiring: { text: (n) => `${plural(n, 'garantia vence', 'garantias vencem')} em até 30 dias`, to: '/contratos' },
  maintenance_urgent: { text: (n) => `${plural(n, 'manutenção urgente ou de alta prioridade', 'manutenções urgentes ou de alta prioridade')} em aberto`, to: '/manutencoes' },
  adjustments_to_approve: { text: (n) => `${plural(n, 'reajuste aguarda', 'reajustes aguardam')} sua aprovação`, to: '/reajustes' },
  transfers_to_approve: { text: (n) => `${plural(n, 'repasse aguarda', 'repasses aguardam')} aprovação`, to: '/repasses' },
  transfers_to_pay: { text: (n) => `${plural(n, 'repasse aprovado aguarda', 'repasses aprovados aguardam')} pagamento`, to: '/repasses' },
}
