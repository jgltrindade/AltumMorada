import { AlertTriangle, ArrowRight, Building2, CalendarClock, FileSignature, Handshake, History, Info, Landmark, Target, type LucideIcon } from 'lucide-react'
import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { EmptyState, ErrorState, LoadingBlock } from '@/components/feedback/States'
import { PageHeader } from '@/components/page/PageHeader'
import { StatTile } from '@/components/data/StatTile'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { auditActionLabel, auditEntityLabel, auditEntityRoute } from '@/features/audit/schemas'
import { hasPermission, useSession } from '@/features/auth/hooks'
import { useDashboard } from '@/features/dashboard/hooks'
import { ALERTS, type Dashboard, type DashboardAlert } from '@/features/dashboard/schemas'
import { formatCurrency, formatDate, formatDateTime, formatNumber } from '@/lib/format'
import { cn } from '@/lib/utils'

/** Painel inicial: indicadores agregados no servidor, conforme permissões e escopo do usuário. */
export function HomePage() {
  const { data: user } = useSession()
  const dashboard = useDashboard()

  return (
    <div className="animate-in fade-in duration-300">
      <PageHeader
        title={`Olá, ${user?.name.split(' ')[0] ?? ''}`}
        description={dashboard.data ? `Resumo de ${formatDate(dashboard.data.today)}.` : 'Resumo do dia.'}
      />
      {dashboard.isPending ? (
        <LoadingBlock rows={6} />
      ) : dashboard.isError ? (
        <ErrorState error={dashboard.error} onRetry={() => void dashboard.refetch()} />
      ) : (
        <DashboardView data={dashboard.data} canSeeReports={hasPermission(user, 'reports.financial')} />
      )}
    </div>
  )
}

function DashboardView({ data, canSeeReports }: { data: Dashboard; canSeeReports: boolean }) {
  const hasSections = data.properties || data.leads || data.negotiations || data.rentals || data.financial
  return (
    <div className="space-y-6">
      {data.alerts.length > 0 && <Alerts alerts={data.alerts} />}

      {data.financial && (
        <Section title="Financeiro do mês" icon={Landmark} to={canSeeReports ? '/relatorios' : undefined} linkLabel="Relatórios">
          <StatTile label="Previsto (competência)" value={formatCurrency(data.financial.expectedThisMonth)} />
          <StatTile label="Recebido" value={formatCurrency(data.financial.receivedThisMonth)} tone="positive" />
          <StatTile
            label="Repasses pendentes"
            value={formatCurrency(data.financial.pendingTransfersAmount)}
            detail={`${formatNumber(data.financial.pendingTransfers)} aguardando aprovação ou pagamento`}
          />
          {data.rentals && (
            <StatTile
              label="Em atraso"
              value={formatCurrency(data.rentals.overdueAmount)}
              detail={`${formatNumber(data.rentals.overdueCharges)} cobrança(s)`}
              tone={data.rentals.overdueCharges > 0 ? 'negative' : undefined}
            />
          )}
        </Section>
      )}

      {data.rentals && (
        <Section title="Locações" icon={FileSignature} to="/contratos" linkLabel="Contratos">
          <StatTile label="Contratos ativos" value={formatNumber(data.rentals.activeContracts)} />
          <StatTile
            label="Terminam em 30 / 60 / 90 dias"
            value={`${data.rentals.expiring30} / ${data.rentals.expiring60} / ${data.rentals.expiring90}`}
          />
          <StatTile
            label="Vencem em 7 dias"
            value={formatCurrency(data.rentals.chargesDueSoonAmount)}
            detail={`${formatNumber(data.rentals.chargesDueSoon)} cobrança(s) em aberto`}
          />
          {!data.financial && (
            <StatTile
              label="Em atraso"
              value={formatCurrency(data.rentals.overdueAmount)}
              detail={`${formatNumber(data.rentals.overdueCharges)} cobrança(s)`}
              tone={data.rentals.overdueCharges > 0 ? 'negative' : undefined}
            />
          )}
        </Section>
      )}

      {(data.leads || data.negotiations) && (
        <Section title="Comercial" icon={Target} to={data.leads ? '/leads' : '/negociacoes'} linkLabel={data.leads ? 'Leads' : 'Negociações'}>
          {data.leads && (
            <>
              <StatTile label="Leads recebidos no mês" value={formatNumber(data.leads.receivedThisMonth)} />
              <StatTile label="Leads em aberto" value={formatNumber(data.leads.open)} detail={`${formatNumber(data.leads.new)} novo(s), sem contato`} />
            </>
          )}
          {data.negotiations && (
            <>
              <StatTile label="Negociações em andamento" value={formatNumber(data.negotiations.open)} detail={`${formatNumber(data.negotiations.openProposals)} proposta(s) válida(s)`} />
              <StatTile label="Negócios ganhos no mês" value={formatNumber(data.negotiations.wonThisMonth)} tone="positive" />
            </>
          )}
        </Section>
      )}

      {data.properties && (
        <Section title="Imóveis" icon={Building2} to="/imoveis" linkLabel="Imóveis">
          <StatTile label="Imóveis na carteira" value={formatNumber(data.properties.total)} />
          <StatTile label="Disponíveis para venda" value={formatNumber(data.properties.forSale)} />
          <StatTile label="Disponíveis para locação" value={formatNumber(data.properties.forRent)} />
          <StatTile label="Reservados" value={formatNumber(data.properties.reserved)} detail={`${data.properties.sold} vendida(s) · ${data.properties.rented} alugada(s)`} />
        </Section>
      )}

      <div className="grid gap-6 lg:grid-cols-2">
        {data.upcomingVisits && <UpcomingVisits visits={data.upcomingVisits} />}
        <RecentActivity items={data.recentActivity} />
      </div>

      {!hasSections && !data.upcomingVisits && (
        <EmptyState title="Sem indicadores para o seu perfil" description="Peça ao administrador as permissões dos módulos que você utiliza." />
      )}
    </div>
  )
}

