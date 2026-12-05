import { ChevronLeft, ChevronRight } from 'lucide-react'
import { Button } from '@/components/ui/button'

export interface PaginationState {
  page: number
  pageSize: number
  totalCount: number
  onPageChange: (page: number) => void
}

const numberFormat = new Intl.NumberFormat('pt-BR')

export function TablePagination({ page, pageSize, totalCount, onPageChange }: PaginationState) {
  const totalPages = Math.max(1, Math.ceil(totalCount / pageSize))
  const from = totalCount === 0 ? 0 : (page - 1) * pageSize + 1
  const to = Math.min(page * pageSize, totalCount)

  return (
    <div className="flex flex-col items-center justify-between gap-3 border-t px-4 py-3 text-sm sm:flex-row">
      <p className="text-muted-foreground" aria-live="polite">
        {totalCount === 0
          ? 'Nenhum registro'
          : `Mostrando ${numberFormat.format(from)}–${numberFormat.format(to)} de ${numberFormat.format(totalCount)}`}
      </p>
      <div className="flex items-center gap-2">
        <span className="text-muted-foreground">
          Página {page} de {totalPages}
        </span>
        <Button variant="outline" size="icon-sm" onClick={() => onPageChange(page - 1)} disabled={page <= 1} aria-label="Página anterior">
          <ChevronLeft />
        </Button>
        <Button variant="outline" size="icon-sm" onClick={() => onPageChange(page + 1)} disabled={page >= totalPages} aria-label="Próxima página">
          <ChevronRight />
        </Button>
      </div>
    </div>
  )
}
