# Testes E2E contra o stack implantado

Scripts Node (≥ 22, sem dependências) que exercitam o sistema **como implantado**: Nginx (HTTPS, cabeçalhos, proxy),
API em container, MySQL e volume de arquivos. Complementam os testes de integração do backend (`backend/tests`), que
cobrem as regras em detalhe sem o proxy.

| Script | O que valida | Critérios de aceite |
|---|---|---|
| `acceptance.mjs` | Fluxo completo: ambiente, login e troca de senha, permissões, imóveis/proprietários/galeria, clientes e corretores, roleta por QR, negociação → venda, contrato com garantia, cobranças idempotentes, pagamentos parciais/integrais, reajuste com aprovador distinto, repasses, dashboard, relatórios, documentos e auditoria | 1–12 |
| `verify-restore.mjs` | Ambiente restaurado: login, registros, arquivos com hash idêntico ao original, indicadores | 13 |
| `concurrency.mjs` | Vários usuários simultâneos: disputas pela mesma cobrança/imóvel/competência/repasse e carga mista de leitura e escrita; sem 5xx, um único vencedor por disputa, saldos fechando | 14 |

> Criam dados reais (usuários `e2e-*@altum.local`, imóveis, contrato…). Rode em **homologação** ou num ambiente
> de teste, nunca na base de produção em uso. Desative os usuários de teste depois (tela de Usuários).

## Variáveis

| Variável | Uso |
|---|---|
| `E2E_BASE_URL` | Endereço do Nginx (padrão `https://localhost`) |
| `E2E_ADMIN_EMAIL` / `E2E_ADMIN_PASSWORD` | Administrador do ambiente |
| `E2E_ADMIN_NEW_PASSWORD` | Só no primeiro uso, quando o administrador ainda precisa trocar a senha inicial |
| `E2E_CA` | Certificado em que confiar (padrão `infrastructure/nginx/certs/altum.crt`; repassado ao Node como `NODE_EXTRA_CA_CERTS`) |
| `E2E_STATE_FILE` | `acceptance.mjs` grava ids e hashes (nunca senhas); `verify-restore.mjs` lê |
| `E2E_USERS` / `E2E_SECONDS` | `concurrency.mjs`: usuários simultâneos (padrão 6) e duração da carga (padrão 30 s) |

Senhas dos usuários criados pelos scripts são aleatórias, ficam só em memória e não são impressas.

## Roteiro de validação de uma implantação (Fase 8)

```bash
# 1) Fluxos essenciais no ambiente de origem
E2E_BASE_URL=https://altum.local E2E_ADMIN_EMAIL=… E2E_ADMIN_PASSWORD=… E2E_STATE_FILE=e2e-state.json node tests/e2e/acceptance.mjs
# 2) Uso simultâneo
E2E_USERS=9 E2E_SECONDS=60 E2E_BASE_URL=… E2E_ADMIN_EMAIL=… E2E_ADMIN_PASSWORD=… node tests/e2e/concurrency.mjs
# 3) Backup na origem; restauração no outro ambiente (docs/deployment.md §6–7); depois:
E2E_BASE_URL=https://outro-servidor E2E_ADMIN_PASSWORD=… E2E_STATE_FILE=e2e-state.json node tests/e2e/verify-restore.mjs
```

O limite de login (10 por minuto por IP) vale também aqui: todos os usuários simulados saem do mesmo IP, então os
scripts esperam a janela quando recebem 429 — esperado, não é falha.
