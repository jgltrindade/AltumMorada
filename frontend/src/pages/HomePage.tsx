import { BarChart3, CheckCircle2, ChevronRight, Plus } from 'lucide-react'
import { Link } from 'react-router'
import { EmptyState, ErrorState, LoadingBlock } from '@/components/feedback/States'
import { PageHeader } from '@/components/page/PageHeader'
import { StatTile } from '@/components/data/StatTile'
import { Button } from '@/components/ui/button'
import { Card, CardAction, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs'
import { auditActionLabel, auditEntityLabel, auditEntityRoute } from '@/features/audit/schemas'
import { hasPermission, useSession } from '@/features/auth/hooks'
import { useDashboard } from '@/features/dashboard/hooks'
import { ALERTS, type Dashboard, type DashboardAlert } from '@/features/dashboard/schemas'
import { useNow } from '@/hooks/use-now'
import { dateTimeParts, formatCurrency, formatDate, formatDateTime, formatNumber, greeting } from '@/lib/format'
import { cn } from '@/lib/utils'

/** Painel inicial: indicadores agregados no servidor, conforme permissões e escopo do usuário. */
export function HomePage() {
  const { data: user } = useSession()
  const dashboard = useDashboard()
  const now = useNow(60_000)
  const canSeeReports = hasPermission(user, 'reports.financial') || hasPermission(user, 'reports.commercial')
  const canCreateContract = hasPermission(user, 'rentals.contracts.write')

  return (
    <div className="animate-in fade-in duration-300">
      <PageHeader
        title={`${greeting(now)}, ${user?.name.split(' ')[0] ?? ''}`}
        description={dashboard.data ? `Aqui está a posição da Altum Morada em ${formatDate(dashboard.data.today)}.` : 'Resumo do dia.'}
        actions={
          (canSeeReports || canCreateContract) && (
            <>
              {canSeeReports && (
                <Button variant="outline" asChild>
                  <Link to="/relatorios">
                    <BarChart3 /> Relatórios
                  </Link>
                </Button>
              )}
              {canCreateContract && (
                <Button asChild>
                  <Link to="/contratos/novo">
                    <Plus /> Novo contrato
                  </Link>
                </Button>
              )}
            </>
          )
        }
      />
      {dashboard.isPending ? (
        <LoadingBlock rows={6} />
      ) : dashboard.isError ? (
        <ErrorState error={dashboard.error} onRetry={() => void dashboard.refetch()} />
      ) : (
        <DashboardView data={dashboard.data} />
      )}
    </div>
  )
}

interface Kpi {
  label: string
  value: string
  detail?: string
  tone?: 'positive' | 'negative'
}

interface KpiTab {
  id: string
  label: string
  items: Kpi[]
}

const plural = (n: number, one: string, many: string) => `${formatNumber(n)} ${n === 1 ? one : many}`

/** Abas de indicadores: só aparecem as áreas que o perfil enxerga (seções nulas ficam de fora). */
function buildTabs(data: Dashboard): KpiTab[] {
  const { financial, rentals, leads, negotiations } = data
  const share = financial && financial.expectedThisMonth > 0 ? Math.round((financial.receivedThisMonth / financial.expectedThisMonth) * 100) : null
  const received: Kpi | null = financial && {
    label: 'Recebido no mês',
    value: formatCurrency(financial.receivedThisMonth),
    detail: share === null ? 'Nada previsto para o mês' : `${share}% dos ${formatCurrency(financial.expectedThisMonth)} previstos`,
    tone: 'positive',
  }
  const overdue: Kpi | null = rentals && {
    label: 'Em atraso',
    value: formatCurrency(rentals.overdueAmount),
    detail: plural(rentals.overdueCharges, 'cobrança vencida', 'cobranças vencidas'),
    ...(rentals.overdueCharges > 0 ? { tone: 'negative' as const } : {}),
  }
  const active: Kpi | null = rentals && {
    label: 'Contratos ativos',
    value: formatNumber(rentals.activeContracts),
    detail:
      rentals.expiring30 + rentals.expiring60 + rentals.expiring90 === 0
        ? 'Nenhum termina em 90 dias'
        : `Terminam: ${rentals.expiring30} em 30 · ${rentals.expiring60} em 60 · ${rentals.expiring90} em 90 dias`,
  }
  const leadsMonth: Kpi | null = leads && {
    label: 'Leads no mês',
    value: formatNumber(leads.receivedThisMonth),
    detail: `${formatNumber(leads.open)} em aberto · ${formatNumber(leads.new)} sem contato`,
  }
  const negotiating: Kpi | null = negotiations && {
    label: 'Negociações em andamento',
    value: formatNumber(negotiations.open),
    detail: plural(negotiations.openProposals, 'proposta válida', 'propostas válidas'),
  }
  const won: Kpi | null = negotiations && { label: 'Negócios ganhos no mês', value: formatNumber(negotiations.wonThisMonth), tone: 'positive' }

  const tabs: KpiTab[] = [{ id: 'geral', label: 'Visão geral', items: compact([received, overdue, active, leadsMonth ?? negotiating]) }]
  if (financial)
    tabs.push({
      id: 'financeiro',
      label: 'Financeiro',
      items: compact([
        { label: 'Previsto (competência)', value: formatCurrency(financial.expectedThisMonth), detail: 'Cobranças do mês' },
        received,
        overdue,
        {
          label: 'Repasses pendentes',
          value: formatCurrency(financial.pendingTransfersAmount),
          detail: `${formatNumber(financial.pendingTransfers)} aguardando aprovação ou pagamento`,
        },
      ]),
    })
  if (rentals)
    tabs.push({
      id: 'locacoes',
      label: 'Locações',
      items: compact([
        active,
        { label: 'Vencem em 7 dias', value: formatCurrency(rentals.chargesDueSoonAmount), detail: plural(rentals.chargesDueSoon, 'cobrança em aberto', 'cobranças em aberto') },
        overdue,
      ]),
    })
  if (leads || negotiations)
    tabs.push({
      id: 'comercial',
      label: 'Comercial',
      items: compact([leadsMonth, leads && { label: 'Leads em aberto', value: formatNumber(leads.open), detail: plural(leads.new, 'novo, sem contato', 'novos, sem contato') }, negotiating, won]),
    })
  return tabs.filter((t) => t.items.length > 0)
}

function compact<T>(items: (T | null | undefined)[]): T[] {
  return items.filter((i): i is T => i !== null && i !== undefined)
}

function DashboardView({ data }: { data: Dashboard }) {
  const tabs = buildTabs(data)
  const hasSections = data.properties || data.leads || data.negotiations || data.rentals || data.financial

  if (!hasSections && !data.upcomingVisits && data.recentActivity.length === 0)
    return <EmptyState title="Sem indicadores para o seu perfil" description="Peça ao administrador as permissões dos módulos que você utiliza." />

  return (
    <div className="space-y-6">
      {tabs.length > 0 && (
        <Tabs defaultValue={tabs[0]?.id} className="gap-5">
          {tabs.length > 1 && (
            <TabsList className="h-auto w-full justify-start gap-1 rounded-none border-b bg-transparent p-0">
              {tabs.map((t) => (
                <TabsTrigger
                  key={t.id}
                  value={t.id}
                  className="-mb-px h-11 flex-none rounded-none border-b-2 border-transparent px-3.5 font-semibold text-muted-foreground data-[state=active]:border-primary data-[state=active]:bg-transparent data-[state=active]:text-primary data-[state=active]:shadow-none"
                >
                  {t.label}
                </TabsTrigger>
              ))}
            </TabsList>
          )}
          {tabs.map((t) => (
            <TabsContent key={t.id} value={t.id}>
              <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
                {t.items.map((k) => (
                  <StatTile key={k.label} label={k.label} value={k.value} detail={k.detail} tone={k.tone} />
                ))}
              </div>
            </TabsContent>
          ))}
        </Tabs>
      )}

      <div className="grid items-start gap-4 lg:grid-cols-[minmax(0,1.15fr)_minmax(0,1fr)]">
        <Attention alerts={data.alerts} />
        {(data.properties || data.upcomingVisits) && (
          <div className="grid gap-4">
            {data.properties && <Portfolio properties={data.properties} />}
            {data.upcomingVisits && <UpcomingVisits visits={data.upcomingVisits} />}
          </div>
        )}
      </div>

      <RecentActivity items={data.recentActivity} />
    </div>
  )
}

const SEVERITY: Record<DashboardAlert['severity'], { label: string; className: string }> = {
  danger: { label: 'Crítico', className: 'bg-destructive/10 text-destructive' },
  warning: { label: 'Atenção', className: 'bg-warning/15 text-amber-800' },
  info: { label: 'Pendência', className: 'bg-accent text-accent-foreground' },
}

function Attention({ alerts }: { alerts: DashboardAlert[] }) {
  return (
    <Card className="gap-2 py-5">
      <CardHeader className="px-5">
        <CardTitle className="text-base font-bold">Requer atenção</CardTitle>
        <CardAction className="self-center text-[0.8125rem] text-muted-foreground">{plural(alerts.length, 'pendência', 'pendências')}</CardAction>
      </CardHeader>
      <CardContent className="px-5">
        {alerts.length === 0 ? (
          <p className="flex items-center gap-2 border-t pt-4 text-sm text-muted-foreground">
            <CheckCircle2 className="size-4 text-success" aria-hidden="true" /> Nenhuma pendência no momento.
          </p>
        ) : (
          <ul>
            {alerts.map((a) => {
              const meta = ALERTS[a.code]
              const severity = SEVERITY[a.severity]
              const text = meta ? meta.text(a.count) : `${a.count} pendência(s): ${a.code}`
              const body = (
                <>
                  <span className={cn('w-20 shrink-0 rounded-full px-2.5 py-0.5 text-center text-xs font-semibold', severity.className)}>{severity.label}</span>
                  <span className="min-w-0 flex-1">{text}</span>
                  {meta && (
                    <span className="flex shrink-0 items-center text-[0.8125rem] font-semibold text-primary">
                      Abrir <ChevronRight className="size-4" aria-hidden="true" />
                    </span>
                  )}
                </>
              )
              return (
                <li key={a.code} className="border-t">
                  {meta ? (
                    <Link to={meta.to} className="-mx-2 flex min-h-12 items-center gap-3 rounded-md px-2 py-2 text-sm transition-colors hover:bg-muted">
                      {body}
                    </Link>
                  ) : (
                    <div className="flex min-h-12 items-center gap-3 py-2 text-sm">{body}</div>
                  )}
                </li>
              )
            })}
          </ul>
        )}
      </CardContent>
    </Card>
  )
}

const CIRCUMFERENCE = 2 * Math.PI * 42

/** Composição da carteira: rosca com legenda e contagens (a cor nunca é a única pista). */
function Portfolio({ properties }: { properties: NonNullable<Dashboard['properties']> }) {
  const known = properties.rented + properties.forSale + properties.forRent + properties.reserved + properties.sold
  const slices = [
    { label: 'Alugados', count: properties.rented, swatch: 'bg-chart-1', stroke: 'stroke-chart-1' },
    { label: 'À venda', count: properties.forSale, swatch: 'bg-chart-2', stroke: 'stroke-chart-2' },
    { label: 'Para locação', count: properties.forRent, swatch: 'bg-chart-3', stroke: 'stroke-chart-3' },
    { label: 'Reservados', count: properties.reserved, swatch: 'bg-chart-4', stroke: 'stroke-chart-4' },
    { label: 'Vendidos', count: properties.sold, swatch: 'bg-chart-5', stroke: 'stroke-chart-5' },
    { label: 'Outras situações', count: Math.max(properties.total - known, 0), swatch: 'bg-muted', stroke: 'stroke-muted' },
  ]
  const visible = slices.filter((s) => s.count > 0)
  const gap = visible.length > 1 ? 2 : 0
  let offset = 0
  const arcs = visible.map((s) => {
    const length = (s.count / Math.max(properties.total, 1)) * CIRCUMFERENCE
    const arc = { ...s, dash: `${Math.max(length - gap, 0.5)} ${CIRCUMFERENCE}`, offset: -offset }
    offset += length
    return arc
  })
  const summary = slices.filter((s) => s.count > 0).map((s) => `${s.count} ${s.label.toLowerCase()}`).join(', ')

  return (
    <Card className="gap-3 py-5">
      <CardHeader className="px-5">
        <CardTitle className="text-base font-bold">Carteira</CardTitle>
        <CardAction className="self-center">
          <Link to="/imoveis" className="text-[0.8125rem] font-semibold text-primary hover:underline">
            Ver imóveis
          </Link>
        </CardAction>
      </CardHeader>
      <CardContent className="flex flex-wrap items-center gap-6 px-5">
        <svg viewBox="0 0 100 100" className="size-36 shrink-0" role="img" aria-label={`${properties.total} imóveis na carteira${summary ? `: ${summary}` : ''}`}>
          <circle cx="50" cy="50" r="42" fill="none" strokeWidth="12" className="stroke-muted" />
          <g transform="rotate(-90 50 50)" fill="none" strokeWidth="12">
            {arcs.map((a) => (
              <circle key={a.label} cx="50" cy="50" r="42" strokeDasharray={a.dash} strokeDashoffset={a.offset} className={a.stroke} />
            ))}
          </g>
          <text x="50" y="50" textAnchor="middle" className="fill-foreground text-[20px] font-bold tabular-nums">
            {properties.total}
          </text>
          <text x="50" y="64" textAnchor="middle" className="fill-muted-foreground text-[8px]">
            imóveis
          </text>
        </svg>
        <ul className="grid min-w-40 flex-1 gap-2 text-sm">
          {slices
            .filter((s) => s.count > 0 || s.label !== 'Outras situações')
            .map((s) => (
              <li key={s.label} className="flex items-center gap-2">
                <span className={cn('size-2.5 shrink-0 rounded-full', s.swatch)} aria-hidden="true" />
                <span className={cn(s.count === 0 && 'text-muted-foreground')}>{s.label}</span>
                <span className="ml-auto font-semibold tabular-nums">{s.count}</span>
              </li>
            ))}
        </ul>
      </CardContent>
    </Card>
  )
}

function UpcomingVisits({ visits }: { visits: NonNullable<Dashboard['upcomingVisits']> }) {
  return (
    <Card className="gap-2 py-5">
      <CardHeader className="px-5">
        <CardTitle className="text-base font-bold">Próximas visitas</CardTitle>
        <CardAction className="self-center">
          <Link to="/visitas" className="text-[0.8125rem] font-semibold text-primary hover:underline">
            Ver agenda
          </Link>
        </CardAction>
      </CardHeader>
      <CardContent className="px-5">
        {visits.length === 0 ? (
          <p className="border-t pt-4 text-sm text-muted-foreground">Nenhuma visita agendada.</p>
        ) : (
          <ul>
            {visits.map((v) => {
              const when = dateTimeParts(v.scheduledStart)
              return (
                <li key={v.id} className="flex items-center gap-3 border-t py-2.5">
                  <div className="flex size-11 shrink-0 flex-col items-center justify-center rounded-lg bg-muted" aria-hidden="true">
                    <span className="text-[0.9375rem] leading-none font-bold tabular-nums">{when?.day ?? '—'}</span>
                    <span className="text-[10px] text-muted-foreground uppercase">{when?.month}</span>
                  </div>
                  <div className="min-w-0 flex-1">
                    <div className="truncate text-sm font-medium">{v.propertyTitle}</div>
                    <div className="truncate text-xs text-muted-foreground">
                      {v.propertyCode} · {v.clientName} · {v.brokerName}
                    </div>
                  </div>
                  <span className="shrink-0 text-[0.8125rem] text-foreground/80 tabular-nums">
                    <span className="sr-only">{formatDateTime(v.scheduledStart)}</span>
                    <span aria-hidden="true">{when?.time}</span>
                  </span>
                </li>
              )
            })}
          </ul>
        )}
      </CardContent>
    </Card>
  )
}

function RecentActivity({ items }: { items: Dashboard['recentActivity'] }) {
  return (
    <Card className="gap-2 py-5">
      <CardHeader className="px-5">
        <CardTitle className="text-base font-bold">Atividade recente</CardTitle>
      </CardHeader>
      <CardContent className="px-5">
        {items.length === 0 ? (
          <p className="border-t pt-4 text-sm text-muted-foreground">Nenhuma atividade ainda.</p>
        ) : (
          <ul className="grid gap-x-8 md:grid-cols-2">
            {items.map((a) => {
              const route = auditEntityRoute(a.entityType, a.entityId)
              const summary = a.summary ?? `${auditActionLabel(a.action)} · ${auditEntityLabel(a.entityType)}`
              return (
                <li key={a.id} className="border-t py-2.5 text-sm">
                  {route ? (
                    <Link to={route} className="line-clamp-2 hover:underline">
                      {summary}
                    </Link>
                  ) : (
                    <span className="line-clamp-2">{summary}</span>
                  )}
                  <div className="text-xs text-muted-foreground">
                    {a.userName ?? 'Sistema'} · {formatDateTime(a.occurredAt)}
                  </div>
                </li>
              )
            })}
          </ul>
        )}
      </CardContent>
    </Card>
  )
}
