# Volta CALC-PWA-01: instalar a calculadora como app e voltar à plataforma

Ficha: `docs/tarefas/CALC-PWA-01.md`. Igor aprovou em 12/12: a calculadora fica no `github.io`; o botão de voltar fica no cabeçalho, visível.

## O que mudou
**S1 e S2 (Casillas_app_2, ramo `ajuste-CALC-PWA-01`, base `casillas-2.0` em `ffd975e`, um commit só porque as duas fatias dividem o arquivo novo):**
- `js/plataforma.js` (novo): faixa de convite embaixo da tela. No Android e no Windows usa a janela do Chrome; no iPhone mostra o passo a passo; se o app já estiver instalado, diz para abrir pelo ícone. "Agora não" esconde por 14 dias. Também liga o botão "Plataforma Casillas".
- `js/plataforma-regras.js` (novo): regras puras (lista de endereços aceitos no `?voltar=`, qual convite mostrar, se é iPhone).
- `index.html`: tira o botão flutuante antigo "📲 Instalar App"; botão "← Plataforma" visível no cabeçalho, ao lado da engrenagem, em todas as telas (o Igor achou o item do menu escondido; segundo commit); carrega `js/plataforma.js`.
- `manifest.json`: `id` igual ao que o Chrome já usa (`./index.html`), `launch_handler` `navigate-existing`, `related_applications`.
- `service-worker.js`: só `CACHE_VERSION` (`casillas-v22-calc-pwa-01`) e os dois arquivos novos na lista.
- `css/layout.css`: estilo da faixa no lugar do estilo do botão antigo.
- `js/menu.js`: "Compartilhar" aponta para `https://casillas.com.br/`.
- `tests/plataforma.test.mjs` (novo, 4 testes).

**S3 (CNCSTUDIO):** `platform-ui.js` junta `?voltar=<origem da plataforma>` ao abrir a calculadora e o Consultor. `PlatformModules.cs` (.exe) não mudou: sem o parâmetro, a calculadora volta para `https://code.casillas.com.br/`.

## Conferido (Linux, Chromium sem tela)
- Testes novos 4/4; `production-gate validate` verde (sintaxe de 109 arquivos, trial-access, gate); `test:ev3` verde; `access-app` e `ev3` 30/30; montagem do `_site` pelo gate sem arquivo faltando.
- Suíte `tests/**`: 3 arquivos falham igual no `casillas-2.0` sem a mudança (precisam do banco local do Supabase em Docker): `activation-rate-limit`, `ev2-migration`, `offline-access-db`.
- Página servida localmente, com o `app.js` trocado por um vazio (o login real não roda na nuvem): `?voltar=` da prévia é guardado e sai da barra de endereço; endereço de golpe é ignorado; convite aparece com o `beforeinstallprompt` simulado; "Instalar" chama a janela do Chrome; "Agora não" não volta depois de recarregar; iPhone mostra o passo a passo; os dois botões levam para a prévia ou para `code.casillas.com.br`.
- `withReturn` do `platform-ui.js` conferido no Node (calculadora e Consultor recebem o parâmetro; outros links não mudam).
- Fotos em `calc-pwa-01/fotos/` nos arquivos do projeto (celular 390×844 e 360, iPhone, PC 1280×720).

## Não deu para conferir
- Instalar de verdade e abrir pelo ícone (só no celular do Igor).
- Se o card da plataforma abre o app instalado ou fica no Chrome (decisão do Android).
- Tela com login de verdade (a faixa e o menu foram vistos sem o `app.js`).
- Windows com Chrome e o .exe.

## Testes alterados
Nenhum.

## Decisões pendentes
- Publicar a calculadora: rodar o `static.yml` do Casillas_app_2 depois do merge (só o Igor).
- O APK antigo de `casillas.com.br/download` continua abrindo o app velho.
