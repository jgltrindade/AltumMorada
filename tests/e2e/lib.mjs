// Utilitários dos testes E2E contra o stack implantado (Nginx + API + MySQL). Sem dependências: Node ≥ 22.
import { spawnSync } from 'node:child_process'
import { createHash, randomBytes, randomInt } from 'node:crypto'
import { existsSync } from 'node:fs'
import { fileURLToPath } from 'node:url'
import path from 'node:path'

export const REPO = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..', '..')
export const BASE = (process.env.E2E_BASE_URL ?? 'https://localhost').replace(/\/$/, '')

/**
 * Certificado da CA interna (ou autoassinado de teste) para o fetch confiar no HTTPS do Nginx. O Node só lê
 * NODE_EXTRA_CA_CERTS na inicialização: sem ela, o script se executa de novo com a variável definida.
 */
export function ensureTrustedCa() {
  if (process.env.NODE_EXTRA_CA_CERTS || !BASE.startsWith('https:')) return
  const ca = process.env.E2E_CA ?? path.join(REPO, 'infrastructure', 'nginx', 'certs', 'altum.crt')
  if (!existsSync(ca)) return
  const child = spawnSync(process.execPath, process.argv.slice(1), { stdio: 'inherit', env: { ...process.env, NODE_EXTRA_CA_CERTS: ca } })
  process.exit(child.status ?? 1)
}

export function requireEnv(name) {
  const value = process.env[name]
  if (!value) {
    console.error(`Defina ${name} (veja tests/e2e/README.md).`)
    process.exit(2)
  }
  return value
}

/** Senha aleatória que atende à política (mín. 10, letras e números); nunca impressa. */
export const newPassword = () => `E2e-${randomBytes(9).toString('base64url')}-${randomInt(10, 99)}`
export const runId = () => new Date().toISOString().replace(/\D/g, '').slice(2, 14) + randomBytes(2).toString('hex')
export const sha256 = (buf) => createHash('sha256').update(buf).digest('hex')

// ---------- Datas civis de America/Sao_Paulo (mesma regra do backend) ----------
export function todaySp() {
  const parts = new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Sao_Paulo', year: 'numeric', month: '2-digit', day: '2-digit' }).format(new Date())
  return parts // yyyy-mm-dd
}
export function addDays(iso, days) {
  const d = new Date(`${iso}T12:00:00Z`)
  d.setUTCDate(d.getUTCDate() + days)
  return d.toISOString().slice(0, 10)
}
export function addMonths(iso, months) {
  const [y, m, day] = iso.split('-').map(Number)
  const target = new Date(Date.UTC(y, m - 1 + months, 1))
  const last = new Date(Date.UTC(target.getUTCFullYear(), target.getUTCMonth() + 1, 0)).getUTCDate()
  target.setUTCDate(Math.min(day, last))
  return target.toISOString().slice(0, 10)
}
export const monthStart = (iso) => `${iso.slice(0, 7)}-01`

// ---------- Arquivos mínimos válidos (assinatura verificada pelo servidor) ----------
export function png(width = 800, height = 600) {
  const b = Buffer.alloc(33 + 64)
  Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]).copy(b, 0)
  b.writeInt32BE(13, 8)
  b.write('IHDR', 12, 'ascii')
  b.writeInt32BE(width, 16)
  b.writeInt32BE(height, 20)
  randomBytes(64).copy(b, 33)
  return b
}
export const pdf = () => Buffer.concat([Buffer.from('%PDF-1.7\n'), randomBytes(512), Buffer.from('\n%%EOF\n')])

export function cpf() {
  const d = Array.from({ length: 9 }, () => randomInt(10))
  if (new Set(d).size === 1) d[0] = (d[0] + 1) % 10
  for (const w of [10, 11]) {
    const sum = d.reduce((acc, x, i) => acc + x * (w - i), 0)
    const r = sum % 11
    d.push(r < 2 ? 0 : 11 - r)
  }
  return d.join('')
}

// ---------- Sessão HTTP com cookies (HttpOnly no navegador; aqui guardados pelo cliente de teste) ----------
export class HttpError extends Error {
  constructor(method, url, status, body) {
    super(`${method} ${url} → ${status}: ${typeof body === 'string' ? body : JSON.stringify(body)}`.slice(0, 600))
    this.status = status
    this.body = body
  }
}

export class Session {
  constructor(label = 'anon') {
    this.label = label
    this.cookies = new Map()
    this.lastSetCookies = []
  }

