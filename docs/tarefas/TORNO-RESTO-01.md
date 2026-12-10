# Ficha TORNO-RESTO-01: desbaste com resto e avisos de alcance e de rosca sem alívio
Tamanho: G (formato do `.casillas-job` e G-code do torno) · Modelo: Opus
Base: origin/dev em a8e1f36 · Ramo: claude/project-thread-q12snp · PR rascunho para o `dev`
Objetivo: no CAM do torno, a operação de torneamento sabe até onde a pastilha desce num rebaixo; o que ela não alcança vira "resto",
aparece no Perfil e é cortado por uma operação "Só o resto" com outra pastilha. O Validar avisa rosca sem alívio e barra interna longa.
Ler: `src/CncStudio.Core/Cam/Lathe.cs`, `src/CncStudio.Core/Cam/LatheJobValidation.cs`, `src/CncStudio.Core/Scene/InsertIso.cs`
Pode mexer: `src/CncStudio.Core/Cam` (novo `LatheReach.cs`), `src/CncStudio.Core/Cam/LatheJob*.cs`, `src/CncStudio.App/Modules/LatheJobView*`,
`src/CncStudio.App/Modules/LatheProfileView.cs`, `tests/CncStudio.Core.Tests`, `docs/testes/T1-roteiro.md`
Não pode mexer: pós e ciclos do torno (G71/G70/CYCLE95 continuam iguais), os 8 G-codes de referência, `T1.nc`, `T1.casillas-job`, web
Testes autorizados a mudar: nenhum

## Como li o "RESTO-01"
Não havia ficha. A definição está em `docs/transicao/estudo-TORNO-CAM.md` (etapa 7: "desbaste com resto; avisos de rosca sem alívio e de
alcance") e em `referencias-interface-TORNO.md` ("área de corte pelo resto"). A ficha TORNO-PERFIL-02 mandou a aba Vínculos para cá;
proponho que ela vire ficha própria (é outro assunto: entradas e saídas), ver "Fica de fora".

## Como funciona (técnico)
- **Alcance da pastilha.** Ângulo máximo de descida num rebaixo = 180° − κ (suporte) − ε (ponta da pastilha) − 2° de folga.
  κ vem do ângulo de posição do cadastro ou do código do suporte; ε do código ISO. Ex.: DCMT + SDJCR = 30°; VCMT + SVJCR = 50°;
  CCMT + SCLCR = 3°. Sem código da pastilha ou do suporte: "alcance não conferido" (nada suposto).
- **Envelope.** Do lado da frente para a placa, o caminho não desce mais íngreme que esse ângulo. Onde o perfil desce mais, o envelope
  segue em reta até encontrar o perfil de novo. Área entre o envelope e o perfil = resto.
- **Rebaixo (campo novo da operação):** "Mergulhar até o fundo" (como hoje) ou "Parar onde a pastilha não alcança" (o ciclo usa o
  envelope). Arquivo sem o campo = "Mergulhar": programa igual ao de hoje.
- **Só o resto (campo novo):** a operação calcula o resto deixado pelas operações anteriores do mesmo lado (externo/interno) e corta só
  essa faixa de Z, com o mesmo G71/CYCLE95, entrando a partir do ponto mais alto do envelope. Pode passar no ar acima da reta do envelope
  (pouco, dentro do rebaixo). Sem resto para cortar = erro na operação ("As operações anteriores já alcançam todo o perfil").

## Fatias
- **S1 Core: alcance e envelope.** `LatheReach.MaxAngle(tool)`, `LatheReach.Envelope(perfil, ângulo, interno)` e `LatheReach.Rest(...)`
  (faixas de Z e área em mm²). Testes com perfis feitos no teste (rebaixo de 45°, de 60°, parede a 90°, interno, sem rebaixo).
- **S2 Core: operação e arquivo.** `TurningParams.Undercut` ("mergulhar" | "alcance") e `TurningParams.RestOnly`. Builder: operação em
  "alcance" usa o envelope; "só o resto" acha o resto das anteriores. Avisos do gerador: rebaixo mais íngreme que a pastilha em
  "Mergulhar" ("a aresta de trás corta a peça entre Z… e Z…"). Testes: ida e volta do arquivo; arquivo sem os campos gera igual;
  teste mestre (8 G-codes) e `T1.nc` iguais.
- **S3 Core: Validar.** Linhas novas: "Alcance da pastilha" por operação de torneamento (✓ / ! com Z e área do resto / "não conferido");
  "Rosca com alívio" (o fim do passe, com o recuo, cai num canal do perfil ou num canal ligado antes; senão aviso com o Z e o Ø do
  ressalto); "Balanço da barra interna" (fundo do furo ÷ Ø da barra pelo código; barra de aço acima de 4×Ø = aviso; outro material =
  "não conferido"). T1 continua sem aviso novo (a rosca tem o CANAL ALIVIO; a barra S08H vai a 30 mm = 3,75×Ø).
- **S4 Tela.** Aba Geometria da operação de torneamento: seção "Rebaixo e resto" com o campo Rebaixo, a caixa "Só o resto das operações
  anteriores" e uma linha "Alcance desta pastilha: 30° (DCMT 55°, suporte 93°)". Aba Perfil: resto hachurado em laranja e a reta do
  envelope tracejada, para a operação escolhida. Começa pela imagem de referência (`/mnt/project-files/torno-resto-01/`) aprovada pelo
  Igor. Fotos no Linux sem tela (1280×720).
- **S5 Volta.** T1 roda igual (`T1.nc` sem mudança, Validar sem aviso novo); roteiro da T1 ganha a conferência da parte K (Validar com as
  linhas novas); Volta.

## Pronto quando (o Igor no .exe, quando voltar ao PC)
1. Um eixo com rebaixo de 60° e desbaste DCMT em "Parar onde a pastilha não alcança": o Perfil mostra o resto em laranja; o código
   não desce além de 30°; o Code não acusa aresta de trás.
2. Uma segunda operação VCMT com "Só o resto" corta só a faixa do rebaixo; a simulação deixa o perfil pronto.
3. Validar mostra "Alcance da pastilha", "Rosca com alívio" e "Balanço da barra interna". A T1 continua sem aviso novo e gera o mesmo
   `T1.nc`.
4. Trabalho antigo (sem os campos novos) abre e gera o mesmo programa.

## Decisões para o Igor
- Operação nova de torneamento nasce com Rebaixo = "Parar onde a pastilha não alcança" (proposta: sim, é o lado seguro; os arquivos
  antigos ficam em "Mergulhar").
- Regra da barra interna: aço até 4×Ø (catálogos Sandvik/Iscar); metal duro e barra antivibração ficam "não conferido" por ora.
- Peça de teste com rebaixo: proposta é só teste automático com perfil montado no código (sem arquivo novo em `tests/pecas-teste`).

## O que não dá para conferir na nuvem
O `.exe` do Windows e o 3D. A web não muda (o CAM é só do desktop): nada para conferir na prévia.

## Fica de fora
Aba Vínculos (entradas e saídas; proponho ficha TORNO-VINCULOS-01), resto do raio da ponta nos cantos, resto cortado por mergulhos
próprios sem passar no ar, resto de canal e de face, web.

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/<ID>-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
