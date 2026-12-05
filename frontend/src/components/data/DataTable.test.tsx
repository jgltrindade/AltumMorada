import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '@/services/http'
import { DataTable, type Column } from './DataTable'

type Row = { id: number; name: string }
const columns: Column<Row>[] = [{ id: 'name', header: 'Nome', cell: (r) => r.name }]
const base = { label: 'Pessoas', columns, getRowId: (r: Row) => r.id, onRetry: () => {}, empty: <p>Vazio</p> }

describe('DataTable', () => {
  it('mostra esqueleto enquanto carrega', () => {
    render(<DataTable {...base} rows={undefined} isPending error={null} />)
    expect(screen.getByRole('table', { name: 'Pessoas' }).closest('[aria-busy]')).toHaveAttribute('aria-busy', 'true')
  })

  it('mostra o estado vazio', () => {
    render(<DataTable {...base} rows={[]} isPending={false} error={null} />)
    expect(screen.getByText('Vazio')).toBeInTheDocument()
  })

  it('mostra erro com nova tentativa', async () => {
    const onRetry = vi.fn()
    render(<DataTable {...base} onRetry={onRetry} rows={undefined} isPending={false} error={new ApiError(500, 'Falhou no servidor.')} />)
    expect(screen.getByRole('alert')).toHaveTextContent('Falhou no servidor.')
    await userEvent.click(screen.getByRole('button', { name: /tentar novamente/i }))
    expect(onRetry).toHaveBeenCalledOnce()
  })

  it('renderiza linhas e paginação', async () => {
    const onPageChange = vi.fn()
    render(
      <DataTable
        {...base}
        rows={[{ id: 1, name: 'Ana' }, { id: 2, name: 'Bruno' }]}
        isPending={false}
        error={null}
        pagination={{ page: 1, pageSize: 2, totalCount: 5, onPageChange }}
      />,
    )
    expect(screen.getByText('Ana')).toBeInTheDocument()
    expect(screen.getByText('Mostrando 1–2 de 5')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Página anterior' })).toBeDisabled()
    await userEvent.click(screen.getByRole('button', { name: 'Próxima página' }))
    expect(onPageChange).toHaveBeenCalledWith(2)
  })
})
