import { Badge } from '@/components/ui/badge'
import {
  COMPOSITION_LABEL,
  OFFER_STATUS_LABEL,
  PROPERTY_STATUS_LABEL,
  type Composition,
  type OfferStatus,
  type PropertyStatus,
} from '@/features/shared/real-estate'
import { cn } from '@/lib/utils'

const propertyStatusStyle: Record<PropertyStatus, string> = {
  EmCaptacao: 'bg-primary/10 text-primary',
  Ativo: 'bg-success/10 text-success',
  Indisponivel: 'bg-warning/15 text-foreground',
  Inativo: 'bg-muted text-muted-foreground',
}

export function PropertyStatusBadge({ status }: { status: PropertyStatus }) {
  return <Badge className={propertyStatusStyle[status]}>{PROPERTY_STATUS_LABEL[status]}</Badge>
}

const offerStatusStyle: Record<OfferStatus, string> = {
  Rascunho: 'bg-muted text-muted-foreground',
  Disponivel: 'bg-success/10 text-success',
  Reservada: 'bg-primary/10 text-primary',
  Suspensa: 'bg-warning/15 text-foreground',
  Vendida: 'bg-primary text-primary-foreground',
  Alugada: 'bg-primary text-primary-foreground',
  Encerrada: 'bg-muted text-muted-foreground line-through decoration-muted-foreground/40',
}

export function OfferStatusBadge({ status }: { status: OfferStatus }) {
  return <Badge className={offerStatusStyle[status]}>{OFFER_STATUS_LABEL[status]}</Badge>
}

export function CompositionBadge({ composition, className }: { composition: Composition; className?: string }) {
  return (
    <Badge
      className={cn(
        composition === 'Completa' ? 'bg-success/10 text-success' : composition === 'Pendente' ? 'bg-warning/15 text-foreground' : 'bg-destructive/10 text-destructive',
        className,
      )}
    >
      {COMPOSITION_LABEL[composition]}
    </Badge>
  )
}
