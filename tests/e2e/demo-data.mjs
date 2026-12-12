// Carga de dados fictícios para explorar o sistema em desenvolvimento: equipe, proprietários, clientes, imóveis com
// galeria, leads na roleta, negociações, visitas, contratos, cobranças, reajustes, repasses, manutenções e documentos.
//
// Uso (com a API de desenvolvimento no ar): node tests/e2e/demo-data.mjs
//   E2E_BASE_URL         padrão http://localhost:5004 (API) — também aceita o Vite (5173) ou o Nginx local
//   DEMO_ADMIN_EMAIL     padrão administrador@altum.local (criado com SEED_DEMO_USERS=true em Development)
//   DEMO_ADMIN_PASSWORD  padrão SEED_DEMO_PASSWORD do .env
//
// Proteções: só roda contra localhost e só uma vez por banco (registros financeiros não podem ser apagados; para
// recomeçar, recrie o banco de desenvolvimento). Nenhuma senha é impressa: a equipe fictícia entra com a mesma
// SEED_DEMO_PASSWORD do .env. As datas são relativas ao dia da carga.
import { randomInt } from 'node:crypto'
import { existsSync, readFileSync } from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

process.env.E2E_BASE_URL ??= 'http://localhost:5004'
const { BASE, REPO, Session, addDays, addMonths, cpf, ensureTrustedCa, monthStart, todaySp } = await import('./lib.mjs')

ensureTrustedCa()
const imgDir = path.join(path.dirname(fileURLToPath(import.meta.url)), 'fixtures', 'demo')
const dotEnvPath = path.join(REPO, '.env')
const dotEnv = existsSync(dotEnvPath)
  ? Object.fromEntries(readFileSync(dotEnvPath, 'utf8').split(/\r?\n/).filter((l) => /^\w+=/.test(l)).map((l) => [l.slice(0, l.indexOf('=')), l.slice(l.indexOf('=') + 1).trim()]))
  : {}
const setting = (name) => process.env[name] || dotEnv[name] || undefined
function stop(message) {
  console.error(`\n${message}`)
  process.exit(2)
}

const host = new URL(BASE).hostname
if (!['localhost', '127.0.0.1', '[::1]', '::1'].includes(host)) stop(`Recusado: ${BASE} não é local. Este script só carrega dados fictícios em ambiente de desenvolvimento.`)
const demoPassword = setting('SEED_DEMO_PASSWORD')
if (!demoPassword || demoPassword.length < 10) stop('Defina SEED_DEMO_PASSWORD no .env (mín. 10 caracteres, letras e números): é a senha da equipe fictícia.')

const today = todaySp()
const log = (m) => console.log(`  ${m}`)
let warnings = 0
const warn = (m, e) => { warnings++; console.log(`  ! ${m}: ${(e?.message ?? String(e)).slice(0, 300)}`) }
async function soft(label, fn) { try { return await fn() } catch (e) { warn(label, e) } }
const MESES = ['jan', 'fev', 'mar', 'abr', 'mai', 'jun', 'jul', 'ago', 'set', 'out', 'nov', 'dez']
const monthName = (iso) => `${MESES[Number(iso.slice(5, 7)) - 1]}/${iso.slice(0, 4)}`
const dayOf = (iso, day) => `${iso.slice(0, 7)}-${String(day).padStart(2, '0')}`
const lastDay = (iso) => addDays(monthStart(addMonths(monthStart(iso), 1)), -1)
const phone = () => `4199${randomInt(1000000, 9999999)}`
const uuid = () => crypto.randomUUID()

function cnpj() {
  const d = [...Array.from({ length: 8 }, () => randomInt(10)), 0, 0, 0, 1]
  for (const w of [[5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2], [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2]]) {
    const r = d.reduce((a, x, i) => a + x * w[i], 0) % 11
    d.push(r < 2 ? 0 : 11 - r)
  }
  return d.join('')
}

/** PDF simples e válido (texto em Helvetica/WinAnsi) para os documentos de exemplo. */
function pdfDoc(title, lines) {
  const esc = (s) => s.replace(/[\\()]/g, (c) => `\\${c}`)
  const content = [`BT /F1 16 Tf 72 770 Td (${esc(title)}) Tj ET`, ...lines.map((l, i) => `BT /F1 11 Tf 72 ${738 - i * 18} Td (${esc(l)}) Tj ET`)].join('\n')
  const objs = [
    '<< /Type /Catalog /Pages 2 0 R >>',
    '<< /Type /Pages /Kids [3 0 R] /Count 1 >>',
    '<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>',
    '<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>',
    `<< /Length ${Buffer.byteLength(content, 'latin1')} >>\nstream\n${content}\nendstream`,
  ]
  let out = '%PDF-1.4\n'
  const offsets = []
  objs.forEach((o, i) => { offsets.push(Buffer.byteLength(out, 'latin1')); out += `${i + 1} 0 obj\n${o}\nendobj\n` })
  const xref = Buffer.byteLength(out, 'latin1')
  out += `xref\n0 ${objs.length + 1}\n0000000000 65535 f \n${offsets.map((o) => `${String(o).padStart(10, '0')} 00000 n \n`).join('')}`
  out += `trailer\n<< /Size ${objs.length + 1} /Root 1 0 R >>\nstartxref\n${xref}\n%%EOF\n`
  return Buffer.from(out, 'latin1')
}

// ---------------- Administrador e empresa ----------------
console.log(`Carga de dados fictícios em ${BASE} (hoje ${today})`)
const admin = new Session('admin')
const adminEmail = setting('DEMO_ADMIN_EMAIL') ?? 'administrador@altum.local'
const me = await admin.login(adminEmail, setting('DEMO_ADMIN_PASSWORD') ?? demoPassword).catch((e) => {
  if (e?.status === undefined) stop(`A API não respondeu em ${BASE}. Ela está no ar? (${e?.message ?? e})`)
  stop(`Não foi possível entrar como ${adminEmail} (${e.status}). Em Development ele é criado com SEED_DEMO_USERS=true; `
    + 'em outro caso, defina DEMO_ADMIN_EMAIL e DEMO_ADMIN_PASSWORD.')
})
if (me.mustChangePassword) stop(`${adminEmail} precisa trocar a senha antes: entre no sistema com ele, troque e use DEMO_ADMIN_PASSWORD.`)
if ((await admin.get('/api/users?search=altummorada.com.br&pageSize=1')).totalCount > 0) {
  stop('Os dados fictícios já foram carregados neste banco (a equipe @altummorada.com.br existe). Nada foi alterado.')
}
log(`Conectado como ${adminEmail}`)

