# Ficha CALC-PWA-01: instalar a calculadora como app e voltar à plataforma
Tamanho: P (2 repositórios, poucos arquivos, reversível; não mexe em G-code, conta nem licença) · Modelo: Sonnet
Base: CNCSTUDIO `origin/dev` em `ef01a78` · Casillas_app_2 `casillas-2.0` em `ffd975e`
Ramos: `doc-CALC-PWA-01` (esta ficha) · `ajuste-CALC-PWA-01` no Casillas_app_2 e no CNCSTUDIO · Pasta: `C:\Projetos\_worktrees\CALC-PWA-01`
Objetivo: na primeira visita a calculadora convida a instalar; depois de instalada, abre como app (também pelo card da plataforma); e tem um botão para voltar à plataforma Casillas.
Ler: `Casillas_app_2/AGENTS.md` (§14 autorizações e §16 núcleo protegido), `Casillas_app_2/js/app.js` (`initInstallButton`), `CNCSTUDIO/src/CncStudio.Web/wwwroot/platform-ui.js`
Pode mexer: Casillas_app_2 `index.html`, `manifest.json`, `js/app.js`, `js/menu.js`, `css/layout.css`, um arquivo novo `js/install.js`, testes novos em `tests/`; CNCSTUDIO `src/CncStudio.Web/wwwroot/platform-ui.js`.
Não pode mexer: `service-worker.js` (núcleo protegido do Casillas_app_2: só a linha `CACHE_VERSION` e a lista de cache para incluir `js/install.js`, e só porque esta ficha autoriza); `static.yml`; `PlatformModules.cs`; Supabase; Casillas-landing; APK.
Testes autorizados a mudar: nenhum.

## Situação hoje (lido no código em 12/12)
- **Manifest** (`manifest.json`): `start_url ./index.html`, `scope ./`, `display standalone`, retrato, tema `#0d1117`, ícones 192 e 512 só `purpose any` (sem `maskable`, sem `id`). Já é instalável.
- **Service worker** registrado com escopo `./`, cache offline. Funciona.
- **Instalar** já existe: botão flutuante "📲 Instalar App" (`index.html:30`, `app.js:241`), que só aparece quando o Chrome dispara `beforeinstallprompt`. Não explica nada, não aparece no iPhone e some para sempre depois de "não" na janela do Chrome.
- **Voltar à plataforma**: não existe. O menu só tem "Compartilhar", apontando para o endereço velho `github.io/Casillas-landing/` (`menu.js:163`).
- **Plataforma** abre a calculadora com `window.open(url, '_blank', 'noopener')` (`platform-ui.js:115`); o .exe abre no navegador padrão (`PlatformModules.cs:33`).
- **APK de `casillas.com.br/download`**: é um TWA (Bubblewrap), pacote `io.github.martinsdesiqueiraigor_art.twa`, versão 1.3.1, abre `github.io/Casillas_app/` (o **app antigo**, repo `Casillas_app`), não a calculadora nova. Para abrir sem barra de endereço o TWA precisa de `/.well-known/assetlinks.json` na raiz do domínio `martinsdesiqueiraigor-art.github.io`, e esse repo de site de usuário não foi encontrado: provavelmente abre com a barra de endereço (conferir no celular). Não serve para a calculadora nova.

## O que cada aparelho permite
| Pedido | Android (Chrome) | iPhone (Safari) | Windows (Chrome/Edge) |
|---|---|---|---|
| Convidar a instalar | Sim: janela do próprio Chrome pelo `beforeinstallprompt` | Não há janela: só explicar "Compartilhar > Adicionar à Tela de Início" | Sim, igual ao Android |
| Abrir o app instalado no lugar do navegador | O app instalado vira um WebAPK com "intent filter" no `scope`: link vindo de outro app abre o app. Toque num link dentro de uma aba do Chrome nem sempre passa para o app (conferir no celular) | Não: link sempre abre no Safari | Chrome 139+ abre no app instalado por padrão (o usuário pode desligar); `launch_handler` escolhe reaproveitar a janela |
| Saber se já está instalado | `getInstalledRelatedApps()` (mesma origem) | Não | `getInstalledRelatedApps()` |

Nenhuma página consegue forçar a abertura do app: quem decide é o sistema. O que a ficha faz é deixar tudo pronto para o sistema escolher o app e, quando ele não escolher, avisar o usuário.

## Fatias
**S1 (Casillas_app_2, P): convite para instalar.** `js/install.js` novo, chamado no lugar de `initInstallButton`:
- Não mostra nada se já roda como app (`matchMedia('(display-mode: standalone)')` ou `navigator.standalone`).
- Android/Windows: guarda o `beforeinstallprompt` e mostra uma faixa embaixo, no lugar do botão flutuante: "Instale a Calculadora Casillas: abre direto pelo ícone e funciona sem internet." [Instalar] [Agora não]. "Agora não" esconde por 14 dias (`localStorage cc.instalar.adiado`).
- iPhone/iPad no Safari: a mesma faixa com o passo a passo (ícone Compartilhar, "Adicionar à Tela de Início"), botão só "Entendi".
- Já instalado e aberto no navegador: se `getInstalledRelatedApps()` achar o app, a faixa diz "Você já tem o app. Abra pelo ícone Casillas na tela inicial."
- `manifest.json`: `id: "./index.html"` (o mesmo valor que o Chrome já usa hoje, para não criar um segundo app), `launch_handler: { "client_mode": "focus-existing" }`, `related_applications: [{ "platform": "webapp", "url": "./manifest.json" }]`.
- `service-worker.js`: incluir `./js/install.js` na lista e subir `CACHE_VERSION` (só isso).
- Teste: `node --test` existente; teste novo da regra de quando mostrar (standalone, adiado, iOS, Android) com funções puras; Chromium sem tela em 390×844 e 1280×720 com `beforeinstallprompt` simulado. Fotos.

