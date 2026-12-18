# Ficha DIST-01: download do .exe com link fixo e página /baixar/
Tamanho: M (dois repositórios e workflow; cada fatia é P) · Modelo: Opus no plano + Sonnet na execução
Base: origin/dev em 2ee513a · Revisão: 18/12, Igor escolheu Release do GitHub em vez do R2 · Ramo: `ajuste-DIST-01` no CNCSTUDIO (S2) e `ajuste-DIST-01` no Casillas-landing (S3, S4)
Objetivo: o instalador do Casillas Code (Inno Setup, ~61 MB, gerado pelo CI na `main`) ganha um link fixo e uma página de download em casillas.com.br, para clientes de teste.
Ler: `.github/workflows/ci.yml` (job `installer`), `installer/CncStudio.iss`, `index.html` do Casillas-landing
Pode mexer: `.github/workflows/ci.yml` (só o job `installer`, com liberação), `docs/novidades-desktop.md` (novo), no Casillas-landing: `baixar/index.html` (novo), `_redirects` (novo), `_headers` (novo), `index.html` (só links e FAQ)
Não pode mexer: `src/`, `PlatformModules.cs`, `account.js`, Supabase, páginas de vendas (`/app/`, `/code/`), preços
Testes autorizados a mudar: nenhum (não há teste de C# envolvido)
Imagem de referência: `docs/tarefas/dist-01/referencia-baixar-pc.png` e `referencia-baixar-celular.png` (HTML em `referencia-baixar.html`). Aguarda OK do Igor.

## Antes de tudo (S0, só o Igor)
- A `main` hoje (8143884, PR 302) gera o .exe **1.0.N sem conta nem teste de 30 dias**. A licença (PR 306) e a versão 1.3.0 (PR 303) estão só no `dev`. **Não publicar instalador para cliente antes de um `dev → main` com os PRs 303 a 308.** Até lá, o CI não cria Release (o passo da S2 só entra junto ou depois desse `dev → main`).

## Onde guardar: Release do GitHub (escolha do Igor, 18/12)
O site (Cloudflare Pages) aceita no máximo 25 MiB por arquivo; o instalador tem ~61 MB. Um .zip não resolve (o instalador já sai comprimido e o aviso do Windows continua). Entre Google Drive à mão, Release do GitHub e Cloudflare R2, o Igor escolheu a **Release**: automática, sem configurar nada na Cloudflare, grátis, até 2 GiB por arquivo.
- **Link fixo:** `https://github.com/martinsdesiqueiraigor-art/CNCSTUDIO/releases/latest/download/CasillasCode-Setup.exe` (sempre a última versão).
- **Limite conhecido:** se o CNCSTUDIO voltar a ser privado, o download passa a exigir login no GitHub e o link quebra. Saída nesse dia: trocar para o R2 (`downloads.casillas.com.br`) mudando o S2, uma linha do `_redirects` e de onde a página lê a versão. O link mostra o nome do repositório e do usuário do GitHub.
- **Tags:** cada Release cria uma tag (`code-v1.3.0.412`). A regra "tag só o Igor" vale para tag manual; esta ficha, aprovada, autoriza o CI a criar só essas tags `code-v*`, só em push na `main`.

## O que o Igor faz (S1)
1. Liberar `.github/workflows/` em `.claude/liberados.local` para a S2.
2. Nada na Cloudflare, nenhum segredo novo: o CI usa o `GITHUB_TOKEN` que já existe.

## Fatias
**S1 (Igor):** a liberação acima. Sem código.

**S2 (CNCSTUDIO, P): o CI publica o instalador a cada push na `main`.**
- No job `installer`: `permissions: contents: write`. Último passo, só quando `github.ref == refs/heads/main` e `github.event_name == push`:
  - lê a versão do nome `CasillasCode-Setup-<versão>.exe`;
  - copia o arquivo também como `CasillasCode-Setup.exe` (nome fixo para o link `latest`);
  - novidades: seção `## <CasillasVersion>` de `docs/novidades-desktop.md` (arquivo novo, escrito no PR `dev → main`); sem seção, a Release sai só com "Casillas Code <versão>";
  - `gh release create code-v<versão> <os dois .exe> --title "Casillas Code <versão>" --notes-file novidades.md --latest` (com `GH_TOKEN: ${{ github.token }}`). Se o run for reexecutado e a Release já existir: `gh release upload --clobber`;
  - escreve no resumo do run o link e o SHA-256.
- O GitHub já mostra o SHA-256 de cada arquivo da Release (campo `digest`); não precisa de arquivo à parte.
- Não muda nada nos PRs nem na Prévia; o artefato do Actions continua.
- Conferência: YAML/`actionlint`. A prova real é o primeiro push na `main` depois do merge (Igor).

**S3 (Casillas-landing, P): página `/baixar/`**, igual à imagem aprovada.
- Botão laranja "Baixar para Windows (61 MB)" aponta para o link fixo. Versão, data, tamanho, SHA-256 e novidades vêm de `api.github.com/repos/martinsdesiqueiraigor-art/CNCSTUDIO/releases/latest` (aceita leitura direto do navegador; limite de 60 leituras/hora por visitante, sobra). Sem JavaScript ou se a leitura falhar, o botão continua funcionando e os campos somem (nada inventado).
- "Ver versões anteriores" → página de Releases do GitHub.
- Guia do aviso do Windows (SmartScreen "Mais informações" → "Executar assim mesmo"; navegador "Manter"), desenhado em HTML, sem imagem da Microsoft.
- "Outras formas de usar": Code no navegador (`code.casillas.com.br`) e Calculadora no Android (ver decisão D4).
- No celular: o botão continua, com a linha "Abra esta página no computador" e botão "Copiar link".
- Imagens em arquivos (`assets/`), não base64. Tela mínima 1280×720 e 360 px de largura.
- `_redirects`: `/baixar/windows https://github.com/martinsdesiqueiraigor-art/CNCSTUDIO/releases/latest/download/CasillasCode-Setup.exe 302` (link curto para WhatsApp; é a única linha a trocar se um dia for para o R2) e `/download/ /baixar/ 302`. O `/download/Casillas.apk` continua respondendo.
- `_headers`: `Content-Type: application/vnd.android.package-archive` para o `.apk`.

**S4 (Casillas-landing, P): links na home.**
- "Baixar" no menu de cima e no rodapé; no cartão do Code, segundo botão "Baixar para Windows"; no cartão do CAM, "CAM completo no Windows" → `/baixar/`.
- FAQ "Preciso instalar algo?": trocar por "Não para começar. Para o computador da empresa, baixe o Casillas Code para Windows" com link.
- Sem mexer em preço, `/app/`, `/code/`.

**S5 (conferência).** Fotos headless 1280×720 e 360 px da `/baixar/` e da home, com a resposta da API simulada. Depois que o Igor publicar: `curl -I` em `casillas.com.br/baixar/windows` (302 → 200, tamanho certo) e SHA-256 do baixado igual ao da Release. No PC (pendente para o Igor): baixar, passar pelo aviso, instalar, abrir, conferir 1.3.0 no rodapé e o pedido de login.

## Pronto quando (o Igor)
1. `casillas.com.br/baixar/` mostra 1.3.0, data e tamanho certos, e o botão baixa o instalador.
2. `casillas.com.br/baixar/windows` baixa o mesmo arquivo (link para mandar no WhatsApp).
3. O instalador baixado instala, abre com 1.3.0 no rodapé e pede a conta.
4. Um novo push na `main` cria uma Release nova e a página troca de versão sem ninguém mexer no site.

## O que NÃO fazer
- Nunca colar token, ID de conta ou senha no chat, em ficha, em commit ou em log. O passo usa só o `GITHUB_TOKEN` do próprio run e não imprime variáveis.
- Não publicar o instalador da `main` atual (sem licença). Nada vai ao ar antes do `dev → main` com 303 a 308.
- Não criar Release nem tag à mão; não dar ao CI permissão de escrita fora do job `installer`.
- Não fazer merge no Casillas-landing: merge na `main` dele publica o site na hora; é do Igor.
- Não rodar workflow à mão, não mexer em Supabase, preço ou páginas de vendas.
- Não escrever na página que o programa é "seguro" ou "verificado": o aviso existe porque não há assinatura (DIST-ASSINA-01 é outra ficha).

## Decisões do Igor
- **D1 Onde guardar:** Release do GitHub (decidido 18/12).
- **D2 Endereço da página:** `casillas.com.br/baixar/` **(recomendado, português)**, com `/download/` levando para lá.
- **D3 Quando publicar:** a cada push na `main` **(recomendado; a `main` já é "versão para cliente")** ou só quando `CasillasVersion` mudar.
- **D4 Android:** esconder o APK atual (abre a calculadora antiga) e mostrar "instalar pelo navegador" da calculadora **(recomendado)**, ou linkar o APK como está.
- **D5 Download aberto ou só com login:** aberto **(recomendado: o .exe já pede conta e o servidor controla os 30 dias)**.
- **D6 Novidades:** arquivo `docs/novidades-desktop.md` escrito no PR `dev → main` **(recomendado)**, ou sem lista de novidades.

## Depois (fichas próprias, fora desta)
DIST-ATUALIZA-01 (o .exe lê a última Release e avisa versão nova), DIST-ASSINA-01 (certificado e assinatura no CI, acaba o aviso), trocar `casillas-code.pages.dev` por `code.casillas.com.br` em `PlatformModules.cs` (arquivo protegido).

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/DIST-01-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.

Fontes conferidas em 18/12/2026: SHA-256 nas Releases (github.blog/changelog/2025-06-03-releases-now-expose-digests-for-release-assets), preço e limites do R2 (developers.cloudflare.com/r2/pricing e /r2/platform/limits, para a saída futura), `_redirects` com destino externo no Cloudflare Pages (developers.cloudflare.com/pages/platform/redirects).
