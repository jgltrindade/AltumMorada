import { cn } from '@/lib/utils'

/** Símbolo da marca: duas águas de telhado sobre um traço de horizonte (altum = alto; morada = lar). */
export function BrandMark({ className }: { className?: string }) {
  return (
    <svg viewBox="0 0 40 40" aria-hidden="true" className={cn('size-9', className)}>
      <rect width="40" height="40" rx="10" className="fill-current opacity-10" />
      <path d="M8 23 20 11l12 12" fill="none" stroke="currentColor" strokeWidth="3" strokeLinecap="round" strokeLinejoin="round" />
      <path d="M14 21v8h12v-8" fill="none" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" strokeLinejoin="round" opacity=".75" />
      <path d="M8 32h24" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" opacity=".45" />
    </svg>
  )
}

export function BrandWordmark({ className, inverted = false }: { className?: string; inverted?: boolean }) {
  return (
    <div className={cn('flex items-center gap-3', className)}>
      <BrandMark className={inverted ? 'text-white' : 'text-primary'} />
      <div className="leading-tight">
        <div className={cn('text-lg font-semibold tracking-tight', inverted ? 'text-white' : 'text-foreground')}>Altum Morada</div>
        <div className={cn('text-[11px] uppercase tracking-[0.18em]', inverted ? 'text-white/60' : 'text-muted-foreground')}>
          Gestão imobiliária
        </div>
      </div>
    </div>
  )
}
