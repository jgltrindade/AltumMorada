import type { ReactNode } from 'react'
import { Card, CardContent } from '@/components/ui/card'
import { cn } from '@/lib/utils'

/**
 * Indicador único: rótulo, valor (algarismos tabulares) e detalhe opcional. A cor apenas reforça o sentido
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
  detail?: ReactNode
  tone?: 'positive' | 'negative' | undefined
}) {
  return (
    <Card className="gap-1 py-5">
      <CardContent className="px-5">
        <div className="text-sm font-medium text-muted-foreground">{label}</div>
        <div
          className={cn(
            'mt-2 text-[1.75rem] leading-tight font-bold tracking-tight tabular-nums',
            tone === 'positive' && 'text-success',
            tone === 'negative' && 'text-destructive',
          )}
        >
          {value}
        </div>
        {detail && <div className="mt-1.5 text-[0.8125rem] text-muted-foreground">{detail}</div>}
      </CardContent>
    </Card>
  )
}
