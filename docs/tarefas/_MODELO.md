# Ficha <ID>: <título>
Tamanho: P | M | G · Modelo: Sonnet | Opus no plano + Sonnet na execução
Base: origin/dev em <commit> · Ramo: ajuste-<ID> (código) | doc-<ID> (só documento) · Pasta: C:\Projetos\_worktrees\<ID>
Objetivo: <1 frase>
Ler: @<arquivo> (até 3)
Pode mexer: @<caminhos>
Não pode mexer: <além do CLAUDE.md>
Testes autorizados a mudar: <nenhum | quais e por quê>
Pronto quando (o Igor no .exe):
1.
2.
3.
Decisões já tomadas: <só as que o Code precisa; senão "nenhuma">

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/<ID>-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.

<!-- Classificação
P: 1 área, poucos arquivos, até ~300 linhas, reversível. Sonnet, sem Plan Mode.
M: 1 módulo, várias telas, até ~800 linhas. Sonnet com Plan Mode. Plano sem código também é M.
G: vários módulos, Core usado por Code e CAM, ou mais de ~800 linhas. Opus no plano, Sonnet na execução.
Sobem para G, qualquer que seja o tamanho:
- saída ou comportamento de G-code (pós, ciclos, simulação do que a máquina faz);
- dados: formato de arquivo (.casillas-job, .casillas-cam, banco de ferramentas), migração, config do usuário;
- segurança e licença: conta, licença, Supabase, termos, vendas, arquivos protegidos. Nesses, parar e pedir a liberação ao Igor antes.
Na dúvida, sobe um nível. -->
