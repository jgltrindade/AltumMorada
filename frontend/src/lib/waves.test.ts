import { DEPTH, WAVE_LAYERS, waveEdge, wavePath, type Layer } from './waves'

function frontLayer(): Layer {
  const layer = WAVE_LAYERS.at(-1)
  if (!layer) throw new Error('sem camadas')
  return layer
}
const front = frontLayer()
const coords = (d: string) => [...d.matchAll(/(-?\d+(?:\.\d+)?) (-?\d+(?:\.\d+)?)/g)].map((m) => [Number(m[1]), Number(m[2])])

describe('ondas da tela de login', () => {
  it('a borda fica dentro da faixa em qualquer instante', () => {
    for (const layer of WAVE_LAYERS)
      for (let t = 0; t < 60; t += 0.7)
        for (let s = 0; s < 1200; s += 13) {
          const p = waveEdge(layer, s, t)
          expect(p).toBeGreaterThan(0)
          expect(p).toBeLessThan(DEPTH)
        }
  })

  it('a forma muda com o tempo (não é só deslocada): a crista sobe e desce', () => {
    // Acompanha um ponto que anda junto com a componente principal: se a onda fosse rígida, a altura não mudaria.
    const speed = front.terms[0]?.[2] ?? 0
    const heights = [0, 2, 4, 6].map((t) => waveEdge(front, 100 + speed * t, t))
    expect(Math.max(...heights) - Math.min(...heights)).toBeGreaterThan(2)
  })

  it('fecha o contorno do lado do conteúdo nas duas orientações', () => {
    const vertical = wavePath(front, 300, 1, true)
    const horizontal = wavePath(front, 300, 1, false)
    expect(vertical).toMatch(new RegExp(`H${DEPTH}V0Z$`))
    expect(horizontal).toMatch(new RegExp(`V${DEPTH}H0Z$`))
    expect(coords(vertical).at(-1)?.[1]).toBeGreaterThanOrEqual(300)
    expect(coords(horizontal).at(-1)?.[0]).toBeGreaterThanOrEqual(300)
  })
})