const settings = await admin.get('/api/settings')
if (!settings.company.cnpj) {
  await admin.put('/api/settings/company', {
    name: 'Altum Morada Imóveis', legalName: 'Altum Morada Negócios Imobiliários Ltda', cnpj: cnpj(), creci: 'J-07841',
    phone: '(41) 3254-7800', email: 'contato@altummorada.com.br', address: 'Av. das Araucárias, 1450, sala 802 — Batel, Curitiba/PR, 80420-000',
    expectedUpdatedAt: settings.company.updatedAt,
  })
  log('Perfil da empresa preenchido')
}

// ---------------- Equipe ----------------
const roles = await admin.get('/api/roles')
const roleId = (name) => roles.find((r) => r.name === name).id
const team = {}
async function member(key, name, email, role, extra = {}) {
  const created = await admin.post('/api/users', { name, email, roleIds: [roleId(role)], phone: phone(), ...extra }, { expect: 201 })
  const session = new Session(key)
  await session.login(email, created.temporaryPassword)
  await session.post('/api/auth/change-password', { currentPassword: created.temporaryPassword, newPassword: demoPassword })
  team[key] = { id: created.user.id, name, email, session }
}
await member('mariana', 'Mariana Costa', 'mariana.costa@altummorada.com.br', 'Gerente', { jobTitle: 'Gerente comercial' })
await member('rafael', 'Rafael Lima', 'rafael.lima@altummorada.com.br', 'Corretor', { creci: '48213-F', creciState: 'PR', jobTitle: 'Corretor de imóveis' })
await member('beatriz', 'Beatriz Souza', 'beatriz.souza@altummorada.com.br', 'Corretor', { creci: '51377-F', creciState: 'PR', jobTitle: 'Corretora de imóveis' })
await member('lucas', 'Lucas Almeida', 'lucas.almeida@altummorada.com.br', 'Corretor', { creci: '46902-F', creciState: 'PR', jobTitle: 'Corretor de imóveis' })
await member('fernanda', 'Fernanda Rocha', 'fernanda.rocha@altummorada.com.br', 'Corretor', { creci: '53014-F', creciState: 'PR', jobTitle: 'Corretora de imóveis' })
await member('carla', 'Carla Mendes', 'carla.mendes@altummorada.com.br', 'Assistente', { jobTitle: 'Assistente administrativa' })
const M = team.mariana.session
const C = team.carla.session
log('Equipe criada (gerente, 4 corretores, assistente)')

// ---------------- Proprietários e clientes ----------------
const banks = ['Banco do Brasil', 'Caixa Econômica Federal', 'Itaú Unibanco', 'Bradesco', 'Sicredi', 'Santander']
const slug = (s) => s.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase().replace(/[^a-z]+/g, '.').replace(/^\.|\.$/g, '')
async function owner(name, { pj = false, district = 'Batel' } = {}) {
  return M.post('/api/owners', {
    personType: pj ? 'Juridica' : 'Fisica', name, tradeName: pj ? name.replace(/ Ltda$/, '') : null, document: pj ? cnpj() : cpf(),
    email: `${slug(name)}@example.com`, phone: phone(), whatsApp: phone(),
    address: { street: 'Rua das Hortênsias', number: String(randomInt(50, 2000)), district, city: 'Curitiba', state: 'PR', zipCode: `80${randomInt(100, 999)}-${randomInt(100, 999)}` },
    bank: { bankName: banks[randomInt(banks.length)], bankBranch: String(randomInt(1000, 9999)), bankAccount: `${randomInt(10000, 99999)}-${randomInt(10)}`, bankAccountType: 'Corrente', pixKey: `${slug(name)}@example.com` },
  }, { expect: 201 })
}
const O = {}
for (const [k, n, o] of [
  ['ricardo', 'Ricardo Albuquerque'], ['sonia', 'Sônia Albuquerque'], ['cecilia', 'Cecília Vasconcelos', { district: 'Bigorrilho' }],
  ['paulo', 'Paulo Henrique Martins', { district: 'Cabral' }], ['vertice', 'Vértice Participações Ltda', { pj: true, district: 'Centro Cívico' }],
  ['marlene', 'Marlene Duarte', { district: 'Água Verde' }], ['gustavo', 'Gustavo Ferraz', { district: 'Rebouças' }],
  ['antonio', 'Antônio Ribeiro', { district: 'Portão' }], ['lucia', 'Lúcia Ribeiro', { district: 'Portão' }],
  ['roberto', 'Roberto Kowalski', { district: 'Santa Felicidade' }], ['elisa', 'Elisa Tanaka', { district: 'Juvevê' }],
]) O[k] = await owner(n, o)
log(`${Object.keys(O).length} proprietários`)

async function client(name, { pj = false, tenant = false, buyer = false, guarantor = false, interests } = {}) {
  return M.post('/api/clients', {
    personType: pj ? 'Juridica' : 'Fisica', name, document: pj ? cnpj() : cpf(), isTenant: tenant, isBuyer: buyer, isGuarantor: guarantor, isInvestor: false,
    contacts: [{ type: 'WhatsApp', value: phone(), isPrimary: true, label: 'Celular' }, { type: 'Email', value: `${slug(name)}@example.com`, isPrimary: false, label: null }],
    interests: interests ?? null,
  }, { expect: 201 })
}
const T = {}
for (const [k, n, o] of [
  ['andre', 'André Moretti', { tenant: true }], ['tatiane', 'Tatiane Borges', { tenant: true }], ['lumen', 'Lumen Contabilidade Ltda', { pj: true, tenant: true }],
  ['leonardo', 'Leonardo Pires', { tenant: true }], ['natalia', 'Natália Reis', { tenant: true }], ['fabio', 'Fábio Correia', { tenant: true }],
  ['marcia', 'Márcia Borges', { guarantor: true }],
  ['otavio', 'Otávio Siqueira', { buyer: true, interests: [{ purpose: 'Compra', propertyTypes: ['Apartamento', 'Cobertura'], cities: ['Curitiba'], districts: ['Batel', 'Bigorrilho'], priceMin: 1200000, priceMax: 1800000, bedroomsMin: 3, parkingMin: 2, notes: 'Prefere andar alto.', isActive: true }] }],
  ['priscila', 'Priscila Antunes', { buyer: true, interests: [{ purpose: 'Locacao', propertyTypes: ['Casa', 'Sobrado'], cities: ['Curitiba'], districts: ['Cabral', 'Juvevê'], priceMin: 3000, priceMax: 4500, bedroomsMin: 3, parkingMin: 1, notes: null, isActive: true }] }],
]) T[k] = await client(n, o)
log(`${Object.keys(T).length} clientes`)

