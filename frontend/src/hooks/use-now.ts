import { useEffect, useState } from 'react'

/** Instante atual (ms) atualizado a cada `intervalMs`: mantém a renderização pura e reage à passagem do tempo. */
export function useNow(intervalMs = 1000): number {
  const [now, setNow] = useState(() => Date.now())
  useEffect(() => {
    const id = window.setInterval(() => setNow(Date.now()), intervalMs)
    return () => window.clearInterval(id)
  }, [intervalMs])
  return now
}
