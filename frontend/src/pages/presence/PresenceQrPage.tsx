import { Expand, Loader2, RefreshCw } from 'lucide-react'
import { BrandWordmark } from '@/components/brand/BrandMark'
import { ErrorState } from '@/components/feedback/States'
import { Button } from '@/components/ui/button'
import { hasPermission, useSession } from '@/features/auth/hooks'
import { QrCode } from '@/features/commercial/components/QrCode'
import { useQrToken, useRouletteStatus } from '@/features/commercial/hooks'
import { qrConfirmUrl } from '@/features/commercial/schemas'
import { useNow } from '@/hooks/use-now'

/**
 * Tela de presença para TV/monitor da recepção: QR rotativo (token de curta duração, só o hash fica no banco)
 * e a fila atual. Fora do layout principal, para exibição em tela cheia.
 */
export function PresenceQrPage() {
  const { data: me } = useSession()
  const showQueue = hasPermission(me, 'leads.read')
  const qr = useQrToken()
  const now = useNow()

  const secondsLeft = qr.data ? Math.max(0, Math.round((new Date(qr.data.expiresAt).getTime() - now) / 1000)) : null

  return (
    <div className="flex min-h-svh flex-col bg-background">
      <header className="flex items-center justify-between border-b px-6 py-3">
        <BrandWordmark />
        <Button variant="ghost" size="sm" onClick={() => void document.documentElement.requestFullscreen?.().catch(() => undefined)}>
          <Expand /> Tela cheia
        </Button>
      </header>
      <main className="grid flex-1 items-center gap-10 p-6 lg:grid-cols-[minmax(0,1fr)_minmax(0,380px)] lg:p-12">
        <section className="flex flex-col items-center text-center">
          <h1 className="text-3xl font-semibold tracking-tight lg:text-4xl">Confirme sua presença</h1>
          <p className="mt-2 max-w-md text-muted-foreground">Corretor: leia o QR com o celular (já conectado ao sistema) para entrar na fila de atendimento.</p>
          <div className="mt-8 rounded-2xl border bg-white p-4 shadow-sm">
            {qr.isPending ? (
              <div className="grid size-72 place-items-center lg:size-96">
                <Loader2 className="size-8 animate-spin text-muted-foreground" />
              </div>
            ) : qr.error ? (
              <div className="w-72 lg:w-96">
                <ErrorState error={qr.error} onRetry={() => void qr.refetch()} />
              </div>
            ) : (
              <QrCode
                value={qrConfirmUrl(qr.data.token, qr.data.url, window.location.origin)}
                label="QR Code para confirmar presença"
                className="size-72 lg:size-96"
              />
            )}
          </div>
          {qr.data && secondsLeft !== null && (
            <p className="mt-4 flex items-center gap-2 text-sm text-muted-foreground" aria-live="polite">
              {qr.isFetching ? <Loader2 className="size-4 animate-spin" /> : <RefreshCw className="size-4" />}
              Código renovado automaticamente · expira em {formatSeconds(secondsLeft)}
            </p>
          )}
        </section>
        {showQueue && <QueuePanel />}
      </main>
    </div>
  )
}

function QueuePanel() {
  const status = useRouletteStatus()
  return (
    <aside className="rounded-xl border bg-card p-5">
      <h2 className="text-lg font-semibold">Fila de atendimento</h2>
      {status.isPending ? (
        <p className="mt-3 text-sm text-muted-foreground">Carregando…</p>
      ) : status.error ? (
        <p className="mt-3 text-sm text-destructive">Não foi possível carregar a fila.</p>
      ) : status.data.queue.length === 0 ? (
        <p className="mt-3 text-sm text-muted-foreground">Nenhum corretor na fila.</p>
      ) : (
        <ol className="mt-3 space-y-2">
          {status.data.queue.map((q) => (
            <li key={q.brokerId} className="flex items-center gap-3 text-lg">
              <span className="flex size-8 shrink-0 items-center justify-center rounded-full bg-primary text-sm font-semibold text-primary-foreground tabular-nums">
                {q.order}
              </span>
              <span className="truncate">{q.name}</span>
            </li>
          ))}
        </ol>
      )}
    </aside>
  )
}


function formatSeconds(total: number) {
  const m = Math.floor(total / 60)
  const s = total % 60
  return `${m}:${String(s).padStart(2, '0')}`
}