// ---------------- Imóveis ----------------
const features = await M.get('/api/features')
const feat = (...names) => names.map((n) => features.find((f) => f.name === n)?.id).filter(Boolean)
const brokers = { rafael: team.rafael.id, beatriz: team.beatriz.id, lucas: team.lucas.id, fernanda: team.fernanda.id }
const P = {}
const captions = { tower: 'Fachada', house: 'Fachada', sobrado: 'Fachada', commercial: 'Fachada', living: 'Sala de estar', kitchen: 'Cozinha', bedroom: 'Suíte', office: 'Ambiente interno' }
const props = [
  { k: 'p01', title: 'Apartamento 3 quartos com varanda gourmet no Batel', type: 'Apartamento', street: 'Rua Ipê Amarelo', number: '820', complement: 'Ap. 1204', district: 'Batel', zip: '80420-090', total: 142, priv: 118, bed: 3, suites: 1, bath: 3, park: 2, floor: 12, condo: 980, iptu: 3400, f: ['Varanda gourmet', 'Elevador', 'Portaria 24h', 'Academia', 'Piscina', 'Churrasqueira'], owners: [['ricardo', 50], ['sonia', 50]], br: ['rafael', 'beatriz'], offer: ['Locacao', 4200], imgs: ['tower', 'living', 'kitchen', 'bedroom'], desc: 'Apartamento de frente, sol da manhã, varanda gourmet integrada à sala e cozinha planejada. Prédio com lazer completo a duas quadras do Pátio Batel.' },
  { k: 'p02', title: 'Cobertura duplex com terraço e vista para o parque', type: 'Cobertura', street: 'Rua Bem-te-vi', number: '455', complement: 'Cobertura 2201', district: 'Bigorrilho', zip: '80730-150', total: 286, priv: 248, bed: 4, suites: 3, bath: 5, park: 4, floor: 22, condo: 2400, iptu: 9800, f: ['Piscina', 'Espaço gourmet', 'Elevador', 'Portaria 24h', 'Closet', 'Lareira', 'Energia solar'], owners: [['cecilia', 100]], br: ['beatriz'], offer: ['Venda', 2350000], imgs: ['tower', 'living', 'bedroom'], desc: 'Cobertura duplex com piscina privativa, terraço de 60 m² e vista permanente. Quatro suítes, lareira e quatro vagas.' },
  { k: 'p03', title: 'Casa térrea com quintal e espaço gourmet', type: 'Casa', street: 'Rua dos Vinhedos', number: '1288', district: 'Santa Felicidade', zip: '82020-410', total: 360, priv: 210, bed: 3, suites: 1, bath: 3, park: 3, iptu: 4200, f: ['Quintal', 'Churrasqueira', 'Espaço gourmet', 'Cerca elétrica', 'Energia solar'], owners: [['roberto', 100]], br: ['lucas'], offer: ['Venda', 1180000], imgs: ['house', 'living', 'kitchen'], desc: 'Casa térrea em terreno de 360 m², projeto contemporâneo com painéis solares, espaço gourmet e quintal gramado.' },
  { k: 'p04', title: 'Sobrado 3 quartos com quintal no Cabral', type: 'Sobrado', street: 'Rua das Camélias', number: '312', district: 'Cabral', zip: '80035-220', total: 180, priv: 165, bed: 3, suites: 1, bath: 3, park: 2, iptu: 2800, f: ['Quintal', 'Churrasqueira', 'Lavanderia', 'Armários embutidos'], owners: [['paulo', 100]], br: ['rafael'], offer: ['Locacao', 3600], imgs: ['sobrado', 'living', 'bedroom'], desc: 'Sobrado em rua tranquila, próximo a escolas e ao parque. Suíte com sacada, churrasqueira e quintal.' },
  { k: 'p05', title: 'Sala comercial 62 m² no Centro Cívico', type: 'SalaComercial', street: 'Av. dos Pinheirais', number: '1500', complement: 'Sala 804', district: 'Centro Cívico', zip: '80530-010', total: 75, priv: 62, bed: 0, suites: 0, bath: 2, park: 1, floor: 8, condo: 720, iptu: 2100, f: ['Elevador', 'Portaria 24h', 'Ar-condicionado', 'Acessibilidade'], owners: [['vertice', 100]], br: ['lucas'], offer: ['Locacao', 2900], imgs: ['commercial', 'office'], desc: 'Sala com dois ambientes, copa e dois banheiros, em edifício corporativo com recepção e estacionamento rotativo.' },
  { k: 'p06', title: 'Apartamento 2 quartos reformado no Água Verde', type: 'Apartamento', street: 'Rua Sabiá-laranjeira', number: '97', complement: 'Ap. 502', district: 'Água Verde', zip: '80240-030', total: 78, priv: 64, bed: 2, suites: 1, bath: 2, park: 1, floor: 5, condo: 620, iptu: 1500, f: ['Elevador', 'Salão de festas', 'Playground', 'Armários embutidos'], owners: [['marlene', 100]], br: ['beatriz'], offer: ['Locacao', 2650], imgs: ['tower', 'living', 'kitchen'], desc: 'Reformado em 2025: piso vinílico, cozinha planejada e banheiros novos. Perto de mercados, farmácias e linhas de ônibus.' },
  { k: 'p07', title: 'Studio mobiliado no Rebouças', type: 'Kitnet', street: 'Rua das Acácias', number: '230', complement: 'Studio 905', district: 'Rebouças', zip: '80220-110', total: 34, priv: 28, bed: 1, suites: 0, bath: 1, park: 0, floor: 9, furnished: true, condo: 410, iptu: 780, f: ['Elevador', 'Bicicletário', 'Ar-condicionado', 'Lavanderia'], owners: [['gustavo', 100]], br: ['fernanda'], offer: ['Locacao', 1750], imgs: ['tower', 'bedroom'], desc: 'Studio mobiliado e equipado, ideal para estudantes e profissionais. Lavanderia coletiva e bicicletário.' },
  { k: 'p08', title: 'Apartamento garden com 3 suítes no Ecoville', type: 'Apartamento', street: 'Rua Gralha-azul', number: '1750', complement: 'Garden 01', district: 'Mossunguê', zip: '81200-200', total: 210, priv: 168, bed: 3, suites: 3, bath: 4, park: 3, floor: 1, condo: 1650, iptu: 5200, f: ['Piscina', 'Academia', 'Quadra esportiva', 'Condomínio fechado', 'Varanda gourmet'], owners: [['roberto', 100]], br: ['rafael'], offer: ['Venda', 980000], imgs: ['tower', 'living'], desc: 'Garden com 90 m² de área externa, três suítes e condomínio clube.' },
  { k: 'p09', title: 'Casa em condomínio fechado no Campo Comprido', type: 'Casa', street: 'Alameda das Bromélias', number: '44', complement: 'Casa 12', district: 'Campo Comprido', zip: '81230-030', total: 300, priv: 190, bed: 3, suites: 1, bath: 3, park: 2, condo: 850, iptu: 3900, f: ['Condomínio fechado', 'Portaria 24h', 'Piscina', 'Playground', 'Churrasqueira'], owners: [['paulo', 100]], br: ['beatriz'], offer: ['Locacao', 5400], imgs: ['house', 'kitchen', 'living'], desc: 'Casa em condomínio com segurança 24h, área verde e piscina coletiva.' },
  { k: 'p10', title: 'Sobrado geminado 3 quartos no Portão', type: 'Sobrado', street: 'Rua João-de-barro', number: '615', district: 'Portão', zip: '81070-160', total: 140, priv: 120, bed: 3, suites: 1, bath: 2, park: 2, iptu: 1900, f: ['Churrasqueira', 'Lavanderia'], owners: [['antonio', 60], ['lucia', 40]], br: ['lucas'], offer: ['Locacao', 3100], imgs: ['sobrado', 'living'], desc: 'Sobrado geminado com churrasqueira, próximo ao terminal e ao shopping.' },
  { k: 'p11', title: 'Loja de esquina no Alto da XV', type: 'LojaComercial', street: 'Rua Erva-mate', number: '1020', district: 'Alto da XV', zip: '80045-300', total: 120, priv: 110, bed: 0, suites: 0, bath: 1, park: 2, iptu: 3600, f: ['Acessibilidade', 'Câmeras de segurança'], owners: [['vertice', 100]], br: ['fernanda'], offer: ['Locacao', 6800], imgs: ['commercial', 'office'], desc: 'Loja de esquina com 12 m de vitrine, pé-direito duplo e mezanino.' },
  { k: 'p12', title: 'Apartamento 3 quartos com 2 vagas no Juvevê', type: 'Apartamento', street: 'Rua Pinhão', number: '388', complement: 'Ap. 703', district: 'Juvevê', zip: '80030-090', total: 112, priv: 94, bed: 3, suites: 1, bath: 2, park: 2, floor: 7, condo: 780, iptu: 2300, f: ['Elevador', 'Churrasqueira', 'Salão de festas', 'Varanda'], owners: [['elisa', 100]], br: ['rafael', 'fernanda'], offer: ['Venda', 845000], imgs: ['tower', 'living', 'kitchen', 'bedroom'], desc: 'Planta funcional com sacada com churrasqueira, duas vagas e depósito. Rua arborizada perto do Bosque do Papa.' },
]
for (const p of props) {
  const created = await M.post('/api/properties', {
    title: p.title, description: p.desc, type: p.type,
    address: { street: p.street, number: p.number, complement: p.complement ?? null, district: p.district, city: 'Curitiba', state: 'PR', zipCode: p.zip },
    totalArea: p.total, privateArea: p.priv, bedrooms: p.bed, suites: p.suites, bathrooms: p.bath, parkingSpaces: p.park, floor: p.floor ?? null,
    isFurnished: !!p.furnished, acceptsPets: p.type !== 'SalaComercial' && p.type !== 'LojaComercial', condoFeeReference: p.condo ?? null,
    iptuAnnualReference: p.iptu ?? null, featureIds: feat(...p.f),
  }, { expect: 201 })
  const letters = 'abcd'
  for (let i = 0; i < p.imgs.length; i++) {
    const file = path.join(imgDir, `${p.k}-${letters[i]}.jpg`)
    const img = await M.upload(`/api/properties/${created.id}/images`, {}, readFileSync(file), `${p.k}-${captions[p.imgs[i]].toLowerCase().replace(/\W+/g, '-')}.jpg`, 'image/jpeg', 200)
    await soft('legenda', () => M.put(`/api/properties/${created.id}/images/${img.id}/caption`, { caption: captions[p.imgs[i]] }))
  }
  let cur = await M.get(`/api/properties/${created.id}`)
  cur = await M.put(`/api/properties/${created.id}/owners`, { owners: p.owners.map(([o, s]) => ({ ownerId: O[o].id, sharePercent: s })), version: cur.version })
  cur = await soft('corretores', () => M.put(`/api/properties/${created.id}/brokers`, {
    brokers: p.br.map((b, i) => ({ brokerId: brokers[b], role: i === 0 ? 'Captador' : 'Responsavel' })).concat(p.br.length === 1 ? [{ brokerId: brokers[p.br[0]], role: 'Responsavel' }] : []),
    version: cur.version,
  })) ?? await M.get(`/api/properties/${created.id}`)
  cur = await M.post(`/api/properties/${created.id}/status`, { status: 'Ativo', version: cur.version })
  const [purpose, price] = p.offer
  const offer = await M.post(`/api/properties/${created.id}/offers`, {
    purpose, price, acceptsFinancing: purpose === 'Venda', acceptsExchange: false, responsibleBrokerId: brokers[p.br.at(-1)],
    conditions: purpose === 'Venda' ? 'Aceita financiamento bancário e FGTS.' : 'Garantia: caução, fiador ou seguro-fiança.',
  })
  await M.post(`/api/properties/${created.id}/offers/${offer.id}/status`, { status: 'Disponivel', version: offer.version })
  P[p.k] = { id: created.id, code: created.code, offerId: offer.id, title: p.title }
}
log(`${props.length} imóveis com galeria, proprietários, corretores e ofertas`)

