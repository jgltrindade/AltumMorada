// Uso simultâneo por vários usuários (critério de aceite 14) contra o stack implantado: carga mista de leitura e
// escrita com sessões independentes, mais disputas deliberadas pelos mesmos registros. Aprovado se não houver erro
// 5xx, as disputas terminarem em um único vencedor (409/422 para os demais) e os saldos fecharem.
import {
  BASE, Session, abort, addDays, addMonths, check, cpf, ensureTrustedCa, finish, monthStart, newPassword, requireEnv, runId, section,
  step, todaySp,
} from './lib.mjs'

ensureTrustedCa()
const NAME = 'E2E concorrência'
const adminEmail = requireEnv('E2E_ADMIN_EMAIL')
const adminPassword = requireEnv('E2E_ADMIN_PASSWORD')
const USERS = Number(process.env.E2E_USERS ?? 6)
const SECONDS = Number(process.env.E2E_SECONDS ?? 30)
const run = runId()
const today = todaySp()

const stats = { total: 0, byStatus: new Map(), latencies: [], serverErrors: [], retried: [] }
/**
 * Executa e mede uma requisição; devolve o status (nunca lança). Uma falha de conexão é repetida uma vez, como faz o
 * navegador quando o servidor encerra uma conexão HTTP/2 (GOAWAY a cada 1000 requisições no Nginx) com a requisição
 * ainda não processada; a repetição é contada à parte e o erro só vale se persistir.
 */
async function timed(session, method, url, json) {
  const t0 = performance.now()
  let status = 0
  try {
    let r
    try {
      r = await session.raw(method, url, json === undefined ? {} : { json })
    } catch (e) {
      stats.retried.push(`${method} ${url}: ${e.cause?.code ?? e.cause?.message ?? e.message}`)
      r = await session.raw(method, url, json === undefined ? {} : { json })
    }
    status = r.status
    const body = await r.text()
    if (status >= 500) stats.serverErrors.push(`${method} ${url} → ${status} ${body.slice(0, 200)}`)
    return { status, body }
  } catch (e) {
    stats.serverErrors.push(`${method} ${url} → falha de rede: ${e.message} (${e.cause?.code ?? ''} ${e.cause?.message ?? ''})`)
    return { status: 0, body: '' }
  } finally {
    stats.total++
    stats.byStatus.set(status, (stats.byStatus.get(status) ?? 0) + 1)
    stats.latencies.push(performance.now() - t0)
  }
}
const pct = (arr, p) => arr.length ? [...arr].sort((a, b) => a - b)[Math.min(arr.length - 1, Math.floor(arr.length * p))] : 0

