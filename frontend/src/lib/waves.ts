// Ondas da divisa da tela de login (components/brand/WaveDivider.tsx): contorno calculado a cada quadro.

/** [amplitude px, comprimento de onda px, velocidade px/s, fase, ritmo da respiração rad/s] */
export type Term = readonly [amp: number, wavelength: number, speed: number, phase: number, breathe: number]
export type Layer = { base: number; opacity: number; terms: readonly Term[] }

/** Espessura da faixa (px), igual a `h-20` / `lg:w-20`. `base` = distância média da borda até o lado da foto. */
export const DEPTH = 80
const STEP = 5
export const WAVE_LAYERS: readonly Layer[] = [
  // trás: translúcida, avança para dentro da foto e corre no sentido contrário
  { base: 24, opacity: 0.22, terms: [[7, 310, -24, 0.4, 0.31], [5, 175, -38, 1.9, 0.47], [2.5, 97, -17, 4.1, 0.73]] },
  { base: 32, opacity: 0.45, terms: [[7, 265, 29, 2.2, 0.37], [4.5, 152, 44, 0.3, 0.53], [2.5, 83, 21, 5, 0.83]] },
  // frente: sólida, é a borda do formulário
  { base: 40, opacity: 1, terms: [[8, 345, 33, 1.1, 0.29], [5.5, 193, 50, 3.6, 0.41], [2.5, 107, 23, 0.7, 0.67]] },
]

/** Posição da borda (px a partir do lado da foto) no ponto `s` ao longo da divisa, no instante `t` (s). */
export function waveEdge(layer: Layer, s: number, t: number): number {
  let p = layer.base
  for (const [amp, wavelength, speed, phase, breathe] of layer.terms) {
    const height = amp * (0.7 + 0.3 * Math.sin(breathe * t + phase))
    p += height * Math.sin(((2 * Math.PI) / wavelength) * (s - speed * t) + phase)
  }
  return p
}

/** Contorno fechado: a borda ondulada e o preenchimento até o lado do conteúdo. */
export function wavePath(layer: Layer, length: number, t: number, vertical: boolean): string {
  const points: string[] = []
  for (let s = 0; s <= length + STEP; s += STEP) {
    const p = waveEdge(layer, s, t).toFixed(1)
    points.push(vertical ? `${p} ${s}` : `${s} ${p}`)
  }
  return vertical
    ? `M${points.join('L')}H${DEPTH}V0Z`
    : `M${points.join('L')}V${DEPTH}H0Z`
}

