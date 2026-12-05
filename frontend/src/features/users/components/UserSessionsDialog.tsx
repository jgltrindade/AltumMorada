import { Loader2, LogOut } from 'lucide-react'
import { toast } from 'sonner'
import { EmptyState, ErrorState, LoadingBlock } from '@/components/feedback/States'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { errorMessage } from '@/lib/errors'
import { describeUserAgent, formatDateTime } from '@/lib/format'
import { useRevokeUserSession, useUserSessions } from '../hooks'

export function UserSessionsDialog({ user, onClose }: { user: { id: number; name: string } | null; onClose: () => void }) {
  const sessions = useUserSessions(user?.id ?? null)
  const revoke = useRevokeUserSession()

  const onRevoke = (sessionId: string) => {
    if (!user) return
    revoke.mutate(
      { userId: user.id, sessionId },
      {
        onSuccess: () => toast.success('Sessão encerrada.'),
        onError: (error) => toast.error(errorMessage(error)),
      },
    )
  }

  return (
    <Dialog open={user !== null} onOpenChange={(open) => !open && onClose()}>
      <DialogContent className="sm:max-w-lg">
        <DialogHeader>
          <DialogTitle>Sessões ativas</DialogTitle>
          <DialogDescription>Dispositivos conectados com a conta de {user?.name}.</DialogDescription>
        </DialogHeader>
        {sessions.isPending ? (
          <LoadingBlock rows={2} />
        ) : sessions.isError ? (
          <ErrorState error={sessions.error} onRetry={() => void sessions.refetch()} />
        ) : sessions.data.length === 0 ? (
          <EmptyState title="Nenhuma sessão ativa" description="O usuário não está conectado em nenhum dispositivo." />
        ) : (
          <ul className="divide-y">
            {sessions.data.map((s) => {
              const pending = revoke.isPending && revoke.variables.sessionId === s.sessionId
              return (
                <li key={s.sessionId} className="flex items-center justify-between gap-4 py-3 first:pt-0 last:pb-0">
                  <div className="min-w-0">
                    <div className="text-sm font-medium">{describeUserAgent(s.userAgent)}</div>
                    <div className="text-xs text-muted-foreground">
                      Desde {formatDateTime(s.startedAt)} · última atividade {formatDateTime(s.lastActivityAt)}
                      {s.ipAddress ? ` · ${s.ipAddress}` : ''}
                    </div>
                  </div>
                  <Button variant="outline" size="sm" disabled={pending} onClick={() => onRevoke(s.sessionId)}>
                    {pending ? <Loader2 className="animate-spin" /> : <LogOut />}
                    Encerrar
                  </Button>
                </li>
              )
            })}
          </ul>
        )}
      </DialogContent>
    </Dialog>
  )
}