// ---------------- Roleta e leads ----------------
const qr = await M.post('/api/presence/qr')
for (const b of ['rafael', 'beatriz', 'lucas']) await team[b].session.post('/api/presence/confirm', { token: qr.token })
log('Rafael, Beatriz e Lucas confirmaram presença pelo QR')

const L = {}
const leads = [
  ['gabriel', 'Gabriel Nogueira', 'Portal', 'Compra', 'Bigorrilho', 1800000, 2500000, 'p02'],
  ['camila', 'Camila Ferreira', 'Site', 'Compra', 'Juvevê', 700000, 900000, 'p12'],
  ['thiago', 'Thiago Bastos', 'Indicacao', 'Compra', 'Ecoville', 850000, 1100000, 'p08'],
  ['larissa', 'Larissa Mendonça', 'WhatsApp', 'Locacao', 'Campo Comprido', 4000, 6000, 'p09'],
  ['felipe', 'Felipe Andrade', 'Redes', 'Compra', 'Santa Felicidade', 1000000, 1300000, 'p03'],
  ['juliana', 'Juliana Pacheco', 'Portal', 'Locacao', 'Alto da XV', 5000, 8000, 'p11'],
  ['rodrigo', 'Rodrigo Vieira', 'Telefone', 'Compra', 'Batel', 1200000, 1600000],
  ['aline', 'Aline Carvalho', 'Site', 'Locacao', 'Água Verde', 2000, 3000],
  ['marcelo', 'Marcelo Tavares', 'Placa', 'Compra', 'Cabral', 600000, 800000],
  ['patricia', 'Patrícia Gomes', 'Presencial', 'Locacao', 'Centro', 1500, 2200],
  ['eduardo', 'Eduardo Ramos', 'Portal', 'Compra', 'Mossunguê', 900000, 1200000],
  ['renata', 'Renata Lopes', 'Indicacao', 'Locacao', 'Bigorrilho', 3000, 4500],
  ['bruno', 'Bruno Teixeira', 'WhatsApp', 'Compra', 'Juvevê', 650000, 800000, 'p12'],
  ['vanessa', 'Vanessa Moraes', 'Redes', 'Locacao', 'Portão', 2500, 3500],
  ['diego', 'Diego Santana', 'Site', 'Compra', 'Santa Felicidade', 900000, 1250000, 'p03'],
  ['sabrina', 'Sabrina Lacerda', 'Portal', 'Compra', 'Batel', 1300000, 1700000],
  ['henrique', 'Henrique Castro', 'Telefone', 'Locacao', 'Centro Cívico', 2500, 3200, 'p05'],
  ['isabela', 'Isabela Freitas', 'Site', 'Compra', 'Ecoville', 800000, 1000000],
]
for (const [k, name, source, interest, region, min, max, pk] of leads) {
  L[k] = await M.post('/api/leads', {
    name, phone: phone(), email: `${slug(name)}@example.com`, source, interest, desiredRegion: region, priceMin: min, priceMax: max,
    propertyId: pk ? P[pk].id : null, notes: pk ? `Interesse no imóvel ${P[pk].code}.` : null,
  }, { expect: 201 })
}
for (const k of ['sabrina', 'isabela']) {
  const d = await M.get(`/api/leads/${L[k].id}`)
  L[k] = await soft('atribuição', () => M.post(`/api/leads/${L[k].id}/assign`, { brokerId: team.fernanda.id, version: d.version })) ?? d
}
const sessionOf = (lead) => Object.values(team).find((t) => t.id === lead.assignedBrokerId)?.session ?? M
const notes = {
  gabriel: [['Ligacao', 'Primeiro contato: procura cobertura com terraço, quer visitar no fim de semana.'], ['Mensagem', 'Enviei a planta e fotos da cobertura pelo WhatsApp.']],
  camila: [['Ligacao', 'Casal com um filho, quer 3 quartos perto de escola. Aprovação de crédito em andamento.']],
  larissa: [['Mensagem', 'Pediu fotos da área de lazer do condomínio.']],
  rodrigo: [['Nota', 'Lead do plantão telefônico, retornar após 18h.']],
  patricia: [['Ligacao', 'Busca studio mobiliado, mudança prevista para fevereiro.']],
  eduardo: [['Mensagem', 'Interessado em garden; enviei opções no Ecoville.']],
  renata: [['Ligacao', 'Tem pet de grande porte; filtrar imóveis que aceitam animais.']],
  henrique: [['Ligacao', 'Escritório de advocacia, precisa de 2 salas e 1 vaga.']],
}
for (const [k, list] of Object.entries(notes)) for (const [kind, content] of list) await soft('nota', () => sessionOf(L[k]).post(`/api/leads/${L[k].id}/notes`, { kind, content }))
async function stage(k, s, lostReason) {
  const d = await M.get(`/api/leads/${L[k].id}`)
  if (d.stage === s) return d
  return soft(`etapa ${k}`, () => M.post(`/api/leads/${L[k].id}/stage`, { stage: s, lostReason: lostReason ?? null, version: d.version }))
}
for (const k of ['patricia', 'eduardo', 'renata', 'henrique', 'isabela']) await stage(k, 'EmContato')
await stage('vanessa', 'Perdido', 'Fechou com outra imobiliária')
log(`${leads.length} leads distribuídos pela roleta`)

