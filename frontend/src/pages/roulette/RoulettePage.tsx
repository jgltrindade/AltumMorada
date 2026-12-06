import { CheckCircle2, Clock, Loader2, QrCode, Shuffle, Users } from 'lucide-react'
import { Link } from 'react-router'
import { toast } from 'sonner'
import { EmptyState, ErrorState, LoadingBlock } from '@/components/feedback/States'
import { PageHeader } from '@/components/page/PageHeader'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { hasPermission, useSession } from '@/features/auth/hooks'
import { useDistributePending, useMyPresence, useRouletteStatus } from '@/features/commercial/hooks'
import { DISTRIBUTION_TRIGGER_LABEL, type RouletteStatus } from '@/features/commercial/schemas'
import { errorMessage } from '@/lib/errors'
import { formatDateTime } from '@/lib/format'

/** Fila da roleta: corretores presentes em ordem de chegada, cursor e distribuições recentes. */
export function RoulettePage() {
  const { data: me } = useSession()
  const canAssign = hasPermission(me, 'leads.assign')
  const canShowQr = hasPermission(me, 'presence.qr.display')
  const canConfirm = hasPermission(me, 'presence.confirm')
  const status = useRouletteStatus()
  const distribute = useDistributePending()

  const runDistribution = async () => {
    try {
      const r = await distribute.mutateAsync()
      if (r.distributed > 0) toast.success(`${r.distributed} lead(s) distribuído(s).`)
      else if (r.availableBrokers === 0) toast.warning('Nenhum corretor com presença válida na fila.')
      else toast.info('Não há leads pendentes de distribuição.')
    } catch (e) {
      toast.error(errorMessage(e))
    }
  }

  return (
    <div className="animate-in fade-in duration-300">
      <PageHeader
        title="Roleta de leads"
        description="Leads sem responsável são distribuídos em rodízio entre os corretores com presença confirmada."
        actions={
          <>
            {canShowQr && (
              <Button variant="outline" asChild>
                <Link to="/presenca/qr" target="_blank" rel="noopener">
                  <QrCode /> Tela de presença (QR)
                </Link>
              </Button>
            )}
            {canAssign && (
              <Button onClick={() => void runDistribution()} disabled={distribute.isPending}>
                {distribute.isPending ? <Loader2 className="animate-spin" /> : <Shuffle />} Distribuir pendentes
              </Button>
            )}
          </>
        }
      />
      {canConfirm && <MyPresenceCard />}
      {status.isPending ? (
        <LoadingBlock rows={6} />
      ) : status.error ? (
        <ErrorState error={status.error} onRetry={() => void status.refetch()} />
      ) : (
        <RouletteView status={status.data} />
      )}
    </div>
  )
}

function MyPresenceCard() {
  const presence = useMyPresence()
  if (presence.isPending || presence.error || !presence.data.isBroker) return null
  const p = presence.data
  return (
    <Card className={p.isValid ? 'mb-6 border-success/40 bg-success/5' : 'mb-6 border-dashed'}>
      <CardContent className="flex flex-wrap items-center gap-3 py-4">
        {p.isValid ? <CheckCircle2 className="size-5 text-success" /> : <Clock className="size-5 text-muted-foreground" />}
        <div className="text-sm">
          {p.isValid ? (
            <>
              <span className="font-medium">Sua presença está confirmada</span> — {p.order}º na ordem de atendimento, válida até {p.expiresAt && formatDateTime(p.expiresAt)}.
            </>
          ) : (
            <>
              <span className="font-medium">Você não está na fila.</span> Leia o QR exibido na imobiliária para confirmar presença e receber leads.
            </>
          )}
        </div>
      </CardContent>
    </Card>
  )
}

function RouletteView({ status }: { status: RouletteStatus }) {
  // A fila já vem na ordem dos próximos atendimentos a partir do cursor: o primeiro é o próximo da vez.
  const next = status.queue[0]
  return (
    <div className="grid gap-6 lg:grid-cols-[minmax(0,360px)_minmax(0,1fr)]">
      <div className="space-y-6">
        <div className="grid grid-cols-2 gap-3">
          <Card>
            <CardContent className="py-4">
              <div className="text-xs text-muted-foreground">Na fila</div>
              <div className="text-2xl font-semibold tabular-nums">{status.queue.length}</div>
            </CardContent>
          </Card>
          <Card>
            <CardContent className="py-4">
              <div className="text-xs text-muted-foreground">Leads pendentes</div>
              <div className={status.pendingLeads > 0 ? 'text-2xl font-semibold text-destructive tabular-nums' : 'text-2xl font-semibold tabular-nums'}>
                {status.pendingLeads}
              </div>
            </CardContent>
          </Card>
        </div>
        <Card>
          <CardHeader>
            <CardTitle className="flex items-center gap-2">
              <Users className="size-4" /> Fila de presença
            </CardTitle>
            <CardDescription>Ordem dos próximos atendimentos. A presença vale {status.validityHours} h após a leitura do QR.</CardDescription>
          </CardHeader>
          <CardContent>
            {status.queue.length === 0 ? (
              <EmptyState title="Fila vazia" description="Nenhum corretor confirmou presença no período." />
            ) : (
              <ol className="space-y-2">
                {status.queue.map((q) => (
                  <li key={q.brokerId} className="flex items-center gap-3 rounded-md border px-3 py-2">
                    <span className="flex size-7 shrink-0 items-center justify-center rounded-full bg-muted text-sm font-semibold tabular-nums">{q.order}</span>
                    <div className="min-w-0 flex-1">
                      <div className="truncate font-medium">{q.name}</div>
                      <div className="text-xs text-muted-foreground">Até {formatDateTime(q.expiresAt)}</div>
                    </div>
                    {next?.brokerId === q.brokerId && <Badge>Próximo</Badge>}
                  </li>
                ))}
              </ol>
            )}
          </CardContent>
        </Card>
      </div>
      <Card className="h-fit">
        <CardHeader>
          <CardTitle>Distribuições recentes</CardTitle>
        </CardHeader>
        <CardContent>
          {status.recent.length === 0 ? (
            <EmptyState title="Nenhuma distribuição ainda" />
          ) : (
            <ul className="divide-y">
              {status.recent.map((r) => (
                <li key={r.leadId} className="flex flex-wrap items-center justify-between gap-2 py-2 text-sm">
                  <div className="min-w-0">
                    <Link to={`/leads/${r.leadId}`} className="font-medium hover:underline">
                      {r.leadName}
                    </Link>
                    <span className="text-muted-foreground"> → {r.brokerName}</span>
                  </div>
                  <div className="text-xs text-muted-foreground">
                    {formatDateTime(r.distributedAt)} · {DISTRIBUTION_TRIGGER_LABEL[r.trigger]}
                  </div>
                </li>
              ))}
            </ul>
          )}
        </CardContent>
      </Card>
    </div>
  )
}
