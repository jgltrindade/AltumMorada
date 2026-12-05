import { describe, expect, it } from 'vitest'
import { groupByModule } from './schemas'

describe('groupByModule', () => {
  it('agrupa mantendo a ordem de chegada', () => {
    const groups = groupByModule([
      { code: 'a.read', module: 'A', description: '' },
      { code: 'b.read', module: 'B', description: '' },
      { code: 'a.write', module: 'A', description: '' },
    ])
    expect(groups.map((g) => [g.module, g.items.map((i) => i.code)])).toEqual([
      ['A', ['a.read', 'a.write']],
      ['B', ['b.read']],
    ])
  })
})
