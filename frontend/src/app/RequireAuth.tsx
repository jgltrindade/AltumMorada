import { Navigate, Outlet, useLocation } from 'react-router'
import { ErrorState, FullScreenLoader } from '@/components/feedback/States'
import { useSession } from '@/features/auth/hooks'

/** Protege rotas no frontend (apenas experiência de uso: a autorização real é sempre do backend). */
export function RequireAuth() {
  const session = useSession()
  const location = useLocation()

  if (session.isPending) return <FullScreenLoader label="Verificando sessão…" />
  if (session.isError) {
    return (
      <div className="grid min-h-svh place-items-center p-6">
        <div className="w-full max-w-md">
          <ErrorState error={session.error} onRetry={() => void session.refetch()} />
        </div>
      </div>
    )
  }
  if (!session.data) {
    const redirect = location.pathname + location.search
    return <Navigate to={`/login${redirect !== '/' ? `?redirect=${encodeURIComponent(redirect)}` : ''}`} replace />
  }
  if (session.data.mustChangePassword && location.pathname !== '/alterar-senha') {
    return <Navigate to="/alterar-senha" replace />
  }
  return <Outlet />
}
