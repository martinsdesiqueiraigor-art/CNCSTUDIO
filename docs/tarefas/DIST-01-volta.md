# Volta DIST-01: download do .exe com link fixo e página /baixar/

Ficha aprovada pelo Igor em 18/12 (Release do GitHub no lugar do R2; D2 a D6 como recomendado). Ele também deu o OK para editar `.github/workflows/` (S1).

## Por fatia
- **S2 (CNCSTUDIO, PR #309, commit 8bfba24):** novo job `release` no `ci.yml`, só em push na `main`, depois do `installer`. Cria a Release `code-v<versão>` com o instalador versionado e a cópia `CasillasCode-Setup.exe`. Novidades vêm de `docs/novidades-desktop.md` (novo, seção `## 1.3.0`). `contents: write` só nesse job, com o `GITHUB_TOKEN`.
- **S3 (Casillas-landing, PR #2, commit a04916b):** `baixar/index.html` e `_redirects` (`/baixar/windows`, `/download`).
- **S4 (Casillas-landing, PR #2, commit f833986):** links na home (menu, cartões Code e CAM, caixa "Instale", rodapé, FAQ).
- **S5:** fotos em `dist-01/fotos/` (project files).

## Conferido
- YAML válido. Script do passo rodado no Linux com `gh` simulado: tag `code-v1.3.0.412`, os dois arquivos, novidades e resumo certos.
- Página em 1280×720 e 360 px, com a Release simulada e sem Release (campos somem, botão fica).
- APK no ar já sai com o tipo certo, então `_headers` não foi preciso.

## Não deu para conferir
- O job no GitHub (só roda em push na `main`). Os redirecionamentos no Cloudflare. Baixar e instalar no Windows.

## Ordem para publicar (Igor)
1. Merge do #309 no `dev`.
2. `dev → main` (leva também 303 a 308: licença e 1.3.0). O CI cria a primeira Release.
3. Conferir a Release no GitHub. Só então o merge do PR #2 do Casillas-landing (publica o site).

## Testes alterados
Nenhum.

## Pendências
- Instalar pelo `casillas.com.br/baixar/windows` no PC e conferir 1.3.0 no rodapé e o pedido de conta.
- Fichas futuras: DIST-ATUALIZA-01, DIST-ASSINA-01, trocar `casillas-code.pages.dev` em `PlatformModules.cs`.
