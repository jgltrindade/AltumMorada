import { Card, CardContent } from '@/components/ui/card'
import { cn } from '@/lib/utils'

/**
 * Indicador único: rótulo, valor (algarismos proporcionais) e detalhe opcional. A cor apenas reforça o sentido
 * (positivo/negativo); o rótulo e o detalhe dizem o estado.
 */
export function StatTile({
  label,
  value,
  detail,
  tone,
}: {
  label: string
  value: string
  detail?: string | undefined
  tone?: 'positive' | 'negative' | undefined
}) {
  return (
    <Card className="gap-1 py-4">
      <CardContent className="px-4">
        <div className="text-xs text-muted-foreground">{label}</div>
        <div className={cn('mt-1 text-2xl font-semibold tracking-tight', tone === 'positive' && 'text-success', tone === 'negative' && 'text-destructive')}>
          {value}
        </div>
        {detail && <div className="mt-0.5 text-xs text-muted-foreground">{detail}</div>}
      </CardContent>
    </Card>
  )
}
