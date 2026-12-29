# Casillas Code: guia do Claude Code

Curto de propósito: é lido em toda sessão. Detalhe técnico fica em `docs/`, lido só quando a ficha mandar.

## Produto
Editor, simulador e CAM CNC (Fanuc e Siemens, fresa e torno). Nome interno `CncStudio`. Dono: Igor.
Respostas em português, curtas. Repositório público: nada de preço, estratégia ou margem.
Produtos: um arquivo por produto em `docs/produtos/`; ler só o da tarefa. Ler primeiro `docs/PLANO-MESTRE.md`; como o programa é feito, `docs/ARQUITETURA.md`.

## Código
| Pasta | O que é |
|---|---|
| `src/CncStudio.Core` | Lógica e geometria. Sem NuGet, warning = erro. Tudo com teste. |
| `src/CncStudio.App` | Desktop Avalonia (principal). |
| `src/CncStudio.Web` | WebAssembly (fora da .sln). |
| `src/CncStudio.Step` | STEP com OpenCASCADE (só desktop). |
| `tests/CncStudio.Core.Tests` | xUnit do Core. Teste mestre: `CamJobGoldenTests` (8 G-codes). |
| `tests/CncStudio.Step.Tests` | Fora da .sln e do CI: rodar à mão quando mexer em `src/CncStudio.Step`. |

## Comandos
`dotnet build -c Release` · `/testar rapido` · `/testar completo` (só quando pedido) · `/fechar`

## Missão
- Uma missão por sessão, dada por uma ficha (formato `docs/tarefas/_MODELO.md`). Ler só o que a ficha cita.
- Ramo novo a partir de `origin/dev`, sempre em `C:\Projetos\_worktrees\<ID>` (`git worktree add ..\_worktrees\<ID> -b ajuste-<ID> origin/dev`). Nenhuma pasta de missão fora de `_worktrees`. Código: `ajuste-<ID>`. Só documento: `doc-<ID>`. Conferir o commit da ficha; se diferir, parar e avisar.
- Remover a pasta da missão (`git worktree remove`) só com ordem do Igor, depois do merge.
- **P:** executar direto. **M e G:** Plan Mode, mostrar o plano e parar até o OK do Igor.
- Ficha aprovada autoriza: editar dentro do escopo, testar, commit e push **só no ramo da tarefa**, PR em rascunho para o `dev`.
- Testes: `/testar rapido` durante a missão. A suíte completa roda na Prévia (só ramos `ajuste-*`, `fase-*`, `ext-*` e o `dev`; em ramo `claude/*` não há Prévia: rodar a suíte do Core uma vez antes do PR). `/testar completo` só em tarefa G, CI vermelho ou quando a ficha ou o Igor pedir.
- Teste existente e os 8 G-codes de referência só mudam se a ficha autorizar expressamente; o relatório diz por quê.
- Entrega: relatório em `docs/tarefas/<ID>-volta.md` (formato do modelo do PR) e `gh pr create --draft --base dev --body-file` desse arquivo.
- PR que muda um produto atualiza no mesmo PR o `docs/PLANO-MESTRE.md` e a situação dos defeitos (`docs/auditoria-engenharia-casillas/CAM/11-diagnostico-tecnico.md`), mesmo que a ficha não peça.

## Como trabalhar (regras de fluxo; toda ficha repete estas linhas na seção "Como trabalhar")
- Durante a fatia: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia: a suíte do Core **uma vez** e o teste mestre (`CamJobGoldenTests`, 8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Não reduzir teste por economia: G-code novo e formato de arquivo sempre têm teste. Fatia só de tela: poucos testes, só do que mudou.
- Teste existente só muda se a ficha listar qual e por quê; a Volta lista cada um e quem autorizou. Sem autorização escrita, parar e perguntar.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez. Fatia G vai em PR próprio.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho com o que está pronto e dizer na Volta onde parou.
- O `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem workflow à mão.
- Peças de teste: F1 (fresa) e T1 (torno) rodam no fim de cada tarefa da área, pelo roteiro em `docs/testes/`. Achado vira ficha própria; o teste da peça não conserta `src/`.
- Teste no Linux (App sem tela, fotos 1280×720); a Volta diz o que não deu para testar (3D, STEP, .exe do Windows).
- Mudança de tela começa por uma imagem de referência aprovada pelo Igor.
- Volta em `docs/tarefas/<ID>-volta.md`: o que mudou por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.

## Nunca (só o Igor, com ordem específica)
Merge, push em `main`/`dev`, force push, apagar ramo ou arquivo, tag, publicar web ou instalador, rodar workflow à mão, Supabase, conta, licença, termos, página de vendas, NuGet no Core.
Arquivos protegidos (a guarda bloqueia; pedir liberação em `.claude/liberados.local`): `account.js`, `manifest.webmanifest`, `service-worker.js`, `.github/workflows/`, `supabase/`, `PlatformModules.cs`, `.claude/`.
Nunca `git remote update --prune` no espelho de backup nem `git worktree prune`.

## Regras de produto
Nada suposto (campo vazio fica ausente, sem padrão escondido). Enquanto não há usuários, o formato do `.casillas-job` pode mudar sem manter trabalho antigo igual (Igor, 28/11 e 10/12). Tela mínima 1280×720. Simulação é verificação, nunca garantia. Interface em pt-BR; comentários em português; nomes no código em inglês; commits em português (`feat:`, `fix:`, `test:`, `docs:`).