// ---------------- Negociações e visitas ----------------
async function linkClient(k) {
  const d = await M.post(`/api/leads/${L[k].id}/client`, {})
  return d.clientId
}
const at = (dayOffset, hh, mm = 0) => { // horário de Brasília → UTC
  const d = addDays(today, dayOffset)
  return new Date(`${d}T${String(hh + 3).padStart(2, '0')}:${String(mm).padStart(2, '0')}:00Z`)
}
async function visit(k, pk, start, notesText, status) {
  const lead = await M.get(`/api/leads/${L[k].id}`)
  const clientId = lead.clientId ?? await linkClient(k)
  if (start < new Date()) return clientId // a API não agenda visitas no passado
  const v = await soft(`visita ${k}`, () => M.post('/api/visits', {
    propertyId: P[pk].id, clientId, brokerId: lead.assignedBrokerId, leadId: L[k].id, negotiationId: null,
    scheduledStart: start.toISOString(), scheduledEnd: new Date(start.getTime() + 3600_000).toISOString(), notes: notesText,
  }))
  const vid = v?.visit ?? v
  if (vid && status) await soft(`status visita ${k}`, () => M.post(`/api/visits/${vid.id}/status`, { status, result: status === 'Realizada' ? 'Cliente gostou da planta e do condomínio.' : null, feedback: null, version: vid.version }))
  return clientId
}
const N = {}
async function negotiation(k, pk, type, target, brokerKey) {
  const lead = await M.get(`/api/leads/${L[k].id}`)
  const clientId = lead.clientId ?? await linkClient(k)
  return M.post('/api/negotiations', { clientId, offerId: P[pk].offerId, type, brokerId: brokerKey ? team[brokerKey].id : lead.assignedBrokerId, leadId: L[k].id, targetAmount: target, notes: null }, { expect: 201 })
}
// N1: cobertura — proposta e contraproposta
await visit('gabriel', 'p02', at(-6, 10), 'Visita com o casal.', 'Realizada')
N.gabriel = await negotiation('gabriel', 'p02', 'Compra', 2250000)
let n1 = await M.post(`/api/negotiations/${N.gabriel.id}/proposals`, { amount: 2180000, paymentMethod: 'Financiamento', conditions: 'Entrada de 40% e saldo financiado.', validUntil: addDays(today, 7), send: true })
await soft('contraproposta', () => M.post(`/api/negotiations/${N.gabriel.id}/proposals/${n1.proposals[0].id}/status`, { status: 'ContraProposta', amount: 2290000, comment: 'Proprietária aceita R$ 2,29 mi com entrada de 50%.', version: n1.proposals[0].version }))
// N2: Juvevê — proposta enviada
await visit('camila', 'p12', at(-3, 15), null, 'Realizada')
N.camila = await negotiation('camila', 'p12', 'Compra', 830000)
await M.post(`/api/negotiations/${N.camila.id}/proposals`, { amount: 815000, paymentMethod: 'Financiamento', conditions: 'Uso de FGTS na entrada.', validUntil: addDays(today, 10), send: true })
// N3: garden Ecoville — venda fechada
await visit('thiago', 'p08', at(-12, 11), null, 'Realizada')
N.thiago = await negotiation('thiago', 'p08', 'Compra', 960000)
await soft('venda', async () => {
  const w = await M.post(`/api/negotiations/${N.thiago.id}/proposals`, { amount: 955000, paymentMethod: 'AVista', conditions: 'Pagamento à vista na escritura.', validUntil: addDays(today, 5), send: true })
  const accepted = await M.post(`/api/negotiations/${N.thiago.id}/proposals/${w.proposals[0].id}/status`, { status: 'Aceita', version: w.proposals[0].version })
  await M.post(`/api/negotiations/${N.thiago.id}/convert-sale`, { version: accepted.version })
})
// N4: casa em condomínio — locação em andamento
await visit('larissa', 'p09', at(1, 10), 'Levar chaves da portaria.', 'Confirmada')
N.larissa = await negotiation('larissa', 'p09', 'Locacao', 5200)
await soft('n4 status', async () => { const d = await M.get(`/api/negotiations/${N.larissa.id}`); await M.post(`/api/negotiations/${N.larissa.id}/status`, { status: 'EmAndamento', reason: null, version: d.version }) })
// N5: casa Santa Felicidade — perdida
N.felipe = await negotiation('felipe', 'p03', 'Compra', 1100000)
await soft('n5 perdida', async () => { const d = await M.get(`/api/negotiations/${N.felipe.id}`); await M.post(`/api/negotiations/${N.felipe.id}/status`, { status: 'Perdida', reason: 'Cliente optou por imóvel em outro bairro.', version: d.version }) })
await stage('felipe', 'Perdido', 'Optou por imóvel em outro bairro')
// Visitas da semana
await visit('juliana', 'p11', at(1, 14, 30), 'Cliente vai levar o arquiteto.', 'Confirmada')
await visit('bruno', 'p12', at(2, 9, 30), null)
await visit('diego', 'p03', at(3, 16), null)
await visit('henrique', 'p05', at(4, 11), 'Confirmar disponibilidade de vaga extra.')
await visit('renata', 'p04', at(4, 17), null)
for (const k of ['juliana', 'bruno', 'diego']) await stage(k, 'VisitaAgendada')
for (const k of ['gabriel', 'camila']) await stage(k, 'Proposta')
log('5 negociações e visitas da semana')