try {
  console.log(`${NAME} em ${BASE}: ${USERS} usuários, ${SECONDS}s de carga (execução ${run})`)
  const admin = new Session('admin')
  const sessions = []

  await step('Preparação: usuários com sessões próprias', async () => {
    await admin.login(adminEmail, adminPassword)
    const roles = await admin.get('/api/roles')
    const roleId = (name) => roles.find((r) => r.name === name).id
    const plan = ['Gerente', 'Assistente', 'Corretor']
    for (let i = 0; i < USERS; i++) {
      const role = plan[i % plan.length]
      const email = `e2e-carga${i}-${run}@altum.local`
      const extra = role === 'Corretor' ? { creci: `9${String(i).padStart(4, '0')}`, creciState: 'PR' } : {}
      const created = await admin.post('/api/users', { name: `Carga ${i} ${run}`, email, roleIds: [roleId(role)], ...extra }, { expect: 201 })
      const s = new Session(`${role}${i}`)
      s.role = role
      s.userId = created.user.id
      await s.login(email, created.temporaryPassword)
      await s.post('/api/auth/change-password', { currentPassword: created.temporaryPassword, newPassword: newPassword() })
      sessions.push(s)
    }
    check(sessions.length === USERS, `${USERS} usuários autenticados (gerentes, assistentes e corretores)`)
  })
  const managers = sessions.filter((s) => s.role === 'Gerente')
  const staff = sessions.filter((s) => s.role !== 'Corretor') // gerentes + assistentes: financeiro
  const brokers = sessions.filter((s) => s.role === 'Corretor')
  const lead = managers[0]

  // Cenário de locação: um contrato ativo com cobrança em aberto, para as disputas financeiras.
  const scenario = await step('Preparação: contrato ativo com cobrança', async () => {
    const owner = await lead.post('/api/owners', { personType: 'Fisica', name: `Dono carga ${run}`, document: cpf() }, { expect: 201 })
    let p = await lead.post('/api/properties', {
      title: `Imóvel carga ${run}`, type: 'Casa', address: { street: 'Rua A', number: '1', district: 'Centro', city: 'Curitiba', state: 'PR', zipCode: '80010-000' },
      bedrooms: 2, bathrooms: 1, parkingSpaces: 1, featureIds: [],
    }, { expect: 201 })
    p = await lead.put(`/api/properties/${p.id}/owners`, { owners: [{ ownerId: owner.id, sharePercent: 100 }], version: p.version })
    p = await lead.post(`/api/properties/${p.id}/status`, { status: 'Ativo', version: p.version })
    const offer = await lead.post(`/api/properties/${p.id}/offers`, { purpose: 'Locacao', price: 3000 })
    await lead.post(`/api/properties/${p.id}/offers/${offer.id}/status`, { status: 'Disponivel', version: offer.version })
    const tenant = await lead.post('/api/clients', { personType: 'Fisica', name: `Locatário carga ${run}`, document: cpf() }, { expect: 201 })
    const start = monthStart(addMonths(today, -2))
    const draft = await lead.post('/api/contracts', {
      propertyId: p.id, offerId: offer.id, startDate: start, endDate: addDays(addMonths(start, 30), -1), initialRent: 3000, dueDay: 10,
      adjustmentIndexId: 1, adjustmentPeriodMonths: 12, adminFeePercent: 10, proRata: false, tenantPaysCondo: false, tenantPaysIptu: false,
      parties: [{ role: 'Locador', ownerId: owner.id, sharePercent: 100, isPrimary: true }, { role: 'Locatario', clientId: tenant.id, isPrimary: true }],
    }, { expect: 201 })
    const g = await lead.post(`/api/contracts/${draft.id}/guarantees`, { type: 'SemGarantia', validFrom: start, version: draft.version })
    const w = await lead.post(`/api/contracts/${draft.id}/send-for-signature`, { version: g.version })
    await lead.post(`/api/contracts/${draft.id}/activate`, { signedAt: start, version: w.version })
    check(true, 'Contrato ativo criado')
    return { propertyId: p.id, contractId: draft.id }
  })

  await step('Disputa 1: geração simultânea da mesma competência', async () => {
    const competence = monthStart(today)
    const results = await Promise.all(staff.map((s) => timed(s, 'POST', '/api/charges/generate', { competence, contractIds: [scenario.contractId] })))
    const created = results.filter((r) => r.status === 200).reduce((n, r) => n + JSON.parse(r.body).created.length, 0)
    check(results.every((r) => r.status === 200 || r.status === 409), `Todos responderam sem erro (${results.map((r) => r.status).join(', ')})`)
    check(created === 1, 'Exatamente uma cobrança criada')
    const charges = await lead.get(`/api/charges?contractId=${scenario.contractId}&pageSize=50`)
    scenario.chargeId = charges.items.find((c) => c.competence === competence).id
  })

  await step('Disputa 2: pagamentos simultâneos na mesma cobrança', async () => {
    const preview = await lead.post(`/api/charges/${scenario.chargeId}/payments/preview`, { paymentDate: today })
    const part = Math.round((preview.totalDue / 2) * 100) / 100
    // Três pagamentos de metade do saldo ao mesmo tempo: no máximo dois cabem.
    const results = await Promise.all([0, 1, 2].map((k) => staff[k % staff.length]).map((s) => timed(s, 'POST', `/api/charges/${scenario.chargeId}/payments`, {
      paymentDate: today, amount: part, method: 'Pix', idempotencyKey: crypto.randomUUID(), expectedLateFee: preview.lateFee, expectedInterest: preview.interest,
    })))
    const ok = results.filter((r) => r.status === 200).length
    check(results.every((r) => [200, 409, 422].includes(r.status)), `Respostas esperadas (${results.map((r) => r.status).join(', ')})`)
    check(ok <= 2, `No máximo dois pagamentos aceitos (${ok})`)
    const charge = await lead.get(`/api/charges/${scenario.chargeId}`)
    const sum = charge.payments.filter((p) => !p.reversed && p.kind !== 'Estorno').reduce((n, p) => n + p.amount, 0)
    check(Math.abs(charge.paidAmount - sum) < 0.005 && charge.paidAmount <= charge.totalAmount, `Saldo fecha: pago ${charge.paidAmount} = soma dos pagamentos, ≤ total ${charge.totalAmount}`)
  })

  await step('Disputa 3: edição simultânea do mesmo imóvel (mesma versão)', async () => {
    const current = await lead.get(`/api/properties/${scenario.propertyId}`)
    const body = (title) => ({
      title, type: current.type, address: current.address, bedrooms: current.bedrooms, bathrooms: current.bathrooms,
      parkingSpaces: current.parkingSpaces, featureIds: [], version: current.version,
    })
    const results = await Promise.all(staff.map((s, i) => timed(s, 'PUT', `/api/properties/${scenario.propertyId}`, body(`Imóvel carga ${run} v${i}`))))
    const winners = results.filter((r) => r.status === 200).length
    check(winners === 1, `Um vencedor e ${results.length - 1} conflito(s) 409 (${results.map((r) => r.status).join(', ')})`)
  })

  await step('Disputa 4: cálculo simultâneo de repasses', async () => {
    const results = await Promise.all(staff.map((s) => timed(s, 'POST', '/api/transfers/calculate', { periodEnd: today, contractId: scenario.contractId })))
    const created = results.filter((r) => r.status === 200).reduce((n, r) => n + JSON.parse(r.body).created.length, 0)
    check(results.every((r) => [200, 409].includes(r.status)), `Sem erros (${results.map((r) => r.status).join(', ')})`)
    check(created <= 1, `No máximo um repasse criado para o proprietário (${created})`)
  })

  await step(`Carga mista por ${SECONDS}s (todos os usuários ao mesmo tempo)`, async () => {
    const reads = ['/api/dashboard', '/api/properties?pageSize=20', '/api/leads?pageSize=20', '/api/clients?pageSize=20', '/api/negotiations?pageSize=20']
    // Cada perfil só consulta o que pode: a carga não deve produzir 403.
    const pools = {
      Corretor: reads,
      Assistente: reads.concat(['/api/charges?pageSize=20', '/api/contracts?pageSize=20', '/api/transfers?pageSize=20']),
      Gerente: reads.concat(['/api/charges?pageSize=20', '/api/contracts?pageSize=20', `/api/reports/financial?from=${monthStart(addMonths(today, -6))}&to=${monthStart(today)}`,
        '/api/reports/delinquency', '/api/audit?pageSize=20']),
    }
    const deadline = Date.now() + SECONDS * 1000
    let writes = 0
    await Promise.all(sessions.map(async (s, i) => {
      let n = 0
      while (Date.now() < deadline) {
        n++
        const pool = pools[s.role]
        await timed(s, 'GET', pool[(n + i) % pool.length])
        if (n % 4 === 0) {
          // Escritas independentes: corretores registram leads; equipe cadastra clientes.
          writes++
          if (s.role === 'Corretor') {
            await timed(s, 'POST', '/api/leads', { name: `Lead carga ${run} ${i}-${n}`, phone: `41${String(Date.now()).slice(-9)}`, source: 'Telefone', interest: 'Locacao', assignedBrokerId: s.userId })
          } else {
            await timed(s, 'POST', '/api/clients', { personType: 'Fisica', name: `Cliente carga ${run} ${i}-${n}`, document: cpf() })
          }
        }
      }
    }))
    check(stats.serverErrors.length === 0, `Nenhum erro 5xx ou de rede (${stats.serverErrors.length})`)
    for (const e of stats.serverErrors.slice(0, 5)) console.log(`    ${e}`)
    check(!stats.byStatus.has(403) && !stats.byStatus.has(401), 'Nenhuma requisição negada (sessões e permissões estáveis sob carga)')
    if (stats.retried.length) console.log(`    ${stats.retried.length} reconexão(ões) do cliente (repetidas com sucesso): ${[...new Set(stats.retried)].slice(0, 3).join('; ')}`)
    const p50 = pct(stats.latencies, 0.5)
    const p95 = pct(stats.latencies, 0.95)
    check(p95 < 2000, `Latência p95 abaixo de 2 s (p50 ${p50.toFixed(0)} ms, p95 ${p95.toFixed(0)} ms)`)
    console.log(`    ${stats.total} requisições (${writes} escritas) — status: ${[...stats.byStatus].sort().map(([k, v]) => `${k}×${v}`).join(', ')}`)
  })

  section('Resumo')
  finish(NAME)
} catch (e) {
  abort(NAME, e)
}
