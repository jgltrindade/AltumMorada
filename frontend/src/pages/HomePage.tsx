import { Loader2, LogOut, MonitorSmartphone, ShieldCheck } from 'lucide-react'
import { toast } from 'sonner'
import { EmptyState, ErrorState, LoadingBlock } from '@/components/feedback/States'
import { errorMessage } from '@/lib/errors'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { useRevokeSession, useSession, useSessions } from '@/features/auth/hooks'
import { describeUserAgent, formatDateTime } from '@/lib/format'

export function HomePage() {
  const { data: user } = useSession()

  return (
    <div className="space-y-6 animate-in fade-in duration-300">
      <div>
        <h1 className="text-2xl font-semibold tracking-tight">Olá, {user?.name.split(' ')[0]}</h1>
        <p className="text-sm text-muted-foreground">
          Fundação do sistema concluída. Os módulos de imóveis, comercial e locações chegam nas próximas fases.
        </p>
      </div>
      <div className="grid gap-6 lg:grid-cols-[1fr_1.4fr]">
        <AccessCard />
        <SessionsCard />
      </div>
    </div>
  )
}

/** Rótulos das áreas (prefixo do código da permissão; catálogo em backend/src/AltumMorada.Domain/Security/PermissionCatalog.cs). */
const moduleLabels: Record<string, string> = {
  users: 'Usuários', roles: 'Perfis de acesso', settings: 'Configurações', brokers: 'Corretores', audit: 'Auditoria',
  properties: 'Imóveis', offers: 'Ofertas', owners: 'Proprietários', clients: 'Clientes', leads: 'Leads',
  presence: 'Roleta de leads', negotiations: 'Negociações', visits: 'Visitas', proposals: 'Propostas',
  rentals: 'Locações', transfers: 'Repasses', maintenance: 'Manutenção', occurrences: 'Ocorrências',
  documents: 'Documentos', reports: 'Relatórios',
}

function AccessCard() {
  const { data: user } = useSession()
  const modules = [...new Set(user?.permissions.map((p) => moduleLabels[p.split('.')[0] ?? ''] ?? p) ?? [])].sort((a, b) => a.localeCompare(b, 'pt-BR'))
  return (
    <Card>
      <CardHeader>
        <CardTitle className="flex items-center gap-2 text-base">
          <ShieldCheck className="size-4 text-primary" /> Seu acesso
        </CardTitle>
        <CardDescription>Perfis e áreas liberadas para o seu usuário.</CardDescription>
      </CardHeader>
      <CardContent className="space-y-4 text-sm">
        <div>
          <div className="mb-1.5 text-xs font-medium uppercase tracking-wide text-muted-foreground">Perfis</div>
          <div className="flex flex-wrap gap-1.5">
            {user?.roles.map((role) => (
              <span key={role} className="rounded-full bg-primary/10 px-2.5 py-0.5 text-xs font-medium text-primary">
                {role}
              </span>
            ))}
          </div>
        </div>
        <div>
          <div className="mb-1.5 text-xs font-medium uppercase tracking-wide text-muted-foreground">
            {user?.permissions.length ?? 0} permissões em {modules.length} áreas
          </div>
          <p className="text-muted-foreground">{modules.join(' · ')}</p>
        </div>
      </CardContent>
    </Card>
  )
}

function SessionsCard() {
  const sessions = useSessions()
  const revoke = useRevokeSession()

  const onRevoke = (sessionId: string) =>
    revoke.mutate(sessionId, {
      onSuccess: () => toast.success('Sessão encerrada.'),
      onError: (error) => toast.error(errorMessage(error)),
    })

  return (
    <Card>
      <CardHeader>
        <CardTitle className="flex items-center gap-2 text-base">
          <MonitorSmartphone className="size-4 text-primary" /> Sessões ativas
        </CardTitle>
        <CardDescription>Dispositivos conectados à sua conta. Encerre os que você não reconhece.</CardDescription>
      </CardHeader>
      <CardContent>
        {sessions.isPending ? (
          <LoadingBlock rows={2} />
        ) : sessions.isError ? (
          <ErrorState error={sessions.error} onRetry={() => void sessions.refetch()} />
        ) : sessions.data.length === 0 ? (
          <EmptyState title="Nenhuma sessão ativa" />
        ) : (
          <ul className="divide-y">
            {sessions.data.map((s) => (
              <li key={s.sessionId} className="flex items-center justify-between gap-4 py-3 first:pt-0 last:pb-0">
                <div className="min-w-0">
                  <div className="flex items-center gap-2 text-sm font-medium">
                    {describeUserAgent(s.userAgent)}
                    {s.isCurrent && (
                      <span className="rounded-full bg-success/10 px-2 py-0.5 text-[11px] font-medium text-success">Esta sessão</span>
                    )}
                  </div>
                  <div className="truncate text-xs text-muted-foreground">
                    Desde {formatDateTime(s.startedAt)} · última atividade {formatDateTime(s.lastActivityAt)}
                    {s.ipAddress ? ` · ${s.ipAddress}` : ''}
                  </div>
                </div>
                {!s.isCurrent && (
                  <Button variant="outline" size="sm" disabled={revoke.isPending && revoke.variables === s.sessionId} onClick={() => onRevoke(s.sessionId)}>
                    {revoke.isPending && revoke.variables === s.sessionId ? <Loader2 className="animate-spin" /> : <LogOut />}
                    Encerrar
                  </Button>
                )}
              </li>
            ))}
          </ul>
        )}
      </CardContent>
    </Card>
  )
}