// ---------------- Contratos de locação ----------------
const indexes = await M.get('/api/contracts/adjustment-indexes')
const idx = (code) => (indexes.find((i) => i.code === code || i.name === code) ?? indexes[0]).id
// Datas relativas ao dia da carga: c1 e c5 completam 12 meses (reajuste), a garantia do c1 vence em 20 dias.
const contracts = [
  { k: 'c1', p: 'p01', start: addDays(addMonths(today, -12), 1), rent: 4200, due: 10, index: 'IGPM', condo: 980, tenant: 'andre', owners: [['ricardo', 50, true], ['sonia', 50]], g: { type: 'SeguroFianca', insurer: 'Fiança Segura Seguros S.A.', policyNumber: 'SF-2025-118734', validTo: addDays(today, 20) }, br: 'rafael' },
  { k: 'c2', p: 'p04', start: dayOf(addMonths(today, -11), 5), rent: 3600, due: 5, index: 'IPCA', tenant: 'tatiane', owners: [['paulo', 100, true]], g: { type: 'Fiador', guarantor: 'marcia' }, br: 'rafael' },
  { k: 'c3', p: 'p05', start: dayOf(addMonths(today, -21), 15), rent: 2900, due: 15, index: 'IPCA', condo: 720, tenant: 'lumen', owners: [['vertice', 100, true]], g: { type: 'Caucao', amount: 8700 }, br: 'lucas' },
  { k: 'c4', p: 'p06', start: dayOf(addMonths(today, -10), 10), rent: 2650, due: 10, index: 'IPCA', condo: 620, tenant: 'leonardo', owners: [['marlene', 100, true]], g: { type: 'Caucao', amount: 7950 }, br: 'beatriz' },
  { k: 'c5', p: 'p07', start: dayOf(addMonths(today, -12), 1), rent: 1750, due: 5, index: 'IGPM', tenant: 'natalia', owners: [['gustavo', 100, true]], g: { type: 'TituloCapitalizacao', amount: 5250, insurer: 'Capitaliza Brasil S.A.', policyNumber: 'TC-77821', validTo: lastDay(addMonths(today, 5)) }, br: 'fernanda' },
  { k: 'c6', p: 'p10', start: dayOf(addMonths(today, -8), 15), rent: 3100, due: 15, index: 'IPCA', tenant: 'fabio', owners: [['antonio', 60, true], ['lucia', 40]], g: { type: 'Caucao', amount: 9300 }, br: 'lucas' },
]
const ours = new Set()
const referencePeriod = `${monthName(addMonths(today, -12))} a ${monthName(addMonths(today, -1))}`
const K = {}
for (const c of contracts) {
  const end = addDays(addMonths(c.start, 30), -1)
  const draft = await M.post('/api/contracts', {
    propertyId: P[c.p].id, offerId: P[c.p].offerId, negotiationId: null, brokerId: team[c.br].id, startDate: c.start, endDate: end, initialRent: c.rent, dueDay: c.due,
    adjustmentIndexId: idx(c.index), adjustmentPeriodMonths: 12, lateFeePercent: null, interestPercentMonthly: null, adminFeePercent: 10, proRata: true,
    tenantPaysCondo: !!c.condo, tenantPaysIptu: false, condoAmount: c.condo ?? null, iptuMonthlyAmount: null, notes: null,
    parties: [
      ...c.owners.map(([o, s, primary]) => ({ role: 'Locador', ownerId: O[o].id, sharePercent: s, isPrimary: !!primary })),
      { role: 'Locatario', clientId: T[c.tenant].id, isPrimary: true },
      ...(c.g.guarantor ? [{ role: 'Fiador', clientId: T[c.g.guarantor].id, isPrimary: false }] : []),
    ],
  }, { expect: 201 })
  const g = await M.post(`/api/contracts/${draft.id}/guarantees`, {
    type: c.g.type, amount: c.g.amount ?? null, guarantorClientId: c.g.guarantor ? T[c.g.guarantor].id : null, insurer: c.g.insurer ?? null,
    policyNumber: c.g.policyNumber ?? null, validFrom: c.start, validTo: c.g.validTo ?? null, notes: null, version: draft.version,
  })
  const w = await M.post(`/api/contracts/${draft.id}/send-for-signature`, { version: g.version })
  const active = await M.post(`/api/contracts/${draft.id}/activate`, { signedAt: addDays(c.start, -4), version: w.version })
  K[c.k] = { ...c, id: draft.id, code: draft.code, guaranteeId: active.guarantees[0]?.id }
  ours.add(draft.id)
}
log(`${contracts.length} contratos ativos`)

