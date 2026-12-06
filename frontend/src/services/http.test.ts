import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, apiRequest, fileNameFromDisposition } from './http'

type Call = { url: string; init: RequestInit | undefined }

function json(status: number, body?: unknown): Response {
  return new Response(body === undefined ? null : JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })
}

describe('apiRequest', () => {
  let calls: Call[]

  beforeEach(() => {
    calls = []
    document.cookie = 'am_csrf=token-csrf; path=/'
  })

  afterEach(() => {
    vi.unstubAllGlobals()
    document.cookie = 'am_csrf=; expires=Thu, 01 Jan 1970 00:00:00 GMT; path=/'
  })

  function stubFetch(handler: (url: string, init?: RequestInit) => Response) {
    vi.stubGlobal('fetch', vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
      const url = String(input)
      calls.push({ url, init })
      return handler(url, init)
    }))
  }

  it('envia o cabeçalho CSRF do cookie em métodos que alteram estado, e não em GET', async () => {
    stubFetch(() => json(200, { ok: true }))
    await apiRequest('/api/x', { method: 'POST', body: { a: 1 } })
    await apiRequest('/api/y')
    const post = calls[0]!.init!.headers as Record<string, string>
    const get = calls[1]!.init!.headers as Record<string, string>
    expect(post['X-CSRF-Token']).toBe('token-csrf')
    expect(get['X-CSRF-Token']).toBeUndefined()
    expect(calls[0]!.init!.credentials).toBe('same-origin')
  })

  it('em 401 renova a sessão uma única vez e repete a requisição', async () => {
    let attempts = 0
    stubFetch((url) => {
      if (url === '/api/auth/refresh') return json(200, {})
      attempts++
      return attempts === 1 ? json(401, { code: 'x' }) : json(200, { valor: 42 })
    })
    await expect(apiRequest<{ valor: number }>('/api/dados')).resolves.toEqual({ valor: 42 })
    expect(calls.filter((c) => c.url === '/api/auth/refresh')).toHaveLength(1)
  })

  it('requisições simultâneas com 401 compartilham a mesma renovação', async () => {
    const seen = new Set<string>()
    stubFetch((url) => {
      if (url === '/api/auth/refresh') return json(200, {})
      if (!seen.has(url)) {
        seen.add(url)
        return json(401)
      }
      return json(200, { url })
    })
    await Promise.all([apiRequest('/api/a'), apiRequest('/api/b'), apiRequest('/api/c')])
    expect(calls.filter((c) => c.url === '/api/auth/refresh')).toHaveLength(1)
  })

  it('não tenta renovar quando skipRefresh está ativo', async () => {
    stubFetch(() => json(401, { title: 'Credenciais inválidas', code: 'auth.invalid_credentials' }))
    const error = await apiRequest('/api/auth/login', { method: 'POST', skipRefresh: true }).catch((e: unknown) => e)
    expect(error).toBeInstanceOf(ApiError)
    expect((error as ApiError).code).toBe('auth.invalid_credentials')
    expect(calls.some((c) => c.url === '/api/auth/refresh')).toBe(false)
  })

  it('converte ValidationProblemDetails em erros por campo', async () => {
    stubFetch(() => json(400, { title: 'Verifique os dados', code: 'validation', errors: { email: ['E-mail inválido.'] } }))
    const error = (await apiRequest('/api/users', { method: 'POST', body: {} }).catch((e: unknown) => e)) as ApiError
    expect(error.status).toBe(400)
    expect(error.fieldErrors).toEqual({ email: ['E-mail inválido.'] })
  })

  it('falha de rede vira ApiError com status 0 e mensagem amigável', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => {
      throw new TypeError('Failed to fetch')
    }))
    const error = (await apiRequest('/api/x').catch((e: unknown) => e)) as ApiError
    expect(error.status).toBe(0)
    expect(error.message).toMatch(/conectar ao servidor/)
  })
})

describe('fileNameFromDisposition', () => {
  it('prefere filename* em UTF-8 e aceita o filename simples', () => {
    expect(fileNameFromDisposition("attachment; filename=\"Laudo tecnico.pdf\"; filename*=UTF-8''Laudo%20t%C3%A9cnico.pdf")).toBe('Laudo técnico.pdf')
    expect(fileNameFromDisposition('attachment; filename=contrato.pdf')).toBe('contrato.pdf')
    expect(fileNameFromDisposition(null)).toBeNull()
  })
})
