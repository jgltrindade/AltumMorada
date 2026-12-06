import { AlertCircle, CheckCircle2, Loader2, QrCode } from 'lucide-react'
import { useState } from 'react'
import { Link, useSearchParams } from 'react-router'
import { BrandWordmark } from '@/components/brand/BrandMark'
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { useSession } from '@/features/auth/hooks'
import { useConfirmPresence } from '@/features/commercial/hooks'
import type { PresenceConfirmResult } from '@/features/commercial/schemas'
import { errorMessage } from '@/lib/errors'
import { formatDateTime } from '@/lib/format'

/**
 * Destino do QR de presença (celular do corretor). A confirmação exige um toque explícito: abrir o link não
 * altera nada. O token sai da URL depois de lido, para não ficar no histórico.
 */
export function PresenceConfirmPage() {
  const { data: me } = useSession()
  const [searchParams, setSearchParams] = useSearchParams()
  const [token] = useState(() => searchParams.get('t')?.trim() ?? '')
  const confirm = useConfirmPresence()
  const [result, setResult] = useState<PresenceConfirmResult | null>(null)

  const submit = async () => {
    try {
      setResult(await confirm.mutateAsync(token))
      setSearchParams({}, { replace: true })
    } catch {
      // Exibido abaixo via confirm.error.
    }
  }

  return (
    <div className="flex min-h-svh flex-col items-center bg-muted/30 px-4 py-8">
      <BrandWordmark />
      <Card className="mt-8 w-full max-w-sm">
        {result ? (
          <>
            <CardHeader className="justify-items-center text-center">
              <CheckCircle2 className="size-12 text-success" />
              <CardTitle className="text-xl">{result.rejoined ? 'Presença confirmada' : 'Presença renovada'}</CardTitle>
              <CardDescription>
                {result.rejoined ? 'Você entrou no fim da fila de atendimento.' : 'Você manteve sua posição na fila.'} Válida até{' '}
                {formatDateTime(result.expiresAt)}.
              </CardDescription>
            </CardHeader>
            <CardContent className="space-y-3 text-center">
              {result.distributed > 0 && (
                <p className="rounded-md bg-success/10 px-3 py-2 text-sm">
                  {result.distributed} lead(s) pendente(s) foram distribuídos agora pela roleta.
                </p>
              )}
              <Button className="w-full" asChild>
                <Link to="/leads">Ver meus leads</Link>
              </Button>
              <Button variant="outline" className="w-full" asChild>
                <Link to="/roleta">Ver fila</Link>
              </Button>
            </CardContent>
          </>
        ) : (
          <>
            <CardHeader className="justify-items-center text-center">
              <QrCode className="size-10 text-primary" />
              <CardTitle className="text-xl">Confirmar presença</CardTitle>
              <CardDescription>{me ? `Olá, ${me.name}.` : null} Ao confirmar, você entra na fila da roleta de leads.</CardDescription>
            </CardHeader>
            <CardContent className="space-y-4">
              {!token ? (
                <Alert variant="destructive">
                  <AlertCircle />
                  <AlertTitle>Link sem código</AlertTitle>
                  <AlertDescription>Leia novamente o QR exibido na tela de presença da imobiliária.</AlertDescription>
                </Alert>
              ) : (
                <>
                  {confirm.error && (
                    <Alert variant="destructive">
                      <AlertCircle />
                      <AlertTitle>Não foi possível confirmar</AlertTitle>
                      <AlertDescription>{errorMessage(confirm.error)}</AlertDescription>
                    </Alert>
                  )}
                  <Button size="lg" className="h-12 w-full text-base" onClick={() => void submit()} disabled={confirm.isPending}>
                    {confirm.isPending && <Loader2 className="animate-spin" />}
                    Confirmar presença
                  </Button>
                </>
              )}
              <Button variant="ghost" className="w-full" asChild>
                <Link to="/">Ir para o início</Link>
              </Button>
            </CardContent>
          </>
        )}
      </Card>
    </div>
  )
}
