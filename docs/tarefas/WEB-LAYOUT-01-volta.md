# WEB-LAYOUT-01: Volta (Code web em tela larga: tela inicial e Setup de usinagem)

Ficha P aprovada pelo Igor em 02/12. Base: `dev` em `c753ddb`. Ramo `ajuste-WEB-LAYOUT-01`, dois commits, um por fatia:
- F1: tela inicial (`platform-ui.js`);
- F2: Setup de usinagem (`setup-ui.js`).

Só tela: nenhum arquivo do Core, do App desktop, do `account.js`, do service worker ou de workflow foi tocado. Nenhum teste existente mudou.

## O que mudou
- **Tela inicial, a partir de 1000 px (F1):** cabeçalho com a marca à esquerda e sino e engrenagem à direita; Consultor Técnico em faixa larga; 9 cartões em grade 3×3 (sem cartão sozinho), com o ícone grande à esquerda e nome e descrição inteira à direita; conteúdo centralizado com largura máxima de 1200 px. Cabe em 1280×720 sem rolar. A grade 3×3 foi escolhida em lugar de 4 colunas, porque 9 módulos em 4 colunas deixam um cartão órfão (decisão registrada na ficha).
- **Setup de usinagem, a partir de 1000 px (F2):** conteúdo centralizado (largura máxima de 1100 px); coluna esquerda fixa com a montagem ilustrativa e a referência dimensional (rola sozinha se não couber); coluna direita com Bruto, Fixação, Posição no programa e Ferramenta; campos em duas colunas; na Ferramenta, o desenho fica ao lado dos campos; Cancelar e Salvar setup presos no rodapé. Fresa e torno usam o mesmo código, e o torno foi conferido à parte.
- Como: regras CSS `@media (min-width:1000px)` num `<style>` (com `!important` onde o estilo inline atual exige). No Setup, os mesmos elementos (montagem, referência dimensional, formulário, erro e botões) são só reposicionados por `matchMedia`, sem recriar nada; ao redimensionar com o Setup aberto, o layout troca e o que foi digitado fica.

## Conferido (Chrome sem tela, fotos em 1920×1080, 1366×768 e 1280×720; antes e depois)
- Tela inicial: antes reproduz o print do Igor (bloco de uns 1000 px no alto, mais da metade da tela vazia); depois preenche a tela sem rolar em 1280×720 e 1366×768.
- Setup, fresa e torno, em 1280×720 e 1920×1080: duas colunas, rodapé fixo, ferramenta com desenho ao lado dos campos, "Tipo de ferramenta" inteiro sem corte.
- **Celular (360×760) e tela média (800 px): pixels iguais aos de antes**, comparados imagem a imagem para a tela inicial e para o Setup (fresa e torno).
- **O JSON salvo é igual ao de antes** (Setup de fresa e de torno, em 360, 800, 1280 e 1920 px; comparado com a versão anterior do `setup-ui.js`).
- Redimensionar com o Setup aberto (1280 → 600 → 1280) troca o layout sem erro, e Cancelar devolve `null`.
- Suíte do Core uma vez no portão (o Core não mudou, é só para confirmar que nada quebrou; inclui o teste mestre `CamJobGoldenTests`): 2400 verdes e 2 em Skip, 0 falhas.

## Não deu para conferir
- O Code web real no navegador do Igor e no desktop (`casillascode.exe`): a conferência foi numa página de teste que carrega `platform-ui.js` e `setup-ui.js` direto (o .NET/WebAssembly não foi montado). O Setup foi aberto com um JSON de exemplo de fresa e de torno; não passou pelo C# (`editMachiningSetup`).
- Setup com bruto tubo, sextavado, cilindro deitado e "Origem do bruto: Do programa": o layout vale para eles (mesmos blocos), mas não foi fotografado um a um.
- Janela entre 1000 e 1100 px de largura e telas acima de 1920 px: só por regra de CSS, sem foto.
- Teste de verdade no seu computador, com a tela aberta: fica para você, se quiser olhar antes do merge.

## Testes alterados
Nenhum.

## Decisões pendentes para o Igor
Nenhuma. (A tela inicial ficou em 3×3; se preferir 4 colunas, dá para trocar numa ficha pequena.)

Sem merge, sem tag e sem workflow à mão.
