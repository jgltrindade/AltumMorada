import { KeyRound, Loader2, LogOut } from 'lucide-react'
import { Link, Outlet, useNavigate } from 'react-router'
import { toast } from 'sonner'
import { BrandWordmark } from '@/components/brand/BrandMark'
import { Button } from '@/components/ui/button'
import { useLogout, useSession } from '@/features/auth/hooks'

/**
 * Layout provisório da Fase 2 (cabeçalho com usuário e saída).
 * A navegação lateral completa e o design system são entregues na Fase 3.
 */
export function AppLayout() {
  const { data: user } = useSession()
  const logout = useLogout()
  const navigate = useNavigate()

  const onLogout = () =>
    logout.mutate(undefined, {
      onSuccess: () => navigate('/login', { replace: true }),
      onError: () => {
        toast.error('Não foi possível encerrar a sessão no servidor.')
        navigate('/login', { replace: true })
      },
    })

  return (
    <div className="min-h-svh bg-background">
      <header className="sticky top-0 z-10 border-b bg-card/90 backdrop-blur">
        <div className="mx-auto flex h-16 max-w-6xl items-center justify-between gap-4 px-4 sm:px-6">
          <Link to="/" aria-label="Início">
            <BrandWordmark />
          </Link>
          <div className="flex items-center gap-2">
            <div className="hidden text-right sm:block">
              <div className="text-sm font-medium leading-tight">{user?.name}</div>
              <div className="text-xs text-muted-foreground">{user?.roles.join(', ')}</div>
            </div>
            <Button variant="ghost" size="icon" asChild title="Alterar senha">
              <Link to="/alterar-senha" aria-label="Alterar senha">
                <KeyRound />
              </Link>
            </Button>
            <Button variant="outline" size="sm" onClick={onLogout} disabled={logout.isPending}>
              {logout.isPending ? <Loader2 className="animate-spin" /> : <LogOut />}
              Sair
            </Button>
          </div>
        </div>
      </header>
      <main className="mx-auto max-w-6xl px-4 py-8 sm:px-6">
        <Outlet />
      </main>
    </div>
  )
}
