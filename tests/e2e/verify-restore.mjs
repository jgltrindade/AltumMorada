// Confere um ambiente restaurado (critério de aceite 13) com o estado salvo por acceptance.mjs (E2E_STATE_FILE):
// login, registros, arquivos (hash idêntico ao enviado antes do backup), relatórios e auditoria.
import { readFileSync } from 'node:fs'
import { BASE, Session, abort, check, ensureTrustedCa, finish, requireEnv, sha256, step } from './lib.mjs'

ensureTrustedCa()
const NAME = 'Verificação da restauração'
const state = JSON.parse(readFileSync(requireEnv('E2E_STATE_FILE'), 'utf8'))
const email = process.env.E2E_ADMIN_EMAIL ?? state.adminEmail
const password = requireEnv('E2E_ADMIN_PASSWORD')
const { rental, sale } = state

try {
  console.log(`${NAME} em ${BASE} (dados da execução ${state.run}, origem ${state.baseUrl})`)
  const admin = new Session('admin')

  await step('Acesso', async () => {
    const ready = await admin.raw('GET', '/api/health/ready')
    check(ready.status === 200, 'API pronta')
    const me = await admin.login(email, password)
    check(me.mustChangePassword === false, 'Administrador entra com a senha vigente no backup')
  })

  await step('Registros', async () => {
    const contract = await admin.get(`/api/contracts/${rental.contractId}`)
    check(contract.code === rental.contractCode && contract.status === 'Ativo', `Contrato ${rental.contractCode} ativo`)
    check(contract.parties.filter((p) => p.role === 'Locador').length === 2, 'Partes do contrato preservadas')
    const charge = await admin.get(`/api/charges/${rental.overdueChargeId}`)
    check(charge.status === 'Paga' && charge.payments.length >= 2, 'Cobrança e pagamentos preservados')
    const negotiation = await admin.get(`/api/leads/${sale.leadId}`)
    check(negotiation.stage === 'Ganho', 'Lead e negociação preservados')
    const audit = await admin.get(`/api/audit?entityType=Document&entityId=${rental.documentId}`)
    check(audit.items.length > 0, 'Trilha de auditoria preservada')
  })

  await step('Arquivos', async () => {
    const doc = await admin.download(`/api/documents/${rental.documentId}/content`)
    check(sha256(doc.buffer) === rental.documentSha, 'Documento do contrato idêntico ao original')
    const gdoc = await admin.download(`/api/documents/${rental.guaranteeDocumentId}/content`)
    check(sha256(gdoc.buffer) === rental.guaranteeDocumentSha, 'Anexo da garantia idêntico ao original')
    const image = await admin.download(`/api/properties/${rental.propertyId}/images/${rental.imageId}/content`)
    check(sha256(image.buffer) === rental.imageSha, 'Imagem do imóvel idêntica à original')
  })

  await step('Indicadores', async () => {
    const dash = await admin.get('/api/dashboard')
    check(dash.rentals.activeContracts >= 1, 'Dashboard calcula sobre os dados restaurados')
    const transfers = await admin.get('/api/reports/transfers?view=Pagos')
    check(JSON.stringify(transfers).includes(String(rental.paidTransferNet)), 'Repasse pago aparece no relatório')
  })

  finish(NAME)
} catch (e) {
  abort(NAME, e)
}