  async raw(method, url, { json, form, headers = {}, csrf = true, redirect = 'manual' } = {}) {
    const h = { ...headers }
    if (this.cookies.size) h.cookie = [...this.cookies].map(([k, v]) => `${k}=${v}`).join('; ')
    if (csrf && this.cookies.has('am_csrf') && !['GET', 'HEAD'].includes(method)) h['x-csrf-token'] = this.cookies.get('am_csrf')
    let body
    if (json !== undefined) {
      h['content-type'] = 'application/json'
      body = JSON.stringify(json)
    } else if (form) body = form
    let response = await fetch(`${BASE}${url}`, { method, headers: h, body, redirect })
    // Limite de login por IP (10/min): todos os usuários simulados saem do mesmo IP; espera a janela e repete.
    for (let attempt = 0; response.status === 429 && attempt < 2; attempt++) {
      await response.arrayBuffer()
      console.log(`  … limite de requisições em ${url}; aguardando a janela de 1 min`)
      await new Promise((r) => setTimeout(r, 61_000))
      response = await fetch(`${BASE}${url}`, { method, headers: h, body, redirect })
    }
    this.lastSetCookies = response.headers.getSetCookie()
    for (const c of this.lastSetCookies) {
      const [pair, ...attrs] = c.split(';')
      const i = pair.indexOf('=')
      const name = pair.slice(0, i).trim()
      const value = pair.slice(i + 1).trim()
      const expired = attrs.some((a) => /^\s*expires=/i.test(a) && new Date(a.split('=')[1]) < new Date()) || value === ''
      if (expired) this.cookies.delete(name)
      else this.cookies.set(name, value)
    }
    return response
  }

  async request(method, url, options = {}) {
    const expect = options.expect ?? (method === 'POST' && options.created ? 201 : null)
    const response = await this.raw(method, url, options)
    const text = await response.text()
    let body = text
    try {
      body = text ? JSON.parse(text) : null
    } catch { /* texto */ }
    const ok = expect ? response.status === expect : response.ok
    if (!ok) throw new HttpError(method, url, response.status, body)
    return body
  }

  get(url, o) { return this.request('GET', url, o) }
  post(url, json, o = {}) { return this.request('POST', url, { ...o, json: json ?? {} }) }
  put(url, json, o = {}) { return this.request('PUT', url, { ...o, json }) }
  del(url, o) { return this.request('DELETE', url, o) }

  async status(method, url, json) {
    const r = await this.raw(method, url, json === undefined ? {} : { json })
    await r.arrayBuffer()
    return r.status
  }

  async errorCode(method, url, json) {
    const r = await this.raw(method, url, { json })
    const body = await r.json().catch(() => ({}))
    return { status: r.status, code: body.code }
  }

  async upload(url, fields, buffer, fileName, contentType, expect = 201) {
    const form = new FormData()
    for (const [k, v] of Object.entries(fields)) form.append(k, String(v))
    form.append('file', new Blob([buffer], { type: contentType }), fileName)
    return this.request('POST', url, { form, expect })
  }

  async download(url) {
    const r = await this.raw('GET', url)
    if (!r.ok) throw new HttpError('GET', url, r.status, await r.text())
    return { buffer: Buffer.from(await r.arrayBuffer()), headers: r.headers }
  }

  async login(email, password) {
    if (!this.cookies.has('am_csrf')) await this.get('/api/auth/csrf')
    return this.post('/api/auth/login', { email, password })
  }
}

// ---------- Relato ----------
let failures = 0
let checks = 0
export function check(condition, message) {
  checks++
  if (condition) console.log(`  ✓ ${message}`)
  else {
    failures++
    console.log(`  ✗ ${message}`)
  }
}
export function section(title) { console.log(`\n▶ ${title}`) }
export async function step(title, fn) {
  section(title)
  try {
    return await fn()
  } catch (e) {
    failures++
    console.log(`  ✗ ${e instanceof Error ? e.message : String(e)}`)
    throw e
  }
}
export function finish(name) {
  console.log(`\n${name}: ${checks} verificações, ${failures} falha(s).`)
  process.exit(failures === 0 ? 0 : 1)
}
export function abort(name, error) {
  console.error(`\n${name} interrompido: ${error instanceof Error ? error.message : String(error)}`)
  console.log(`${name}: ${checks} verificações, ${failures || 1} falha(s).`)
  process.exit(1)
}