const SEVERITY: Record<DashboardAlert['severity'], { icon: LucideIcon; className: string; label: string }> = {
  danger: { icon: AlertTriangle, className: 'border-destructive/30 bg-destructive/5 text-destructive', label: 'Crítico' },
  warning: { icon: AlertTriangle, className: 'border-warning/40 bg-warning/10 text-foreground', label: 'Atenção' },
  info: { icon: Info, className: 'border-primary/20 bg-primary/5 text-primary', label: 'Pendência' },
}

function Alerts({ alerts }: { alerts: DashboardAlert[] }) {
  return (
    <section aria-labelledby="dash-alerts">
      <h2 id="dash-alerts" className="sr-only">
        Alertas
      </h2>
      <ul className="grid gap-2 sm:grid-cols-2 xl:grid-cols-3">
        {alerts.map((a) => {
          const meta = ALERTS[a.code]
          const severity = SEVERITY[a.severity]
          const Icon = severity.icon
          const text = meta ? meta.text(a.count) : `${a.count} pendência(s): ${a.code}`
          const body = (
            <>
              <Icon className="size-4 shrink-0" aria-hidden="true" />
              <span className="sr-only">{severity.label}: </span>
              <span className="min-w-0 flex-1 text-sm font-medium">{text}</span>
              {meta && <ArrowRight className="size-4 shrink-0 opacity-60" aria-hidden="true" />}
            </>
          )
          return (
            <li key={a.code}>
              {meta ? (
                <Link to={meta.to} className={cn('flex items-center gap-2.5 rounded-lg border px-3 py-2.5 transition-colors hover:bg-accent', severity.className)}>
                  {body}
                </Link>
              ) : (
                <div className={cn('flex items-center gap-2.5 rounded-lg border px-3 py-2.5', severity.className)}>{body}</div>
              )}
            </li>
          )
        })}
      </ul>
    </section>
  )
}

function Section({ title, icon: Icon, to, linkLabel, children }: { title: string; icon: LucideIcon; to?: string | undefined; linkLabel: string; children: ReactNode }) {
  const id = `dash-${title.toLowerCase().replace(/\W+/g, '-')}`
  return (
    <section aria-labelledby={id}>
      <div className="mb-2 flex items-center justify-between gap-2">
        <h2 id={id} className="flex items-center gap-2 text-sm font-semibold text-muted-foreground">
          <Icon className="size-4" aria-hidden="true" /> {title}
        </h2>
        {to && (
          <Link to={to} className="text-xs font-medium text-primary hover:underline">
            {linkLabel}
          </Link>
        )}
      </div>
      <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">{children}</div>
    </section>
  )
}

function UpcomingVisits({ visits }: { visits: NonNullable<Dashboard['upcomingVisits']> }) {
  return (
    <Card>
      <CardHeader>
        <CardTitle className="flex items-center gap-2 text-base">
          <CalendarClock className="size-4 text-primary" /> Próximas visitas
        </CardTitle>
        <CardDescription>Agendadas ou confirmadas.</CardDescription>
      </CardHeader>
      <CardContent>
        {visits.length === 0 ? (
          <EmptyState title="Nenhuma visita agendada" />
        ) : (
          <ul className="divide-y">
            {visits.map((v) => (
              <li key={v.id} className="py-2.5 first:pt-0 last:pb-0">
                <div className="flex items-baseline justify-between gap-3 text-sm">
                  <span className="truncate font-medium">
                    {v.propertyCode} · {v.propertyTitle}
                  </span>
                  <span className="shrink-0 text-xs text-muted-foreground">{formatDateTime(v.scheduledStart)}</span>
                </div>
                <div className="truncate text-xs text-muted-foreground">
                  {v.clientName} · {v.brokerName}
                </div>
              </li>
            ))}
          </ul>
        )}
        <Link to="/visitas" className="mt-3 inline-flex items-center gap-1 text-xs font-medium text-primary hover:underline">
          <Handshake className="size-3.5" /> Agenda de visitas
        </Link>
      </CardContent>
    </Card>
  )
}

function RecentActivity({ items }: { items: Dashboard['recentActivity'] }) {
  return (
    <Card>
      <CardHeader>
        <CardTitle className="flex items-center gap-2 text-base">
          <History className="size-4 text-primary" /> Atividade recente
        </CardTitle>
        <CardDescription>Últimas operações registradas.</CardDescription>
      </CardHeader>
      <CardContent>
        {items.length === 0 ? (
          <EmptyState title="Nenhuma atividade ainda" />
        ) : (
          <ul className="divide-y">
            {items.map((a) => {
              const route = auditEntityRoute(a.entityType, a.entityId)
              const summary = a.summary ?? `${auditActionLabel(a.action)} · ${auditEntityLabel(a.entityType)}`
              return (
                <li key={a.id} className="py-2.5 text-sm first:pt-0 last:pb-0">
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
