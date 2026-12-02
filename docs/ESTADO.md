# Estado atual

Atualizado em 02/12/2026 (`dev` em `c753ddb`, depois do #247 TORNO-PERFIL-01). Vale para o `dev`; a `main` está em `30fd860` (versão 1.2.0) e só recebe o `dev` por PR, com ordem do Igor. O merge na `main` publica a web na hora.
Histórico: `docs/historico/ESTADO-ate-2026-11-14.md` (o resumo anterior) e `docs/historico/ESTADO-ate-2026-11-02.md`. Ler só se a tarefa pedir.
Notas das versões: `docs/versoes/1.1.0.md` e `docs/versoes/1.2.0.md`.

## O que existe
- **Code (web e desktop):** editor, simulação 2D/3D, comparação, painel de controle, Macro e Otimizador (web e desktop), Academy só na web (conteúdo em rascunho). No desktop, faixa com abas, painel do comando sobre o gráfico e barra de simulação como na web.
- **Plataforma web:** tela inicial, conta única com teste de 30 dias e travas por módulo, domínio `casillas.com.br`. O merge na `main` publica a web na hora.
- **CAM desktop, interface:** faixa com abas (Preparação, Operações, Código NC) e seletor Início, Fresa, Torno, Ferramentas; menu "Operações"; árvore com estado e tempo, nó "Geometria" por operação da fresa; painel da operação em abas (fresa e torno); console de avisos (Erro, Aviso, Conferir, Info); cubo de vistas; biblioteca de ferramentas recolhível; linha do tempo; tema escuro.
- **CAM desktop, fresa:** Preparação (Máquina, Peça pronta em DXF ou STEP, Bruto por sobra, cilindro, tubo ou STEP, Programa nº, G5x, Zero de 9 pontos); banco de ferramentas ativo (sem armário); 4º eixo e 3+2 na mesa dupla; pacote `.casillas-cam` para o Code. Operações: Faceamento, Contorno, Bolsão (entradas e estratégias, ilhas), Furação, Texto, Chanfro (fresa em V).
- **STEP no CAM:** peça STEP no Trabalho; faces e arestas viram Faceamento, Contorno, Bolsão com ilhas e Furação; o Assist lê o STEP (contorno pela silhueta); bruto STEP do mesmo arquivo alinhado com a peça. Gerar com bruto STEP continua travado.
- **CAM desktop, torno:** Preparação (Máquina, Programa nº, G5x, refrigeração, bruto), operação nova vazia, faceamento, torneamento externo e interno, furação, rosca, canal radial, canal de face, sangramento, fixação (castanha dura e mole, contraponto, luneta), Z0 na face pronta ou oposta, pacote `.casillas-cam` do torno. Desde a 1.2.0 (só no `dev`): ferramenta de torno de verdade no banco (lado, referência, suporte, ângulo de posição, corretor; FERR-01); compensação do raio da ponta no computador, no comando (G41/G42 só no acabamento) ou nenhuma (TNR-01); contorno de fora, furo e face no Trabalho, lidos do DXF por camadas FORA, FURO e FACE ou por meia seção, e cada torneamento escolhe modo, trechos e limites de Z (PERFIL-01).
- **Assist (só desktop):** bibliotecas, orçamento, proposta, plano 2D.
- **STEP:** OpenCASCADE 7.9.3 (`CncStudio.Step`, só desktop).

## Arquivos
- `.casillas-job` da fresa: versões 1 a 10 no `dev` (a 1.2.0 chega à 7). Versão 4 com peça STEP ou lista de furos; 5 com campos vazios; 6 com geometria vinda do STEP; 7 só com Chanfro; 8 a 10 vieram depois de 20/11 (limite 3D, rampa do contorno, borda mista; detalhe nas Voltas em `docs/tarefas/`). Programa antigo recusa versão maior com aviso.
- `.casillas-job` do torno: versão 1; chaves novas só quando usadas (`compensation`, `bore`, `faceProfile`, `region`). Em desenvolvimento, sem usuários, não se mantém compatibilidade com arquivo antigo quando a tarefa muda o formato (decisão de 28/11).
- Teste mestre: `CamJobGoldenTests`, 8 programas de referência (ganharam só a linha `(BRUTO ...)` no DESK-01, autorizado).

## Limites que valem hoje
- Nada do CAM rodou em máquina real. G-code novo: Chanfro, canal de face, sangramento, Z da face oposta.
- O bruto atualizado a cada operação, o material restante e a comparação peça × bruto existem no `dev` (CAM-STOCK, CAM-RESTO-01, CAM-VOXEL-01), mas são indicativos: usam grade ou, com voxel, a vista de cima (paredes laterais ficam de fora). Não substituem a simulação de remoção do Code sobre o G-code pronto.
- Torno: o simulador do Code corta só pela ponta da ferramenta (largura do bedame e forma da pastilha não entram), rosca sem alívio não avisa e a compensação do raio da ponta nunca rodou em máquina. Entram nas próximas fichas (CODE-TORNO-01, TORNO-RESTO-01).
- Fixação, queda da peça e colisão não são verificadas; simular e rodar a primeira vez no ar.
- Contorno lido da malha do 3D é poligonal (arcos viram trechos retos). Chanfro com ponta plana sai menor que o digitado.
- O nível das mensagens do console é reconhecido por palavra-chave; mensagem nova de tela entra como Erro.
- Interface vista em tela virtual (1280 e 150%, fresa e torno) e no .exe só em parte; 125% e a biblioteca com T e Ø preenchidos não foram conferidos.
- STEP muito grande, IGES e peça real do Igor: não testados. `CncStudio.Step.Tests` fora da solução e do CI.
- O `.exe` e o instalador oficiais não estão publicados. Mínimo de tela: 1280×720.
- Siemens: o simulador trata G58/G59 como zeros 5 e 6 (`MachineExecutor.cs:630`).

## Fora desta versão
2ª fixação do torno; armário de ferramentas, D2, D3 e importar da web; operações novas de fresa (ranhura, macho, mandrilhar, contorno aberto, gravação, rosca fresada); Gerar com bruto STEP; FreeCAD (estudo parado).

## Próximo (trilha do torno, na ordem aprovada)
TORNO-PERFIL-02 (Setup com castanha e folga, Validar trabalho, cotas, tabela da Sequência, maciço ou tubo; plano pronto, aguarda o OK do Igor) → TORNO-3D-01 (peça STEP/STL de revolução) → CODE-TORNO-01 (simulador pela forma da pastilha) → TORNO-RESTO-01 (resto e avisos, aba Vínculos). Dados de corte por material (MAT-01) depois.

## Para vender o `.exe` (pendente)
Itens "a confirmar" do inventário de licenças (texto do aviso do OCCT, DLLs do OcctNet, textos de zlib, libpng, bzip2, brotli, FreeType, Visual C++, MicroCom, Tmds.DBus) e uma peça real em STEP testada.

## Ponteiros
- Fichas e relatórios: `docs/tarefas/` (modelo `docs/tarefas/_MODELO.md`; relatório de cada missão em `docs/tarefas/<ID>-volta.md`).
- Peças de teste e roteiros: `tests/pecas-teste/F1` (fresa) e `tests/pecas-teste/T1` (torno), com `docs/testes/F1-roteiro.md` e `docs/testes/T1-roteiro.md`; rodam no fim de cada tarefa da área.
- Planos do torno: o plano atual está nas fichas e Voltas `TORNO-FERR-01`, `TORNO-TNR-01` e `TORNO-PERFIL-01`; `docs/tarefas/TORNO-01-plano.md` é histórico. Relatórios da interface: `UI-PRO-P1a-volta.md`, `UI-PRO-P1b-volta.md`, `UI-PRO-P2-volta.md`, `UI-PRO-sprint-volta.md`, `FECHO-02-volta.md`.
- Testes: vale o resultado do CI.
