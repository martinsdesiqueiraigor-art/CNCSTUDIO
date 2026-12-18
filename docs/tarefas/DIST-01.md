# Ficha DIST-01: download do .exe com link fixo e página /baixar/
Tamanho: M (dois repositórios e workflow; cada fatia é P) · Modelo: Opus no plano + Sonnet na execução
Base: origin/dev em 2ee513a · Ramo: `ajuste-DIST-01` no CNCSTUDIO (S2) e `ajuste-DIST-01` no Casillas-landing (S3, S4)
Objetivo: o instalador do Casillas Code (Inno Setup, ~61 MB, gerado pelo CI na `main`) ganha um link fixo e uma página de download em casillas.com.br, para clientes de teste.
Ler: `.github/workflows/ci.yml` (job `installer`), `installer/CncStudio.iss`, `index.html` do Casillas-landing
Pode mexer: `.github/workflows/ci.yml` (só o job `installer`, com liberação), `docs/novidades-desktop.md` (novo), no Casillas-landing: `baixar/index.html` (novo), `_redirects` (novo), `_headers` (novo), `index.html` (só links e FAQ)
Não pode mexer: `src/`, `PlatformModules.cs`, `account.js`, Supabase, páginas de vendas (`/app/`, `/code/`), preços
Testes autorizados a mudar: nenhum (não há teste de C# envolvido)
Imagem de referência: `docs/tarefas/dist-01/referencia-baixar-pc.png` e `referencia-baixar-celular.png` (HTML em `referencia-baixar.html`). Aguarda OK do Igor.

## Antes de tudo (S0, só o Igor)
- A `main` hoje (8143884, PR 302) gera o .exe **1.0.N sem conta nem teste de 30 dias**. A licença (PR 306) e a versão 1.3.0 (PR 303) estão só no `dev`. **Não publicar instalador para cliente antes de um `dev → main` com os PRs 303 a 308.** Até lá, nada vai para o R2.

## Onde guardar: R2 × GitHub Release
| | Cloudflare R2 (`downloads.casillas.com.br`) | GitHub Release do CNCSTUDIO |
|---|---|---|
| Custo | Grátis até 10 GB guardados, 10 milhões de downloads/mês; saída grátis | Grátis |
| Link | `downloads.casillas.com.br/windows/CasillasCode-Setup.exe` (domínio da Casillas) | `github.com/martinsdesiqueiraigor-art/CNCSTUDIO/releases/...` (mostra repositório e usuário) |
| Se o repositório voltar a ser privado | Continua funcionando | **Quebra**: download de release privada exige login no GitHub |
| Tamanho máximo | 5 GiB por envio | 2 GiB por arquivo |
| O que o Igor cria | Bucket, domínio, regra de limpeza, token (abaixo) | Nada (o CI já tem `GITHUB_TOKEN`) |
| Atualização automática depois (DIST-ATUALIZA-01) | Lê `latest.json` no mesmo domínio | Lê a API do GitHub (limite de 60 consultas/hora por IP) |

**Recomendação: R2.** Domínio próprio, independe de o repositório ser público, e o `.exe` já fala com a Cloudflare. A Release só vale se o Igor quiser zero configuração e garantir que o repositório fica público.

## O que o Igor cria na Cloudflare (S1, painel; nada de segredo no chat)
1. R2 → Criar bucket `casillas-downloads` (localização automática).
2. No bucket → Configurações → Domínio personalizado → `downloads.casillas.com.br` (o DNS já está na Cloudflare, ela cria sozinha). **Não** ligar o endereço `r2.dev` (é só para teste, tem limite).
3. Configurações → CORS: permitir `GET` de `https://casillas.com.br` (a página lê o `latest.json`).
4. Configurações → Regras de ciclo de vida: apagar objetos com prefixo `windows/versoes/` depois de 180 dias (o arquivo "último" nunca some).
5. Gerenciar tokens da API do R2 → Criar token **"Leitura e gravação de objetos"**, só para o bucket `casillas-downloads`.
6. No GitHub, CNCSTUDIO → Settings → Secrets → Actions → novo segredo `CLOUDFLARE_R2_TOKEN` com o token. O `CLOUDFLARE_ACCOUNT_ID` já existe.
7. Liberar `.github/workflows/` em `.claude/liberados.local` para a S2.

Se preferir não criar token novo: dar ao token atual (`CLOUDFLARE_API_TOKEN`) a permissão "R2 Storage: Edit". Menos seguro (o mesmo token publica o site e grava arquivos); recomendo o token separado.

## Fatias
**S1 (Igor): Cloudflare e segredo**, como acima. Sem código.

**S2 (CNCSTUDIO, P): o CI publica o instalador a cada push na `main`.**
- No fim do job `installer` (Windows), só quando `github.ref == refs/heads/main`, `github.event_name == push` e o segredo existe (senão pula, como o passo do Cloudflare Pages):
  - calcula versão (lida do nome `CasillasCode-Setup-<versão>.exe`), tamanho e SHA-256;
  - monta `latest.json`: `{ versao: "1.3.0", build: 412, data: "2026-12-18", tamanho: 63963136, sha256, arquivo, novidades: [...] }`. As novidades saem da seção `## 1.3.0` de `docs/novidades-desktop.md` (arquivo novo, escrito no PR `dev → main`);
  - envia com `npx wrangler r2 object put --remote` (token em `CLOUDFLARE_API_TOKEN` só dentro do passo, vindo de `secrets.CLOUDFLARE_R2_TOKEN`):
    - `windows/versoes/CasillasCode-Setup-1.3.0.412.exe` (guardado 180 dias);
    - `windows/CasillasCode-Setup.exe` (**link fixo**, sempre o último; `Cache-Control: no-cache`);
    - `windows/latest.json` (`Cache-Control: no-cache`, `application/json`);
  - escreve no resumo do run o link e o SHA-256.
- A ordem é: arquivo versionado → arquivo fixo → `latest.json` por último (a página nunca aponta para algo que ainda não subiu).
- Não muda nada nos PRs nem na Prévia; o artefato do Actions continua.
- Conferência: `actionlint`/YAML; como não dá para rodar o workflow à mão, a prova real é o primeiro push na `main` depois do merge (Igor).

**S3 (Casillas-landing, P): página `/baixar/`**, igual à imagem aprovada.
- Botão laranja "Baixar para Windows (61 MB)" aponta para o link fixo. Versão, build, data, tamanho, SHA-256 e novidades vêm do `latest.json`; sem JavaScript ou se a leitura falhar, o botão continua funcionando e os campos somem (nada inventado).
- Guia do aviso do Windows (SmartScreen "Mais informações" → "Executar assim mesmo"; navegador "Manter"), desenhado em HTML, sem imagem da Microsoft.
- "Outras formas de usar": Code no navegador (`code.casillas.com.br`) e Calculadora no Android (ver decisão D4).
- No celular: o botão continua, com a linha "Abra esta página no computador" e botão "Copiar link".
- Imagens em arquivos (`assets/`), não base64. Tela mínima 1280×720 e 360 px de largura.
- `_redirects`: `/baixar/windows https://downloads.casillas.com.br/windows/CasillasCode-Setup.exe 302` (link curto para WhatsApp) e `/download/ /baixar/ 302`. O `/download/Casillas.apk` continua respondendo.
- `_headers`: `Content-Type: application/vnd.android.package-archive` para o `.apk`.

**S4 (Casillas-landing, P): links na home.**
- "Baixar" no menu de cima e no rodapé; no cartão do Code, segundo botão "Baixar para Windows"; no cartão do CAM, "CAM completo no Windows" → `/baixar/`.
- FAQ "Preciso instalar algo?": trocar por "Não para começar. Para o computador da empresa, baixe o Casillas Code para Windows" com link.
- Sem mexer em preço, `/app/`, `/code/`.

**S5 (conferência).** Fotos headless 1280×720 e 360 px da `/baixar/` e da home com o `latest.json` de exemplo. Depois que o Igor publicar: `curl -I` no link fixo (200, tamanho certo), SHA-256 do baixado igual ao do `latest.json`. No PC (pendente para o Igor): baixar, passar pelo aviso, instalar, abrir, conferir 1.3.0 no rodapé e o pedido de login.

## Pronto quando (o Igor)
1. `casillas.com.br/baixar/` mostra 1.3.0, data e tamanho certos, e o botão baixa o instalador.
2. `casillas.com.br/baixar/windows` baixa o mesmo arquivo (link para mandar no WhatsApp).
3. O instalador baixado instala, abre com 1.3.0 no rodapé e pede a conta.
4. Um novo push na `main` troca a versão na página sem ninguém mexer no site.

## O que NÃO fazer
- Nunca colar token, ID de conta ou senha no chat, em ficha, em commit ou em log. O token só vive nos Secrets do GitHub; o passo não imprime variáveis.
- Não ligar o `r2.dev` público nem dar ao token acesso a outros buckets ou ao site.
- Não publicar o instalador da `main` atual (sem licença). Nada vai ao ar antes do `dev → main` com 303 a 308.
- Não fazer merge no Casillas-landing: merge na `main` dele publica o site na hora; é do Igor.
- Não rodar workflow à mão, não criar tag nem Release, não mexer em Supabase, preço ou páginas de vendas.
- Não escrever na página que o programa é "seguro" ou "verificado": o aviso existe porque não há assinatura (DIST-ASSINA-01 é outra ficha).

## Decisões do Igor (com recomendação)
- **D1 Onde guardar:** R2 em `downloads.casillas.com.br` **(recomendado)** ou GitHub Release.
- **D2 Endereço da página:** `casillas.com.br/baixar/` **(recomendado, português)**, com `/download/` levando para lá.
- **D3 Quando publicar:** a cada push na `main` **(recomendado; a `main` já é "versão para cliente")** ou só quando `CasillasVersion` mudar.
- **D4 Android:** esconder o APK atual (abre a calculadora antiga) e mostrar "instalar pelo navegador" da calculadora **(recomendado)**, ou linkar o APK como está.
- **D5 Download aberto ou só com login:** aberto **(recomendado: o .exe já pede conta e o servidor controla os 30 dias)**; só com login exige Supabase Storage (ficha G).
- **D6 Novidades:** arquivo `docs/novidades-desktop.md` escrito no PR `dev → main` **(recomendado)**, ou sem lista de novidades.

## Depois (fichas próprias, fora desta)
DIST-ATUALIZA-01 (o .exe lê `latest.json` e avisa versão nova), DIST-ASSINA-01 (certificado e assinatura no CI, acaba o aviso), trocar `casillas-code.pages.dev` por `code.casillas.com.br` em `PlatformModules.cs` (arquivo protegido).

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/DIST-01-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.

Fontes conferidas em 18/12/2026: preço e limites do R2 (developers.cloudflare.com/r2/pricing e /r2/platform/limits), `_redirects` com destino externo no Cloudflare Pages (developers.cloudflare.com/pages/platform/redirects).
