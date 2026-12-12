import { useEffect, useRef } from 'react'
import { cn } from '@/lib/utils'
import { WAVE_LAYERS, wavePath } from '@/lib/waves'

/**
 * Divisa em ondas animadas entre a foto e o conteúdo (tela de login). Horizontal no celular (foto em cima) e
 * vertical a partir de `lg` (foto à esquerda). Cada camada é a soma de componentes senoidais que andam com
 * velocidades diferentes e cuja altura "respira" no tempo: a interferência faz as cristas subirem e descerem
 * enquanto avançam, como água. O contorno é recalculado a cada quadro (requestAnimationFrame, que pausa com a
 * aba oculta); com "reduzir movimento" o desenho fica parado.
 */

export function WaveDivider({ className }: { className?: string }) {
  const svgRef = useRef<SVGSVGElement>(null)
  const pathRefs = useRef<(SVGPathElement | null)[]>([])

  useEffect(() => {
    const svg = svgRef.current
    if (!svg) return
    const vertical = window.matchMedia?.('(min-width: 64rem)')
    const reduce = window.matchMedia?.('(prefers-reduced-motion: reduce)')
    const size = { width: 0, height: 0 }
    const start = performance.now()
    let frame = 0

    const draw = (t: number) => {
      const isVertical = vertical?.matches ?? false
      const length = isVertical ? size.height : size.width
      if (!length) return
      WAVE_LAYERS.forEach((layer, i) => pathRefs.current[i]?.setAttribute('d', wavePath(layer, length, t, isVertical)))
    }
    const loop = (now: number) => {
      draw((now - start) / 1000)
      frame = requestAnimationFrame(loop)
    }
    const restart = () => {
      cancelAnimationFrame(frame)
      if (reduce?.matches) draw(0)
      else frame = requestAnimationFrame(loop)
    }
    const measure = () => {
      const rect = svg.getBoundingClientRect()
      size.width = Math.round(rect.width)
      size.height = Math.round(rect.height)
      svg.setAttribute('viewBox', `0 0 ${size.width || 1} ${size.height || 1}`)
      if (reduce?.matches) draw(0)
    }

    measure()
    const observer = typeof ResizeObserver === 'undefined' ? null : new ResizeObserver(measure)
    observer?.observe(svg)
    reduce?.addEventListener('change', restart)
    vertical?.addEventListener('change', measure)
    restart()
    return () => {
      cancelAnimationFrame(frame)
      observer?.disconnect()
      reduce?.removeEventListener('change', restart)
      vertical?.removeEventListener('change', measure)
    }
  }, [])

  return (
    <svg
      ref={svgRef}
      aria-hidden="true"
      preserveAspectRatio="none"
      className={cn(
        // SVG posicionado não estica pelas bordas (tamanho intrínseco 300×150): largura/altura explícitas.
        'pointer-events-none absolute inset-x-0 -bottom-px h-20 w-full',
        'lg:inset-x-auto lg:inset-y-0 lg:-right-px lg:h-full lg:w-20',
        className,
      )}
    >
      {WAVE_LAYERS.map((layer, i) => (
        <path
          key={layer.base}
          ref={(el) => {
            pathRefs.current[i] = el
          }}
          className="fill-background"
          opacity={layer.opacity}
        />
      ))}
    </svg>
  )
}
