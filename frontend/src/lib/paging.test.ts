import { describe, expect, it } from 'vitest'
import { positiveInt, toQueryString } from './paging'

describe('paging helpers', () => {
  it('monta query string ignorando vazios', () => {
    expect(toQueryString({ search: 'ana', isActive: false, roleId: null, page: 2, empty: '' })).toBe('?search=ana&isActive=false&page=2')
    expect(toQueryString({ a: undefined })).toBe('')
  })

  it('lê inteiros positivos com padrão', () => {
    expect(positiveInt('3', 1)).toBe(3)
    expect(positiveInt('0', 1)).toBe(1)
    expect(positiveInt('-2', 1)).toBe(1)
    expect(positiveInt('abc', 1)).toBe(1)
    expect(positiveInt(null, 5)).toBe(5)
  })
})
