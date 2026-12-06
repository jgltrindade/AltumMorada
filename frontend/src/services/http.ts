/**
 * Cliente HTTP da API. Regras (docs/architecture.md §6):
 * - mesma origem (/api), cookies HttpOnly enviados automaticamente; nenhum token é lido pelo JavaScript;
 * - cabeçalho X-CSRF-Token copiado do cookie am_csrf em métodos que alteram estado;
 * - em 401, tenta UMA renovação de sessão (compartilhada entre requisições simultâneas) e repete a requisição.
 */

export type FieldErrors = Record<string, string[]>

export class ApiError extends Error {
  readonly status: number
  readonly code: string | undefined
  readonly fieldErrors: FieldErrors

  constructor(status: number, message: string, code?: string, fieldErrors: FieldErrors = {}) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.code = code
    this.fieldErrors = fieldErrors
  }
}

type Method = 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE'

export interface RequestOptions {
  method?: Method
  body?: unknown
  signal?: AbortSignal
  /** Não tentar renovar a sessão em 401 (usado pelos próprios endpoints de autenticação). */
  skipRefresh?: boolean
}

const CSRF_COOKIE = 'am_csrf'
const CSRF_HEADER = 'X-CSRF-Token'

function readCookie(name: string): string | undefined {
  const match = document.cookie.split('; ').find((c) => c.startsWith(`${name}=`))
  return match ? decodeURIComponent(match.slice(name.length + 1)) : undefined
}

let csrfPromise: Promise<void> | null = null
async function ensureCsrf(): Promise<void> {
  if (readCookie(CSRF_COOKIE)) return
  csrfPromise ??= fetch('/api/auth/csrf', { credentials: 'same-origin' })
    .then(() => undefined)
    .finally(() => {
      csrfPromise = null
    })
  await csrfPromise
}

let refreshPromise: Promise<boolean> | null = null
/** Renova a sessão uma única vez para todas as requisições que receberam 401 ao mesmo tempo. */
export function refreshSession(): Promise<boolean> {
  refreshPromise ??= (async () => {
    try {
      await ensureCsrf()
      const response = await fetch('/api/auth/refresh', {
        method: 'POST',
        credentials: 'same-origin',
        headers: { [CSRF_HEADER]: readCookie(CSRF_COOKIE) ?? '' },
      })
      if (response.ok) return true
      // Outra aba renovou primeiro: o cookie novo já está no navegador.
      const problem = await parseJson(response)
      return response.status === 401 && isRecord(problem) && problem.code === 'auth.refresh_concurrent'
    } catch {
      return false
    } finally {
      queueMicrotask(() => {
        refreshPromise = null
      })
    }
  })()
  return refreshPromise
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null
}

async function parseJson(response: Response): Promise<unknown> {
  const text = await response.text()
  if (!text) return undefined
  try {
    return JSON.parse(text) as unknown
  } catch {
    return undefined
  }
}

function toApiError(status: number, payload: unknown): ApiError {
  if (!isRecord(payload)) {
    return new ApiError(status, status >= 500 ? 'Erro inesperado no servidor.' : 'Não foi possível concluir a operação.')
  }
  const title = typeof payload.title === 'string' ? payload.title : 'Não foi possível concluir a operação.'
  const code = typeof payload.code === 'string' ? payload.code : undefined
  const fieldErrors: FieldErrors = {}
  if (isRecord(payload.errors)) {
    for (const [key, value] of Object.entries(payload.errors)) {
      if (Array.isArray(value)) fieldErrors[key] = value.filter((v): v is string => typeof v === 'string')
    }
  }
  return new ApiError(status, title, code, fieldErrors)
}

async function send(path: string, options: RequestOptions): Promise<Response> {
  const method = options.method ?? 'GET'
  const headers: Record<string, string> = { Accept: 'application/json' }
  if (method !== 'GET') {
    await ensureCsrf()
    headers[CSRF_HEADER] = readCookie(CSRF_COOKIE) ?? ''
  }
  const isForm = options.body instanceof FormData
  // FormData: o navegador define o Content-Type multipart com o boundary.
  if (options.body !== undefined && !isForm) headers['Content-Type'] = 'application/json'
  return fetch(path, {
    method,
    headers,
    credentials: 'same-origin',
    body: options.body === undefined ? undefined : isForm ? (options.body as FormData) : JSON.stringify(options.body),
    signal: options.signal,
  })
}

/** Executa a requisição e devolve o corpo JSON (ou undefined para 204). Lança ApiError em falha. */
export async function apiRequest<T>(path: string, options: RequestOptions = {}): Promise<T> {
  let response: Response
  try {
    response = await send(path, options)
    if (response.status === 401 && !options.skipRefresh && (await refreshSession())) {
      response = await send(path, options)
    }
  } catch (error) {
    if (error instanceof DOMException && error.name === 'AbortError') throw error
    throw new ApiError(0, 'Não foi possível conectar ao servidor. Verifique a rede e tente novamente.')
  }

  const payload = await parseJson(response)
  if (!response.ok) throw toApiError(response.status, payload)
  return payload as T
}

export interface DownloadedFile {
  blob: Blob
  fileName: string | null
}

/** Nome do arquivo do Content-Disposition (prefere filename* em UTF-8). */
export function fileNameFromDisposition(header: string | null): string | null {
  if (!header) return null
  const star = /filename\*\s*=\s*(?:UTF-8|utf-8)''([^;]+)/.exec(header)
  if (star?.[1]) {
    try {
      return decodeURIComponent(star[1].trim())
    } catch {
      // segue para o filename simples
    }
  }
  const plain = /filename\s*=\s*"?([^";]+)"?/.exec(header)
  return plain?.[1]?.trim() || null
}

/** Baixa um arquivo da API (mesmas regras de sessão de apiRequest). O conteúdo nunca é interpretado pelo navegador. */
export async function apiDownload(path: string, signal?: AbortSignal): Promise<DownloadedFile> {
  const options: RequestOptions = { signal }
  let response: Response
  try {
    response = await send(path, options)
    if (response.status === 401 && (await refreshSession())) response = await send(path, options)
  } catch (error) {
    if (error instanceof DOMException && error.name === 'AbortError') throw error
    throw new ApiError(0, 'Não foi possível conectar ao servidor. Verifique a rede e tente novamente.')
  }
  if (!response.ok) throw toApiError(response.status, await parseJson(response))
  return { blob: await response.blob(), fileName: fileNameFromDisposition(response.headers.get('Content-Disposition')) }
}

/** Entrega um Blob ao usuário como download (link temporário revogado logo em seguida). */
export function saveBlob(blob: Blob, fileName: string): void {
  const url = URL.createObjectURL(blob)
  const link = document.createElement('a')
  link.href = url
  link.download = fileName
  link.rel = 'noopener'
  document.body.append(link)
  link.click()
  link.remove()
  setTimeout(() => URL.revokeObjectURL(url), 0)
}
