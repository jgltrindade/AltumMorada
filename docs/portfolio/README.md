# Altum Morada — imagens para portfólio

Capturas do sistema rodando no stack de produção (Nginx + API + MySQL em Docker), com **dados fictícios**: nomes,
CPFs/CNPJs, telefones, endereços e valores foram gerados para a demonstração. As fotos dos imóveis são ilustrações
vetoriais criadas para isso; a foto da tela de login é uma imagem gerada por IA de um imóvel fictício. Interface na
identidade "corporativo moderno" (2026-12-09). Data de referência dos dados: 11/12/2026.

## Capas

| Arquivo | Tamanho | Uso sugerido |
|---|---|---|
| `capa-marca.png` | 3200×1800 (16:9) | Capa principal (topo do README): marca, foto do login e a divisa em ondas da tela de entrada |
| `capa-hero.png` | 3200×1800 (16:9) | Destaque do projeto: dashboard no navegador + imóvel no celular |
| `capa-social.png` | 2400×1260 (1,91:1) | LinkedIn / Open Graph / card de repositório |
| `capa-modulos.png` | 3200×2640 | Visão geral dos módulos (imóveis, leads, contratos, relatórios) |
| `capa-financeiro.png` | 3200×1800 | Destaque das regras financeiras (cobrança parcial em atraso + extrato de repasse) |

## Telas

`telas/desktop/` traz 1440×900 a 2x (2880×1800). Os arquivos `*-completo.png` são a página inteira.

| Tela | Arquivo |
|---|---|
| Login (foto de imóvel fictício) | `01-login` |
| Início: indicadores por área, "Requer atenção", carteira e próximas visitas | `02-dashboard` |
| Imóveis: lista, detalhe, galeria e ofertas | `03-imoveis`, `04-imovel-*` |
| Proprietários e clientes (documentos mascarados) | `05-proprietarios`, `06-clientes` |
| Leads: funil, detalhe, roleta por presença | `07-leads-funil`, `08-lead-detalhe`, `09-roleta` |
| Negociações e visitas | `10-negociacoes`, `11-negociacao-detalhe`, `12-visitas` |
| Contratos | `13-contratos`, `14-contrato-detalhe` |
| Cobranças: lista, parcial e em atraso | `15-cobrancas`, `16-cobranca-*` |
| Reajustes, repasses e extrato | `17-reajustes`, `18-repasses`, `19-repasse-detalhe` |
| Manutenções | `20-manutencoes` |
| Relatórios: financeiro, inadimplência e comercial | `21-*`, `22-*`, `23-*` |
| Auditoria, configurações e usuários | `24-auditoria`, `25-configuracoes`, `26-usuarios` |
| QR de presença (tela da recepção) | `27-presenca-qr` |

`telas/mobile/` traz 390×844 a 3x (1170×2532): início, imóveis, detalhe e galeria, funil, cobrança em atraso,
menu lateral e a confirmação de presença pelo QR no celular do corretor (`m07`, `m08`).
