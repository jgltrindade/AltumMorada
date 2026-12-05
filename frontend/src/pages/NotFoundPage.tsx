import { Link } from 'react-router'
import { Button } from '@/components/ui/button'

export function NotFoundPage() {
  return (
    <div className="grid min-h-svh place-items-center p-6 text-center">
      <div className="space-y-3">
        <p className="text-5xl font-semibold text-primary">404</p>
        <p className="text-muted-foreground">Página não encontrada.</p>
        <Button asChild variant="outline">
          <Link to="/">Voltar ao início</Link>
        </Button>
      </div>
    </div>
  )
}
