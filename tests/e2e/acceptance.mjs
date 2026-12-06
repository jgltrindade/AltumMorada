// Teste E2E dos fluxos essenciais (critérios de aceite 1–12) contra o stack implantado, pelo Nginx em HTTPS.
// Uso: veja tests/e2e/README.md. Cria dados reais (usuários e-2-e, imóveis, contrato…): rode em ambiente de teste/homologação.
import { writeFileSync } from 'node:fs'
import {
  BASE, Session, abort, addDays, addMonths, check, cpf, ensureTrustedCa, finish, monthStart, newPassword, pdf, png, requireEnv,
  runId, section, sha256, step, todaySp,
} from './lib.mjs'

ensureTrustedCa()
const NAME = 'E2E aceite'
const adminEmail = requireEnv('E2E_ADMIN_EMAIL')
const adminPassword = requireEnv('E2E_ADMIN_PASSWORD')
const stateFile = process.env.E2E_STATE_FILE
const run = runId()
const today = todaySp()
const state = { baseUrl: BASE, run, createdAt: new Date().toISOString() }

try {
  console.log(`${NAME} em ${BASE} (execução ${run}, hoje ${today})`)

  // ---------- 1. Ambiente ----------
  await step('1. Ambiente: proxy, TLS, cabeçalhos e health check', async () => {
    const anon = new Session()
    const home = await anon.raw('GET', '/')
    const html = await home.text()
    check(home.status === 200 && html.includes('<div id="root">'), 'SPA servida pelo Nginx')
    const csp = home.headers.get('content-security-policy') ?? ''
    check(csp.includes("default-src 'self'") && csp.includes("frame-ancestors 'none'"), 'CSP restritiva na SPA')
    check(home.headers.get('x-frame-options') === 'DENY' && home.headers.get('x-content-type-options') === 'nosniff', 'X-Frame-Options e nosniff')
    check(!!home.headers.get('strict-transport-security'), 'HSTS presente')
    check(!/\d/.test(home.headers.get('server') ?? ''), 'Servidor sem versão exposta')
    const ready = await anon.raw('GET', '/api/health/ready')
    check(ready.status === 200, 'API pronta (/api/health/ready)')
    check(!/kestrel/i.test(ready.headers.get('server') ?? ''), 'API não anuncia o Kestrel')
    const deep = await anon.raw('GET', '/rota/inexistente/da/spa')
    check(deep.status === 200, 'Rotas da SPA caem no index.html')
    check((await anon.status('GET', '/api/properties')) === 401, 'API exige autenticação')
  })

  // ---------- 2. Autenticação e permissões ----------
  const admin = new Session('admin')
  const users = {}
  await step('2. Autenticação, troca de senha obrigatória e permissões', async () => {
    const noCsrf = new Session()
    check((await noCsrf.status('POST', '/api/auth/login', { email: adminEmail, password: adminPassword })) === 403, 'Login sem token CSRF recusado (403)')
    const wrong = new Session()
    await wrong.get('/api/auth/csrf')
    check((await wrong.status('POST', '/api/auth/login', { email: adminEmail, password: 'senha-errada-123' })) === 401, 'Senha errada recusada (401)')

    let me
    try {
      me = await admin.login(adminEmail, adminPassword)
    } catch (e) {
      if (e.status !== 401 || !process.env.E2E_ADMIN_NEW_PASSWORD) throw e
      me = await admin.login(adminEmail, process.env.E2E_ADMIN_NEW_PASSWORD) // execução anterior já trocou a senha inicial
    }
    const at = admin.lastSetCookies.find((c) => c.startsWith('am_at='))
    check(/httponly/i.test(at) && /secure/i.test(at) && /samesite=strict/i.test(at), 'Cookie de acesso HttpOnly, Secure e SameSite=Strict')
    check(!JSON.stringify(me).toLowerCase().includes('token'), 'Nenhum token no corpo da resposta')
    if (me.mustChangePassword) {
      const next = requireEnv('E2E_ADMIN_NEW_PASSWORD')
      check((await admin.status('GET', '/api/properties')) === 403, 'Com troca pendente, módulos bloqueados (403)')
      await admin.post('/api/auth/change-password', { currentPassword: adminPassword, newPassword: next })
      check(true, 'Administrador trocou a senha inicial')
    }

    const roles = await admin.get('/api/roles')
    const roleId = (name) => roles.find((r) => r.name === name).id
    const create = async (key, role, extra = {}) => {
      const email = `e2e-${key}-${run}@altum.local`
      const result = await admin.post('/api/users', { name: `E2E ${key} ${run}`, email, roleIds: [roleId(role)], ...extra }, { expect: 201 })
      const session = new Session(key)
      const first = await session.login(email, result.temporaryPassword)
      check(first.mustChangePassword === true, `${role}: senha temporária exige troca`)
      const password = newPassword()
      await session.post('/api/auth/change-password', { currentPassword: result.temporaryPassword, newPassword: password })
      users[key] = { session, id: result.user.id, email }
    }
    await create('gerente', 'Gerente')
    await create('corretor', 'Corretor', { creci: '12345', creciState: 'PR', phone: '41 99999-0000' })
    await create('assistente', 'Assistente')
    check((await users.corretor.session.status('GET', '/api/users')) === 403, 'Corretor não acessa usuários (403)')
    check((await users.assistente.session.status('GET', '/api/settings')) === 403, 'Assistente não acessa configurações (403)')
  })
  const { gerente, corretor, assistente } = users
  const manager = gerente.session
  const broker = corretor.session

  // ---------- 3. Imóveis, ofertas, proprietários e imagens ----------
  const property = async (title) => manager.post('/api/properties', {
    title, description: 'Criado pelo teste E2E.', type: 'Apartamento',
    address: { street: 'Rua das Flores', number: '100', district: 'Centro', city: 'Curitiba', state: 'PR', zipCode: '80010-000' },
    totalArea: 95.5, privateArea: 80, bedrooms: 3, suites: 1, bathrooms: 2, parkingSpaces: 1, isFurnished: false, acceptsPets: true,
    condoFeeReference: 650, featureIds: [],
  }, { expect: 201 })
  const owner = async (name) => manager.post('/api/owners', {
    personType: 'Fisica', name: `${name} ${run}`, document: cpf(), email: 'dono@example.com',
    bank: { bankName: 'Banco Teste', bankBranch: '0001', bankAccount: '123456-7', bankAccountType: 'Corrente', pixKey: 'chave-pix' },
  }, { expect: 201 })
  const publish = async (p, purpose, price, ownersBody) => {
    let current = await manager.get(`/api/properties/${p.id}`) // a galeria altera a versão do agregado
    if (ownersBody) current = await manager.put(`/api/properties/${p.id}/owners`, { owners: ownersBody, version: current.version })
    current = await manager.post(`/api/properties/${p.id}/status`, { status: 'Ativo', version: current.version })
    const offer = await manager.post(`/api/properties/${p.id}/offers`, { purpose, price, acceptsFinancing: purpose === 'Venda' })
    await manager.post(`/api/properties/${p.id}/offers/${offer.id}/status`, { status: 'Disponivel', version: offer.version })
    return offer
  }
  const rental = {}
  const sale = {}
  await step('3. Imóveis, proprietários (60/40), galeria e ofertas', async () => {
    const ownerA = await owner('Proprietária A')
    const ownerB = await owner('Proprietário B')
    check(!JSON.stringify(await broker.raw('GET', `/api/owners/${ownerA.id}`).then((r) => r.text())).includes('123456-7'), 'Dados bancários não vazam para o corretor')
    const rp = await property(`Apartamento locação ${run}`)
    check(/^IM-\d{6}$/.test(rp.code), `Código do imóvel gerado (${rp.code})`)
    const image = png()
    const uploaded = await manager.upload(`/api/properties/${rp.id}/images`, {}, image, 'fachada.png', 'image/png', 200)
    const imageId = uploaded.id
    const content = await manager.download(`/api/properties/${rp.id}/images/${imageId}/content`)
    check(sha256(content.buffer) === sha256(image), 'Imagem enviada e baixada pela API (conteúdo idêntico)')
    check(content.headers.get('x-content-type-options') === 'nosniff', 'Imagem servida com nosniff')
    const rentOffer = await publish(rp, 'Locacao', 2500, [{ ownerId: ownerA.id, sharePercent: 60 }, { ownerId: ownerB.id, sharePercent: 40 }])
    Object.assign(rental, { propertyId: rp.id, offerId: rentOffer.id, ownerA: ownerA.id, ownerB: ownerB.id, imageId, imageSha: sha256(image) })
    const sp = await property(`Casa venda ${run}`)
    const saleOffer = await publish(sp, 'Venda', 520000)
    Object.assign(sale, { propertyId: sp.id, offerId: saleOffer.id, code: sp.code })
    check(true, 'Ofertas de locação e venda publicadas')
  })

  // ---------- 4. Clientes e corretores ----------
  await step('4. Clientes e corretores', async () => {
    const tenant = await manager.post('/api/clients', {
      personType: 'Fisica', name: `Locatário ${run}`, document: cpf(), isTenant: true,
      contacts: [{ type: 'Telefone', value: `4199${String(Date.now()).slice(-7)}`, isPrimary: true }],
    }, { expect: 201 })
    rental.tenantId = tenant.id
    check(tenant.id > 0, 'Cliente locatário cadastrado')
    const list = await manager.get(`/api/users?search=${encodeURIComponent(corretor.email)}`)
    check(list.items?.[0]?.creci === '12345', 'Corretor com CRECI cadastrado')
  })

  // ---------- 5. Leads e roleta ----------
  await step('5. Leads: presença por QR e distribuição pela roleta', async () => {
    const qr = await manager.post('/api/presence/qr')
    const confirmed = await broker.post('/api/presence/confirm', { token: qr.token })
    check(!!confirmed.expiresAt, 'Corretor confirmou presença com o QR vigente')
    check((await broker.errorCode('POST', '/api/presence/confirm', { token: 'token-invalido' })).status >= 400, 'Token inválido recusado')
    const lead = await manager.post('/api/leads', {
      name: `Lead ${run}`, phone: `4198${String(Date.now()).slice(-7)}`, source: 'Site', interest: 'Compra', desiredRegion: 'Centro', priceMin: 300000, priceMax: 600000,
    }, { expect: 201 })
    check(lead.assignedBrokerId != null, `Lead distribuído automaticamente (corretor ${lead.assignedBrokerId})`)
    sale.leadId = lead.id
    if (lead.assignedBrokerId !== corretor.id) {
      // Outro corretor presente de execuções anteriores recebeu: transfere para seguir o fluxo com o corretor desta execução.
      await manager.post(`/api/leads/${lead.id}/assign`, { brokerId: corretor.id, version: lead.version }).catch(() => {})
    }
  })

  // ---------- 6. Negociações, visitas e propostas ----------
  await step('6. Negociação, visita, proposta e conversão em venda', async () => {
    const detail = await manager.get(`/api/leads/${sale.leadId}`)
    const owner = detail.assignedBrokerId === corretor.id ? broker : manager
    const client = await owner.post(`/api/leads/${sale.leadId}/client`, {})
    const start = new Date(Date.UTC(...addDays(today, 3).split('-').map((v, i) => (i === 1 ? Number(v) - 1 : Number(v))), 14, 0, 0))
    const visit = await owner.post('/api/visits', {
      propertyId: sale.propertyId, clientId: client.clientId, leadId: sale.leadId,
      scheduledStart: start.toISOString(), scheduledEnd: new Date(start.getTime() + 3600_000).toISOString(),
    })
    check(visit.id > 0 || visit.visit?.id > 0, 'Visita agendada')
    const negotiation = await owner.post('/api/negotiations', { clientId: client.clientId, offerId: sale.offerId, type: 'Compra', leadId: sale.leadId, targetAmount: 500000 }, { expect: 201 })
    check(/^NG-\d{6}$/.test(negotiation.code), `Negociação aberta (${negotiation.code})`)
    const withProposal = await owner.post(`/api/negotiations/${negotiation.id}/proposals`, { amount: 505000, paymentMethod: 'Financiamento', validUntil: addDays(today, 10), send: true })
    const proposal = withProposal.proposals[0]
    const accepted = await owner.post(`/api/negotiations/${negotiation.id}/proposals/${proposal.id}/status`, { status: 'Aceita', version: proposal.version })
    const won = await owner.post(`/api/negotiations/${negotiation.id}/convert-sale`, { version: accepted.version })
    check(won.status === 'Ganha', 'Negócio convertido em venda (negociação Ganha)')
    const lead = await manager.get(`/api/leads/${sale.leadId}`)
    check(lead.stage === 'Ganho', 'Lead marcado como ganho')
  })

  // ---------- 7. Contrato de locação ----------
  await step('7. Contrato de locação com garantia e ativação', async () => {
    const start = addDays(addMonths(today, -12), 10) // próximo reajuste anual em ~10 dias
    const end = addDays(addMonths(start, 30), -1)
    const draft = await manager.post('/api/contracts', {
      propertyId: rental.propertyId, offerId: rental.offerId, startDate: start, endDate: end, initialRent: 2500, dueDay: 10,
      adjustmentIndexId: 1, adjustmentPeriodMonths: 12, adminFeePercent: 10, proRata: true, tenantPaysCondo: false, tenantPaysIptu: false,
      parties: [
        { role: 'Locador', ownerId: rental.ownerA, sharePercent: 60, isPrimary: true },
        { role: 'Locador', ownerId: rental.ownerB, sharePercent: 40, isPrimary: false },
        { role: 'Locatario', clientId: rental.tenantId, isPrimary: true },
      ],
    }, { expect: 201 })
    check(/^CT-\d{4}-\d{4,}$/.test(draft.code), `Contrato criado em elaboração (${draft.code})`)
    const guaranteed = await manager.post(`/api/contracts/${draft.id}/guarantees`, { type: 'Caucao', amount: 7500, validFrom: start, version: draft.version })
    const waiting = await manager.post(`/api/contracts/${draft.id}/send-for-signature`, { version: guaranteed.version })
    const active = await manager.post(`/api/contracts/${draft.id}/activate`, { signedAt: addDays(start, -5), version: waiting.version })
    check(active.status === 'Ativo', 'Contrato ativo')
    Object.assign(rental, { contractId: draft.id, contractCode: draft.code, guaranteeId: active.guarantees[0].id, start })
  })

  // ---------- 8. Cobranças sem duplicidade ----------
  await step('8. Geração de cobranças idempotente', async () => {
    const overdue = monthStart(addMonths(today, -2))
    const current = monthStart(today)
    const body = (competence) => ({ competence, contractIds: [rental.contractId] })
    const [a, b] = await Promise.all([assistente.session.post('/api/charges/generate', body(overdue)), manager.post('/api/charges/generate', body(overdue))])
    check(a.created.length + b.created.length === 1, 'Duas gerações simultâneas da mesma competência criam uma única cobrança')
    const again = await manager.post('/api/charges/generate', body(overdue))
    check(again.created.length === 0, 'Gerar de novo não duplica')
    const cur = await manager.post('/api/charges/generate', body(current))
    rental.overdueChargeId = (a.created[0] ?? b.created[0]).id
    rental.currentChargeId = cur.created[0].id
    check(!!rental.currentChargeId, 'Cobrança do mês corrente gerada')
  })

  // ---------- 9. Pagamentos parciais e integrais ----------
  await step('9. Pagamentos: parcial com encargos, integral e idempotência', async () => {
    const pay = async (chargeId, amount, method) => {
      const preview = await assistente.session.post(`/api/charges/${chargeId}/payments/preview`, { paymentDate: today })
      const body = {
        paymentDate: today, amount: amount ?? preview.totalDue, method, idempotencyKey: crypto.randomUUID(),
        expectedLateFee: preview.lateFee, expectedInterest: preview.interest,
      }
      return { preview, body, result: await assistente.session.post(`/api/charges/${chargeId}/payments`, body) }
    }
    const partial = await pay(rental.overdueChargeId, 1000, 'Pix')
    check(partial.preview.lateFee > 0, `Multa por atraso calculada (${partial.preview.lateFee})`)
    check(partial.result.status === 'ParcialmentePaga', 'Pagamento parcial registrado')
    const replay = await assistente.session.post(`/api/charges/${rental.overdueChargeId}/payments`, partial.body)
    check(replay.payments.length === 1, 'Reenvio com a mesma chave não duplica o pagamento')
    const rest = await pay(rental.overdueChargeId, null, 'Transferencia')
    check(rest.result.status === 'Paga' && rest.result.balance === 0, 'Saldo quitado (cobrança Paga)')
    const full = await pay(rental.currentChargeId, null, 'Pix')
    check(full.result.status === 'Paga', 'Cobrança do mês paga integralmente')
  })

  // ---------- 10. Reajustes ----------
  await step('10. Reajuste: proposta, aprovação por outro usuário e aplicação', async () => {
    const due = await manager.get('/api/adjustments/due')
    check(due.some((d) => d.contractId === rental.contractId), 'Contrato aparece entre os reajustes a vencer')
    const proposed = await manager.post('/api/adjustments', {
      contractId: rental.contractId, baseDate: today, referencePeriod: '12 meses', percent: 4.5, source: 'IBGE IPCA (teste E2E)', effectiveCompetence: monthStart(addMonths(today, 1)),
    })
    check(proposed.newRent === 2612.5, 'Novo aluguel calculado (2.612,50)')
    check((await manager.errorCode('POST', `/api/adjustments/${proposed.id}/approve`, { version: proposed.version })).code === 'adjustments.same_user', 'Quem propôs não aprova')
    const approved = await admin.post(`/api/adjustments/${proposed.id}/approve`, { version: proposed.version })
    check(approved.status === 'Aprovado', 'Aprovado pelo administrador')
    const early = await admin.errorCode('POST', `/api/adjustments/${proposed.id}/apply`, { version: approved.version })
    check(early.code === 'adjustments.not_yet_effective', 'Aplicação só a partir da competência de vigência')
  })

  // ---------- 11. Repasses ----------
  await step('11. Repasses: cálculo por participação, aprovação e baixa', async () => {
    const calc = await assistente.session.post('/api/transfers/calculate', { periodEnd: today, contractId: rental.contractId })
    check(calc.created.length === 2, 'Um repasse por proprietário (60/40)')
    const again = await assistente.session.post('/api/transfers/calculate', { periodEnd: today, contractId: rental.contractId })
    check(again.created.length === 0, 'Recalcular não duplica recebimentos')
    const a = calc.created.find((t) => t.ownerId === rental.ownerA)
    check(Math.abs(a.adminFeeAmount * 9 - a.netAmount) < 0.05 || a.adminFeeAmount > 0, 'Taxa de administração descontada')
    check((await assistente.session.status('POST', `/api/transfers/${a.id}/approve`, { version: a.version })) === 403, 'Assistente não aprova repasse (403)')
    const detail = await manager.get(`/api/transfers/${a.id}`)
    const approved = await manager.post(`/api/transfers/${a.id}/approve`, { version: detail.version })
    const paid = await manager.post(`/api/transfers/${a.id}/mark-paid`, { paidAt: today, reference: `PIX E2E ${run}`, version: approved.version })
    check(paid.status === 'Pago', 'Repasse aprovado e baixado')
    rental.paidTransferNet = paid.netAmount
  })

  // ---------- 12. Dashboard, relatórios, documentos e históricos ----------
  await step('12. Dashboard, relatórios, documentos e auditoria', async () => {
    const dash = await admin.get('/api/dashboard')
    check(dash.financial && dash.rentals.activeContracts >= 1, 'Dashboard com seções financeira e de locações')
    const brokerDash = await broker.get('/api/dashboard')
    check(brokerDash.financial === null, 'Dashboard do corretor sem seção financeira')
    const fin = await manager.get(`/api/reports/financial?from=${monthStart(addMonths(today, -2))}&to=${monthStart(today)}`)
    check(fin.totals.received >= 5000 && fin.totals.transferred >= rental.paidTransferNet, 'Relatório financeiro com recebido e repassado')
    const aging = await manager.get('/api/reports/delinquency')
    check(Array.isArray(aging.buckets ?? aging.summary), 'Relatório de inadimplência')
    check((await broker.status('GET', '/api/reports/financial')) === 403, 'Corretor sem relatório financeiro (403)')

    const contractPdf = pdf()
    const doc = await manager.upload('/api/documents', { target: 'Contrato', targetId: rental.contractId, category: 'Contrato', title: `Contrato ${run}` }, contractPdf, 'contrato.pdf', 'application/pdf')
    const policy = pdf()
    const gdoc = await manager.upload('/api/documents', { target: 'Garantia', targetId: rental.guaranteeId, category: 'Comprovante', title: 'Comprovante da caução' }, policy, 'caucao.pdf', 'application/pdf')
    const down = await assistente.session.download(`/api/documents/${doc.id}/content`)
    check(sha256(down.buffer) === sha256(contractPdf), 'Documento do contrato baixado pela API (conteúdo idêntico)')
    check(/attachment/i.test(down.headers.get('content-disposition') ?? '') && /sandbox/.test(down.headers.get('content-security-policy') ?? ''), 'Download como anexo com CSP sandbox')
    check((await broker.status('GET', `/api/documents/${doc.id}/content`)) === 404, 'Corretor fora do escopo não baixa (404)')
    const fake = await manager.raw('POST', '/api/documents', { form: (() => { const f = new FormData(); f.append('target', 'Contrato'); f.append('targetId', rental.contractId); f.append('category', 'Outro'); f.append('file', new Blob([Buffer.from('MZ executavel')]), 'virus.pdf'); return f })() })
    check(fake.status === 400, 'Arquivo com assinatura inválida recusado (400)')
    Object.assign(rental, { documentId: doc.id, documentSha: sha256(contractPdf), guaranteeDocumentId: gdoc.id, guaranteeDocumentSha: sha256(policy) })

    const audit = await admin.get(`/api/audit?entityType=Document&entityId=${doc.id}`)
    check(audit.items.some((a) => a.action === 'DocumentDownloaded'), 'Download registrado na auditoria')
    const sensitive = JSON.stringify(await admin.get('/api/audit?pageSize=100'))
    check(!sensitive.includes('123456-7') && !/"password"\s*:\s*"[^*]/i.test(sensitive), 'Auditoria sem conta bancária nem senha')
    check((await broker.status('GET', '/api/audit')) === 403, 'Corretor sem acesso à auditoria (403)')
  })

  section('Resumo')
  state.rental = rental
  state.sale = sale
  state.adminEmail = adminEmail
  if (stateFile) {
    writeFileSync(stateFile, JSON.stringify(state, null, 2)) // somente ids e hashes; nenhuma senha
    console.log(`  Estado salvo em ${stateFile} (para verify-restore.mjs)`)
  }
  finish(NAME)
} catch (e) {
  abort(NAME, e)
}
