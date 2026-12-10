# CAM e Code: estado (09/12/2026)

Marcas: **conferido** = visto no GitHub em 09/12; **relatado** = resumo da outra conversa.

## Ramos (conferido)
- `dev` = `ec44cfd` (merge do PR 264). Repositório privado.
- `main` = `9f27418`. Antes: `30fd860`.
- **Atenção:** o PR 254 (título "docs: CAM-STOCK-00") entrou na `main` em 08/12 17:58 com 150 commits e 232 arquivos (98 em `src/`), até o PR 253. O CI publicou a web e o painel de ativação no Cloudflare. Falta o Igor dizer se era para publicar.

## No `dev` (PRs conferidos como juntados; conteúdo relatado)
| PR | SHA | O que é |
|---|---|---|
| 248 | 2038c51 | Code web em tela larga |
| 249 | 3bdd1cb | documentação |
| 250 | 05751e1 | WEB-UI-01: menus, celular, cores das ferramentas |
| 251 | 9eafbc2 | SIM-COR-01: cores por ferramenta (torno, 4º eixo, 3+2) |
| 252 | 74730cf | WEB-SETUP-TORNO-01: barra deitada, comprimento preso |
| 253 | 0065459 | SIM-INICIO-01: início e passo da simulação |
| 255 | 8bc8c00 | desenho das ferramentas e cotas do bruto (web) |
| 256 | c98b914 | pastilha pelo código ISO |
| 257 | 91392de | pastilha por listas |
| 258 | e7732c7 | F1/T1 nos Exemplos |
| 259 | 338506e | Setup lista os T e grava BRUTO/FERRAMENTA (só a web grava) |
| 260 | d9f8d92 | porta-ferramenta com os últimos valores |
| 261 | b565559 | AVISOS-01: G28 informação, alerta G00 no material na web |
| 262 | cc6c98a | retenção dos artefatos do Actions |
| 263 | a3fda37 | CAM-NOVO-01: Salvar, Descartar ou Cancelar |
| 264 | ec44cfd | bedame de face; T1 sem o G00 falso |

## Testado (relatado)
- Igor aprovou: 255 (web) e 261 (prévia).
- Só na nuvem: 263 e 264 (app sem tela, 2.492 testes do Core).
- Igor ainda não conferiu: 3D da pastilha ISO (256), 3D com barra presa (252), 263 e 264 no .exe.

## Pendências
- Igor: trocar a senha da conta de teste do WindFire; apagar ramos mesclados (`limpeza-actions/ramos-para-apagar.txt`); conferir 263 e 264 no .exe.
- Abertas: WEB-CAM-01 (CAM web em duas colunas); .exe gravar bruto e ferramentas no programa; janela de login com celular deitado; 3D com barra presa.
- `CLAUDE.md` do repositório ainda diz "Repositório público" (está privado).
- Nada testado em máquina.

## Próximo passo
TORNO-PERFIL-02: comparar a ficha e o plano antigos (nesta pasta) com o plano novo em 5 fatias; rever sobre o `dev` atual; só então a S1, com OK do Igor.
O plano antigo parte de `c753ddb`. Depois disso mudaram `LatheJobView.Props.cs`, `LatheJobView.axaml.cs`, `CamHandoffProgram.cs`, `T1Part.cs`, `T1.casillas-job`, `T1.casillas-ferramentas` e `T1.nc` (ainda 202 linhas).

## Só ideia (nada aprovado)
Avisos com solução; conferência do suporte; folha de setup no CAM; importar biblioteca do Fusion; CAM-RELER-01; TORNO-VEREDITO-01; TORNO-AVISOS-OP-01; Z seguro como planos no 3D; tempo por operação.