**S2 (Casillas_app_2, P): botão "Voltar à plataforma Casillas".**
- Primeiro item do menu lateral (☰) e no menu ⋮: "← Plataforma Casillas".
- Endereço: o parâmetro `?voltar=` da URL, só se for de uma lista fixa (`https://code.casillas.com.br`, `https://casillas-code.pages.dev`, `https://*.casillas-code.pages.dev`, `https://casillas.com.br`); guardado em `localStorage cc.voltar` para as próximas aberturas pelo ícone. Sem parâmetro: `https://code.casillas.com.br/`. Endereço fora da lista é ignorado (evita link de golpe).
- Abre na mesma aba quando a calculadora está no navegador; no app instalado abre fora (o sistema leva para o app da plataforma, se instalado, ou para o navegador).
- `menu.js:163`: "Compartilhar" passa a apontar `https://casillas.com.br/`.
- Teste: regra da lista com funções puras; Chromium sem tela com e sem `?voltar=`. Fotos.

**S3 (CNCSTUDIO, P): a plataforma manda o endereço de volta.** `platform-ui.js`: ao abrir a calculadora e o Consultor (linhas 19, 115 e 167), juntar `?voltar=` + `location.origin` antes do `#`. Assim a prévia do `dev` volta para a prévia e o site volta para o site. `PlatformModules.cs` (.exe) não muda: sem parâmetro, a calculadora volta para `code.casillas.com.br`. Teste: prévia web, card e Consultor abrem com o parâmetro.

**S4 (Igor):** aprovar os PRs; publicar a calculadora pelo `static.yml` (só ele roda); no celular, seguir o roteiro "Pronto quando".

Ordem: S1 → S2 → S3. S1 e S2 no mesmo PR rascunho para `casillas-2.0`; S3 em PR rascunho para o `dev` do CNCSTUDIO.

## Como esta ficha se combina com a CALC-CLOUDFLARE-01 (PR 283)
- Tudo aqui usa caminhos relativos e uma lista de endereços: funciona no `github.io` hoje e no `calculadora.casillas.com.br` depois, sem refazer.
- **O app instalado fica preso ao endereço.** Se a calculadora mudar de endereço, quem instalou pelo `github.io` fica com o app velho e precisa instalar de novo. Por isso: fazer o código desta ficha já, mas o Igor (e qualquer pessoa) só instala de verdade depois de decidido o endereço. Se a CLOUDFLARE-01 sair, ela ganha uma fatia: o `github.io` passa a mostrar "A calculadora mudou de endereço" com o link novo.
- As duas mexem em `platform-ui.js` (linhas 19 e 167) e `menu.js:163`: a que entrar por segundo ajusta a outra.
- APK próprio da calculadora (TWA com barra escondida) só faz sentido no domínio próprio, onde dá para pôr `/.well-known/assetlinks.json`. Fica para ficha separada, depois da CLOUDFLARE-01, e só se o Igor quiser loja ou APK: o app instalado pelo Chrome já é um APK (WebAPK).

## Riscos
- `id` errado no manifest cria um segundo app e deixa o velho órfão: usar o mesmo valor de hoje (`./index.html`) e conferir no Chromium (Application > Manifest).
- O Chrome decide quando disparar `beforeinstallprompt`; pode não aparecer na primeira abertura. A faixa só aparece quando o Chrome deixa (no iPhone, sempre na primeira).
- Abrir pelo card da plataforma pode continuar no navegador no Android (toque dentro do Chrome). Se for assim, a faixa "Você já tem o app" cobre; não há como forçar.
- `service-worker.js` é núcleo protegido: só as duas mudanças listadas.
- Desligar a faixa errado irrita o usuário: no máximo uma vez a cada 14 dias.

## Pronto quando (o Igor, pelo celular e, quando voltar, no PC)
1. Android, primeira visita no Chrome: aparece a faixa; "Instalar" põe o ícone Casillas na tela inicial; o ícone abre sem barra de endereço.
2. "Agora não" some e não volta na próxima abertura.
3. Já instalado: card "Casillas Calculadoras" da plataforma abre o app (ou, se o Android mantiver no Chrome, a faixa "Você já tem o app" aparece).
4. "← Plataforma Casillas" na calculadora volta para a plataforma (prévia volta para a prévia).
5. iPhone (se houver um à mão): aparece o passo a passo.
6. Pendente para o PC: Windows com Chrome, card do .exe abre a calculadora instalada.

Decisões já tomadas: nenhuma. Para o Igor decidir: (a) instalar já no `github.io` ou esperar o endereço da CLOUDFLARE-01; (b) texto e lugar do botão de voltar (proposta: primeiro item do menu ☰ e do ⋮).

## O que o Igor precisa fazer
- Aprovar esta ficha (e as escolhas a e b).
- Depois dos PRs: rodar o `static.yml` da calculadora e fazer o roteiro acima no celular.
- O APK antigo (`casillas.com.br/download`) segue abrindo o app velho; trocar ou tirar é decisão da página de vendas, fora desta ficha.

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/<ID>-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
