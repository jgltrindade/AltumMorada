import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useState } from 'react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '@/services/http'
import { ConfirmDialog } from './ConfirmDialog'

function Harness({ onConfirm }: { onConfirm: () => Promise<unknown> }) {
  const [open, setOpen] = useState(true)
  return (
    <ConfirmDialog open={open} onOpenChange={setOpen} title="Desativar Ana?" description="Ela perde o acesso." confirmLabel="Desativar" destructive onConfirm={onConfirm} />
  )
}

describe('ConfirmDialog', () => {
  it('fecha após confirmar com sucesso', async () => {
    const onConfirm = vi.fn().mockResolvedValue(undefined)
    render(<Harness onConfirm={onConfirm} />)
    await userEvent.click(screen.getByRole('button', { name: 'Desativar' }))
    expect(onConfirm).toHaveBeenCalledOnce()
    await waitFor(() => expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument())
  })

  it('permanece aberto e mostra o erro do servidor', async () => {
    const onConfirm = vi.fn().mockRejectedValue(new ApiError(422, 'Não é possível desativar o último administrador ativo.', 'users.last_admin'))
    render(<Harness onConfirm={onConfirm} />)
    await userEvent.click(screen.getByRole('button', { name: 'Desativar' }))
    expect(await screen.findByRole('alert')).toHaveTextContent('último administrador')
    expect(screen.getByRole('alertdialog')).toBeInTheDocument()
  })
})