// ---------------- Cobranças, reajuste e pagamentos ----------------
const ids = Object.values(K).map((c) => c.id)
const firstComp = monthStart(addMonths(today, -6))
for (let comp = firstComp; comp < monthStart(today); comp = addMonths(comp, 1)) await C.post('/api/charges/generate', { competence: comp, contractIds: ids })
// Reajuste anual do c1 (IGP-M) aplicado antes da cobrança de dezembro; c5 fica aguardando aprovação.
await soft('reajuste c1', async () => {
  const p = await M.post('/api/adjustments', { contractId: K.c1.id, adjustmentIndexId: idx('IGPM'), baseDate: addDays(today, -2), referencePeriod, percent: 4.18, source: 'FGV — IGP-M acumulado 12 meses', effectiveCompetence: monthStart(today), confirmNegative: false })
  const a = await admin.post(`/api/adjustments/${p.id}/approve`, { reason: null, version: p.version })
  await admin.post(`/api/adjustments/${p.id}/apply`, { reason: null, version: a.version })
})
await soft('reajuste c5', () => M.post('/api/adjustments', { contractId: K.c5.id, adjustmentIndexId: idx('IGPM'), baseDate: addDays(today, -1), referencePeriod, percent: 4.18, source: 'FGV — IGP-M acumulado 12 meses', effectiveCompetence: monthStart(today), confirmNegative: false }))
await C.post('/api/charges/generate', { competence: monthStart(today), contractIds: ids, extras: [{ contractId: K.c2.id, type: 'TaxaExtra', description: 'Segunda via de chave', amount: 45 }] })

const charges = (await M.get('/api/charges?pageSize=200')).items.filter((ch) => ours.has(ch.contractId))
const methods = ['Pix', 'Pix', 'Pix', 'Boleto', 'Transferencia']
async function pay(ch, date, amount) {
  const preview = await C.post(`/api/charges/${ch.id}/payments/preview`, { paymentDate: date })
  return C.post(`/api/charges/${ch.id}/payments`, {
    paymentDate: date, amount: amount ?? preview.totalDue, method: methods[randomInt(methods.length)], reference: null, notes: null,
    idempotencyKey: uuid(), expectedLateFee: preview.lateFee, expectedInterest: preview.interest, waiveLateCharges: false, waiverReason: null,
  })
}
let paid = 0
for (const ch of charges.sort((a, b) => a.dueDate.localeCompare(b.dueDate))) {
  const c = Object.values(K).find((x) => x.id === ch.contractId)
  const dueMonth = ch.dueDate.slice(0, 7)
  const ago = (n) => monthStart(addMonths(today, -n)).slice(0, 7)
  if (ch.dueDate > today) { // ainda não venceu: alguns locatários pagam adiantado
    if (dueMonth === today.slice(0, 7) && (c.k === 'c1' || c.k === 'c3')) { await soft('pagamento adiantado', () => pay(ch, addDays(today, c.k === 'c1' ? -2 : -3))); paid++ }
    continue
  }
  if (c.k === 'c6' && dueMonth === ago(1)) continue // inadimplente
  if (c.k === 'c6' && dueMonth === ago(2)) { await soft('pagamento atrasado', () => pay(ch, addDays(ch.dueDate, 9))); paid++; continue }
  if (c.k === 'c4' && dueMonth === ago(1)) { await soft('pagamento parcial', () => pay(ch, addDays(ch.dueDate, 2), 1500)); paid++; continue }
  if (c.k === 'c3' && dueMonth === ago(3)) { await soft('pagamento 3 dias', () => pay(ch, addDays(ch.dueDate, 3))); paid++; continue }
  const d = addDays(ch.dueDate, -randomInt(0, 4))
  await soft('pagamento', () => pay(ch, d <= today ? d : today))
  paid++
}
log(`${charges.length} cobranças, ${paid} com pagamento`)

