import { PageHeader } from '@/components/page/PageHeader'
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs'
import { hasPermission, useSession } from '@/features/auth/hooks'
import { useUrlFilters } from '@/hooks/use-url-filters'
import { AdjustmentsTab, CommercialTab, ContractsTab, DelinquencyTab, FinancialTab, ReceiptsTab, TransfersTab } from './ReportTabs'

const FINANCIAL_TABS = [
  { value: 'financeiro', label: 'Visão financeira' },
  { value: 'recebimentos', label: 'Recebimentos' },
  { value: 'inadimplencia', label: 'Inadimplência' },
  { value: 'contratos', label: 'Contratos' },
  { value: 'reajustes', label: 'Reajustes' },
  { value: 'repasses', label: 'Repasses' },
] as const

/**
 * Relatórios (docs/business-rules.md §9): previsto (competência), vencido (saldo em atraso), recebido (data do
 * pagamento) e repassado (data da baixa) nunca se misturam. Filtros e aba ficam na URL.
 */
export function ReportsPage() {
  const { data: me } = useSession()
  const { searchParams, setTab } = useTabParam()
  const financial = hasPermission(me, 'reports.financial')
  const commercial = hasPermission(me, 'reports.commercial')
  const available = [...(financial ? FINANCIAL_TABS : []), ...(commercial ? [{ value: 'comercial', label: 'Comercial' } as const] : [])]
  const requested = searchParams.get('aba')
  const tab = available.find((t) => t.value === requested)?.value ?? available[0]?.value ?? 'financeiro'

  return (
    <div className="animate-in fade-in duration-300">
      <PageHeader title="Relatórios" description="Indicadores financeiros e comerciais calculados no servidor, dentro do seu escopo de acesso." />
      <Tabs value={tab} onValueChange={setTab}>
        <TabsList className="mb-4 h-auto flex-wrap">
          {available.map((t) => (
            <TabsTrigger key={t.value} value={t.value}>
              {t.label}
            </TabsTrigger>
          ))}
        </TabsList>
        {financial && (
          <>
            <TabsContent value="financeiro">
              <FinancialTab />
            </TabsContent>
            <TabsContent value="recebimentos">
              <ReceiptsTab />
            </TabsContent>
            <TabsContent value="inadimplencia">
              <DelinquencyTab />
            </TabsContent>
            <TabsContent value="contratos">
              <ContractsTab />
            </TabsContent>
            <TabsContent value="reajustes">
              <AdjustmentsTab />
            </TabsContent>
            <TabsContent value="repasses">
              <TransfersTab />
            </TabsContent>
          </>
        )}
        {commercial && (
          <TabsContent value="comercial">
            <CommercialTab />
          </TabsContent>
        )}
      </Tabs>
    </div>
  )
}

/** Trocar de aba limpa os filtros da aba anterior (cada relatório tem os seus). */
function useTabParam() {
  const { searchParams, update } = useUrlFilters()
  const setTab = (aba: string) => {
    const changes: Record<string, string | null> = { aba }
    for (const key of searchParams.keys()) if (key !== 'aba') changes[key] = null
    update(changes)
  }
  return { searchParams, setTab }
}
