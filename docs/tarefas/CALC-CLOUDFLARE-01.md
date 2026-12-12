# Ficha CALC-CLOUDFLARE-01: levar a calculadora para o casillas.com.br
Tamanho: G (mexe em 3 repositórios, arquivo protegido `PlatformModules.cs` e configuração de login no Supabase) · Modelo: Opus no plano + Sonnet na execução
Base: CNCSTUDIO `origin/dev` em `1495f9c` · Casillas_app_2 `casillas-2.0` em `ffd975e` · Casillas-landing `main` em `42407c6`
Ramos: `doc-CALC-CLOUDFLARE-01` (esta ficha) · `ajuste-CALC-CLOUDFLARE-01` em cada repositório de código · Pasta: `C:\Projetos\_worktrees\CALC-CLOUDFLARE-01`
Objetivo: a calculadora (repo `Casillas_app_2`) volta ao ar no Cloudflare, num endereço do casillas.com.br, e todos os links apontam para ele.
Ler: `Casillas_app_2/AGENTS.md` (regras de publicação), `Casillas_app_2/.github/scripts/production-gate.mjs`, `Casillas_app_2/js/auth.js`
Pode mexer: só os arquivos listados em cada fatia.
Não pode mexer: o workflow `static.yml` do Casillas_app_2; Supabase (só o Igor, no painel); painel do Cloudflare (só o Igor); APK.
Testes autorizados a mudar: nenhum.

## Situação hoje (conferido em 12/12)
- A calculadora fica em `martinsdesiqueiraigor-art.github.io/Casillas_app_2/` e dá 404: o GitHub Pages desse repo está desligado.
- Links para esse endereço:
  - CNCSTUDIO: `src/CncStudio.App/Modules/PlatformModules.cs:33` (protegido), `src/CncStudio.Web/wwwroot/platform-ui.js:19` e `:167` (Consultor, `#/modulo/consultor-tecnico`), `README.md:27` (só o nome do repo).
  - Casillas-landing: `index.html:202` (botão "Abrir as calculadoras"), `app/index.html:280, 293, 392, 442, 460`, `v6/index.html:163, 174, 296, 302`, `antiga/index.html:177, 187, 218, 220`.
  - Casillas_app_2: `js/menu.js:163` aponta o site para `github.io/Casillas-landing/` (velho; trocar por `https://casillas.com.br/`).
  - CNCSTUDIO `conheca.html:422` aponta para `github.io/Casillas-landing/app/` (trocar por `https://casillas.com.br/app/`).
- O APK de `casillas.com.br/download` abre `github.io/Casillas_app/` (repo antigo, ainda no ar). Fica fora desta ficha.
- Cloudflare Pages tem `casillas-code`, `casillas-code-painel` e `casillas-landing` (casillas.com.br, deploy manual). A calculadora não está em nenhum.

## A calculadora funciona fora do github.io? (lido no código)
- Caminhos: todos relativos (`./index.html`, `css/…`, `js/…`). Rotas por `#/…`. Funciona na raiz de um domínio e também numa subpasta. Nenhum caminho começa com `/`.
- Service worker: registrado por `new URL('../service-worker.js', import.meta.url)`, escopo `./`, lista de cache relativa. Funciona. Precisa de `_headers` com `Cache-Control: no-cache` para `service-worker.js` (no Cloudflare o padrão pode guardar em cache).
- Login: `auth.js` manda o link de volta para `new URL('auth.html', location.href)`, então segue o endereço novo. **Mas o Supabase só aceita volta para endereços liberados**: o Igor precisa incluir o endereço novo em Authentication > URL Configuration > Redirect URLs.
- Teste de 30 dias e licença: conferidos no servidor (`supabase.rpc`); a sessão fica no `localStorage`. Mudar de endereço pede login de novo; o teste não recomeça.
- Dados locais (histórico, favoritos no IndexedDB) ficam presos ao endereço velho. Como o velho está fora do ar, não há como copiar. Aceitar (produto não distribuído).
- Publicação: o repo tem regra "push não é publicação" e monta o site com `production-gate.mjs build`, que exige SHA aprovado. Para o Cloudflare precisa de um modo de montar `_site` sem a conferência de SHA (a aprovação passa a ser o merge num ramo de publicação, ver S2).

