import type { ReactNode } from 'react'
import { ErrorState } from '@/components/feedback/States'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { cn } from '@/lib/utils'
import { TablePagination, type PaginationState } from './TablePagination'

export interface Column<T> {
  id: string
  header: ReactNode
  cell: (row: T) => ReactNode
  className?: string
}

interface DataTableProps<T> {
  /** Rótulo acessível da tabela. */
  label: string
  columns: Column<T>[]
  rows: T[] | undefined
  getRowId: (row: T) => string | number
  isPending: boolean
  /** Recarregando com dados anteriores visíveis (troca de página/filtro). */
  isFetching?: boolean
  error: unknown
  onRetry: () => void
  /** Conteúdo exibido quando não há linhas (use EmptyState). */
  empty: ReactNode
  pagination?: PaginationState
  skeletonRows?: number
}

/**
 * Tabela de dados paginada no servidor com os quatro estados obrigatórios:
 * carregando (skeleton), erro (com nova tentativa), vazio e dados.
 */
export function DataTable<T>({
  label,
  columns,
  rows,
  getRowId,
  isPending,
  isFetching = false,
  error,
  onRetry,
  empty,
  pagination,
  skeletonRows = 6,
}: DataTableProps<T>) {
  if (error && !rows) {
    return <ErrorState error={error} onRetry={onRetry} />
  }
  if (!isPending && rows && rows.length === 0) {
    return <>{empty}</>
  }

  return (
    <div className="overflow-hidden rounded-lg border bg-card">
      <div className={cn('transition-opacity', isFetching && !isPending && 'opacity-60')} aria-busy={isPending || isFetching}>
        <Table aria-label={label}>
          <TableHeader>
            <TableRow className="bg-muted/40 hover:bg-muted/40">
              {columns.map((c) => (
                <TableHead key={c.id} className={cn('h-10 px-4 text-xs font-medium uppercase tracking-wide text-muted-foreground', c.className)}>
                  {c.header}
                </TableHead>
              ))}
            </TableRow>
          </TableHeader>
          <TableBody>
            {isPending || !rows
              ? Array.from({ length: skeletonRows }, (_, i) => (
                  <TableRow key={i} className="hover:bg-transparent">
                    {columns.map((c) => (
                      <TableCell key={c.id} className={cn('px-4 py-3', c.className)}>
                        <Skeleton className="h-4 w-full max-w-40" />
                      </TableCell>
                    ))}
                  </TableRow>
                ))
              : rows.map((row) => (
                  <TableRow key={getRowId(row)}>
                    {columns.map((c) => (
                      <TableCell key={c.id} className={cn('px-4 py-3', c.className)}>
                        {c.cell(row)}
                      </TableCell>
                    ))}
                  </TableRow>
                ))}
          </TableBody>
        </Table>
      </div>
      {pagination && !isPending && <TablePagination {...pagination} />}
    </div>
  )
}