// ---------------- Manutenções e ocorrências ----------------
const U = (k) => team[k].id
async function maintenance(pk, ck, who, requester, title, description, priority, steps, cost, chargeTo = 'Proprietario') {
  let m = await M.post('/api/maintenance', { propertyId: P[pk].id, contractId: ck ? K[ck].id : null, requestedByType: who, requesterName: requester, title, description, priority, responsibleUserId: U('carla') }, { expect: 201 })
  for (const s of steps) {
    m = await soft(`manutenção ${s}`, () => M.post(`/api/maintenance/${m.id}/status`, {
      status: s, comment: { Concluida: 'Serviço concluído e conferido com o locatário.', Aprovada: 'Orçamento aprovado pelo proprietário.', EmAnalise: 'Orçamento solicitado a dois prestadores.' }[s] ?? null,
      costAmount: ['Aprovada', 'Concluida'].includes(s) ? cost : null, chargeTo: ['Aprovada', 'Concluida'].includes(s) ? chargeTo : null, version: m.version,
    })) ?? m
  }
  return m
}
const lock = await maintenance('p04', 'c2', 'Locatario', 'Tatiane Borges', 'Troca da fechadura da porta de entrada', 'Fechadura travando; chaveiro avaliou e recomendou a troca do cilindro.', 'Baixa', ['EmAnalise', 'Aprovada', 'EmExecucao', 'Concluida'], 280)
await maintenance('p06', 'c4', 'Locatario', 'Leonardo Pires', 'Vazamento na torneira da cozinha', 'Gotejamento constante na torneira da pia.', 'Media', ['EmAnalise', 'Aprovada', 'EmExecucao'], 180)
await maintenance('p01', 'c1', 'Imobiliaria', 'Carla Mendes', 'Revisão anual do aquecedor a gás', 'Manutenção preventiva exigida pela seguradora.', 'Alta', ['EmAnalise', 'Aprovada'], 450)
await maintenance('p10', 'c6', 'Locatario', 'Fábio Correia', 'Infiltração na parede do quarto', 'Mancha de umidade após as chuvas, próximo à janela.', 'Urgente', [])
await maintenance('p05', 'c3', 'Locatario', 'Lumen Contabilidade', 'Ar-condicionado não refrigera', 'Aparelho da sala principal liga, mas não gela.', 'Media', ['EmAnalise'])
await soft('ocorrência c6', () => M.post(`/api/contracts/${K.c6.id}/occurrences`, { type: 'Notificacao', description: 'Notificação de atraso enviada por e-mail e WhatsApp ao locatário.', occurredOn: addDays(today, -4), responsibleUserId: U('carla') }))
await soft('ocorrência c1', async () => {
  const o = await M.post(`/api/contracts/${K.c1.id}/occurrences`, { type: 'Vistoria', description: 'Vistoria periódica do imóvel com o locatário.', occurredOn: addDays(today, -20), responsibleUserId: U('rafael') })
  await M.post(`/api/occurrences/${o.id}/close`, { status: 'Resolvida', resolution: 'Imóvel em bom estado; sem pendências.', version: o.version })
})
log('Manutenções e ocorrências')

// ---------------- Repasses ----------------
let transfers = 0
for (let m = -6; m <= 0; m++) {
  const periodEnd = m === 0 ? today : lastDay(addMonths(today, m))
  const calc = await soft(`repasse ${periodEnd}`, () => C.post('/api/transfers/calculate', { periodEnd }))
  for (const t of (calc?.created ?? []).filter((x) => ours.has(x.contractId))) {
    transfers++
    let cur = await M.get(`/api/transfers/${t.id}`)
    if (m === 0 && t.contractId === K.c2.id && lock?.id) {
      cur = await soft('dedução', () => M.post(`/api/transfers/${t.id}/deductions`, { type: 'Manutencao', description: 'Troca da fechadura (OS concluída)', amount: 280, maintenanceRequestId: lock.id, version: cur.version })) ?? cur
    }
    if (m === 0) continue // calculado, aguardando aprovação
    if (m === -1 && transfers % 2 === 0) continue
    cur = await soft('aprovar repasse', () => M.post(`/api/transfers/${t.id}/approve`, { version: cur.version })) ?? cur
    if (m === -1) continue // aprovado, aguardando pagamento
    const paidAt = addDays(periodEnd, 6) <= today ? addDays(periodEnd, 6) : today
    await soft('baixa repasse', () => M.post(`/api/transfers/${t.id}/mark-paid`, { paidAt, reference: `PIX ${paidAt.split('-').reverse().join('/')}`, version: cur.version }))
  }
}
log(`${transfers} repasses (pagos, aprovados e calculados)`)

// ---------------- Documentos ----------------
const docs = [
  ['Contrato', K.c1.id, 'Contrato', `Contrato de locação ${K.c1.code} — assinado`, ['Locação residencial', `Imóvel ${P.p01.code}`, 'Documento de demonstração (dados fictícios).']],
  ['Garantia', K.c1.guaranteeId, 'Apolice', 'Apólice de seguro-fiança SF-2025-118734', ['Seguro-fiança locatícia', 'Documento de demonstração (dados fictícios).']],
  ['Contrato', K.c1.id, 'Vistoria', 'Laudo de vistoria de entrada', ['Vistoria de entrada com registro fotográfico', 'Documento de demonstração (dados fictícios).']],
  ['Imovel', P.p01.id, 'Matricula', 'Matrícula atualizada do imóvel', ['Certidão de inteiro teor', 'Documento de demonstração (dados fictícios).']],
  ['Contrato', K.c6.id, 'Contrato', `Contrato de locação ${K.c6.code} — assinado`, ['Locação residencial', 'Documento de demonstração (dados fictícios).']],
  ['Proprietario', O.ricardo.id, 'Identificacao', 'Documento de identificação', ['Documento de demonstração (dados fictícios).']],
]
for (const [target, targetId, category, title, lines] of docs) {
  if (!targetId) continue
  await soft(`documento ${title}`, () => M.upload('/api/documents', { target, targetId, category, title }, pdfDoc(title, lines), `${slug(title)}.pdf`, 'application/pdf'))
}
log(`${docs.length} documentos`)

console.log(`
Carga concluída${warnings ? ` com ${warnings} aviso(s)` : ''}.`)
console.log('Entre com qualquer pessoa da equipe fictícia (senha = SEED_DEMO_PASSWORD do .env):')
for (const t of Object.values(team)) console.log(`  ${t.email}`)

