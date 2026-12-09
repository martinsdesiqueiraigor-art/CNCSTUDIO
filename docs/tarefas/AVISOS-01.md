# Ficha AVISOS-01: avisos falsos na F1 e alerta de G00 da T1 igual no .exe e na web
Tamanho: G (Core usado pelo Code e pelo CAM; avisos e simulação) · Modelo: Opus
Base: origin/dev em d9f8d92 · Ramo: claude/project-thread-creujm (nuvem)
Objetivo: a F1 não abre com avisos falsos, e o .exe e a web mostram os mesmos "G00 no material" para o mesmo programa e setup.
Pode mexer: src/CncStudio.Core (Execution/MachineExecutor.cs, Parsing, ProgramAnalyzer.cs, Setup/SetupBinding.cs), src/CncStudio.Web (MainView*, wwwroot), src/CncStudio.App (só a contagem de avisos), testes novos.
Não pode mexer: os 8 G-codes de referência; formato de arquivo.
Testes autorizados a mudar: só os que contam avisos de programas com G28/G30 (a Volta lista cada um), se o Igor aprovar a fatia S1.

## Diagnóstico (feito na nuvem em 09/12, Core de origin/dev d9f8d92)
F1.nc, 13 avisos (iguais no .exe e na web, vêm do Core):
- 9 × "G28 (retorno à referência) não é desenhado" (linhas 15, 501, 832, 1482, 5529, 6285, 6303, 6318, 6330): é o `G91 G28 Z0` de cada troca de ferramenta. Não é problema, só informação.
- 4 × "G00 com a ferramenta abaixo de Z0" (linhas 92, 106, 120, 134): `G0 Z-8.` e `X-3.` em Y56, fora do bruto (Y vai de -47 a 47; a fresa D16 fica a 1 mm da borda). A regra só olha o Z, não o bruto. Falso.
- A simulação de material da F1 não acha nenhum G00 no material.

T1.nc, "2 G00 no material" no .exe e "sem problemas" na web:
- "sem problemas" da web é a contagem de avisos do texto; a web não tem o botão "G00 no material" (o .exe calcula pela simulação de material). São duas medidas diferentes.
- Com as ferramentas do banco T1 no setup, a simulação acha G00 no material na linha 162 (`G00 X27. Z2.`, T8 "Bedame de face 3"): o T8 está cadastrado como bedame externo (lâmina radial, 3 mm para -Z), e com ele a descida a Z2 encosta na face entre Z0 e Z-1. Com esse tipo de ferramenta o alerta é verdadeiro. Na nuvem achei 1, não 2 (o segundo depende do setup salvo no .exe do Igor).
- Na web o setup do programa só traz as pastilhas de desbaste externo do cabeçalho; bedame, rosca e broca ficam como ponta comum, por isso nem a simulação da web acharia.

## Plano (fatias)
S1 (Core, .exe e web): G28/G30 viram "informação" (novo nível Info), não contam como aviso. Aparecem na lista como Info.
S2 (Core, .exe e web): "G00 abaixo de Z0" só quando o caminho do G00 (com o raio da ferramenta) passa sobre o bruto conhecido (setup ou comentário BRUTO). Sem bruto conhecido, fica como hoje.
S3 (web): botão "⚠ N G00 no material" na web, igual ao .exe, com a lista de linhas (mesma simulação do Core que a web já roda no 3D).
S4 (Core, .exe e web): o setup da simulação também pega do cabeçalho bedame (largura L), rosca e broca (D) que o setup não tem, para a web e o .exe simularem igual a mesma T1.
Achado separado (ficha própria, não nesta): o CAM gera "canal de face" com bedame externo; com lâmina radial isso bate na face. Precisa de tipo "bedame de face" ou aviso no CAM.

Pronto quando (o Igor na prévia e no .exe):
1. F1 abre sem avisos (web e .exe); os G28 aparecem como informação.
2. T1 mostra o mesmo número de "G00 no material" na web e no .exe.
3. Os 8 G-codes de referência não mudam.

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/<ID>-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
