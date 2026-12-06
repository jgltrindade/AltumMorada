import { useEffect, useEffectEvent, useState } from 'react'
import { useSearchParams } from 'react-router'
import { useDebouncedValue } from './use-debounced-value'

/**
 * Filtros de listagem guardados na URL (compartilháveis e preservados no "voltar").
 * Qualquer mudança que não informe `page` volta para a primeira página.
 */
export function useUrlFilters() {
  const [searchParams, setSearchParams] = useSearchParams()
  const update = (changes: Record<string, string | number | null | undefined>) =>
    setSearchParams(
      (prev) => {
        const next = new URLSearchParams(prev)
        for (const [key, value] of Object.entries(changes)) {
          if (key === 'page') continue
          if (value === null || value === undefined || value === '') next.delete(key)
          else next.set(key, String(value))
        }
        const page = Number(changes.page ?? 1)
        if (page > 1) next.set('page', String(page))
        else next.delete('page')
        return next
      },
      { replace: true },
    )
  return { searchParams, update }
}

/** Texto de busca com debounce que grava em `?q=` quando o usuário para de digitar. */
export function useSearchText(current: string, onSettled: (text: string) => void) {
  const [text, setText] = useState(current)
  const debounced = useDebouncedValue(text)
  const settle = useEffectEvent((value: string) => {
    if (value !== current) onSettled(value)
  })
  useEffect(() => settle(debounced), [debounced])
  return [text, setText] as const
}

/** Volta para a última página existente quando o total diminui (ex.: após filtros ou exclusões). */
export function useClampPage(totalCount: number | undefined, pageSize: number, page: number, isFetching: boolean, goTo: (page: number) => void) {
  const totalPages = totalCount === undefined ? 1 : Math.max(1, Math.ceil(totalCount / pageSize))
  const outOfRange = totalCount !== undefined && !isFetching && page > totalPages
  const go = useEffectEvent((p: number) => goTo(p))
  useEffect(() => {
    if (outOfRange) go(totalPages)
  }, [outOfRange, totalPages])
}