## Onde publicar (decisão do Igor)
O `_redirects` do Cloudflare Pages **não faz proxy para outro domínio**, só redireciona ([documentação](https://developers.cloudflare.com/pages/configuration/redirects/)). Então `casillas.com.br/calculadora` servindo a calculadora "por dentro" exige copiar os arquivos para o Casillas-landing ou um Worker.

| Opção | Como | Prós | Contras |
|---|---|---|---|
| **A (recomendada)** | Projeto novo `casillas-calculadora` no Pages, ligado ao repo `Casillas_app_2`, domínio `calculadora.casillas.com.br`; no landing, `_redirects` com `/calculadora → https://calculadora.casillas.com.br/ 301` | Uma fonte só; deploy pelo Git; `casillas.com.br/calculadora` funciona como atalho | Endereço final é o subdomínio |
| B | Copiar o `_site` para `Casillas-landing/calculadora/` | Endereço exato `casillas.com.br/calculadora/` | Duas cópias; deploy manual do landing a cada versão; service worker da calculadora divide a origem com o site de vendas |
| C | Worker na rota `casillas.com.br/calculadora/*` buscando do `casillas-calculadora.pages.dev` | Endereço exato e fonte única | Mais uma peça para manter; Workers fora do que já usamos |

## Fatias
**S1 (Casillas_app_2, código, P):** modo `site` no `production-gate.mjs` que só monta `_site` (mesma lista `publicPaths` e mesmas conferências de arquivo, sem SHA); `_headers` (no-cache para `service-worker.js`, `index.html`, `manifest.json`) copiado para `_site`; `menu.js:163` → `https://casillas.com.br/`; subir `CACHE_VERSION`. Teste: `node --test` existente + servir `_site` local na raiz e em `/calculadora/` e abrir no Chromium sem tela (início, um cálculo, Consultor por `#/modulo/consultor-tecnico`, offline depois de carregar). Fotos 1280×720 e celular. PR rascunho para `casillas-2.0`.

**S2 (Igor, painéis):**
1. Cloudflare > Workers & Pages > Create > Pages > Connect to Git > `Casillas_app_2`. Production branch: `publicado` (ramo novo; só recebe merge aprovado, mantém "push não é publicação"). Build command: `node .github/scripts/production-gate.mjs site _site`. Output: `_site`. Desligar deploy automático de prévias dos outros ramos.
2. Custom domains > `calculadora.casillas.com.br` (DNS já está no Cloudflare).
3. Supabase > Authentication > URL Configuration > Redirect URLs: incluir `https://calculadora.casillas.com.br/**` (e o `*.pages.dev` se quiser testar antes).
4. Merge do PR da S1 e do `casillas-2.0` no `publicado`.

**S3 (Claude, conferência):** abrir `calculadora.casillas.com.br` no Chromium sem tela: carrega, cálculo, Consultor, offline, tela de login abre (login de verdade só com a conta de teste do Igor). Sem mudar nada.

**S4 (CNCSTUDIO, código, P):** `PlatformModules.cs:33` (pedir liberação em `.claude/liberados.local`), `platform-ui.js:19` e `:167`, `conheca.html:422`. PR rascunho para o `dev`. Teste: compilar o App; prévia web abre o card e o Consultor no endereço novo.

**S5 (Casillas-landing, código, P):** trocar os 14 links acima por `https://calculadora.casillas.com.br/`; criar `_redirects` com `/calculadora https://calculadora.casillas.com.br/ 301` e `/calculadora/* https://calculadora.casillas.com.br/:splat 301`. PR rascunho. O Igor publica pelo upload manual de sempre.

Ordem: S1 → S2 → S3 → S4 e S5 (só depois do endereço novo responder).

## Riscos
- **Deploy manual do landing:** o upload substitui o site inteiro. Subir a pasta inteira do `main` atualizado, nunca só os arquivos mudados. Conferir `casillas.com.br`, `/app/`, `/code/` e `/download/` depois.
- Links trocados antes do endereço novo existir quebram tudo: S4 e S5 só depois da S3.
- Quem tinha o app instalado pelo github.io perde o atalho (já está fora do ar).
- Supabase sem o endereço novo: login cai na página errada ou é recusado.
- Página de vendas: só troca de link, sem texto nem preço (regra de vendas: só com ordem; esta ficha é a ordem só para os links).

## Pronto quando (o Igor, pelo celular)
1. `calculadora.casillas.com.br` abre, calcula e funciona offline depois de aberto.
2. `casillas.com.br/calculadora` leva para lá.
3. Login e teste de 30 dias funcionam no endereço novo.
4. Card "Casillas Calculadoras" e Consultor na prévia do Code web e no .exe abrem o endereço novo.

Decisões já tomadas: nenhuma (opção A, B ou C fica com o Igor).

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/<ID>-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
