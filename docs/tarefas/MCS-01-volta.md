# Volta MCS-01 (S1 e S2): Code lê programa do MCS série 500 (torno)

Igor escolheu (10/12, cartão da ficha): só S1 e S2 agora; ciclos (S3, S4) depois de ele ver o resultado.

## O que mudou
**S1 dialeto MCS**
- `Dialect.Mcs` e `DialectDetector.Detect(nome, texto)`: programa com 2 ou mais blocos nativos (CYC CALL, POS, POL, LBS SET) abre como MCS; `.mpf/.spf` continuam Siemens.
- `McsTranslator` (Core): traduz o MCS para ISO de torno **linha por linha** e o mesmo interpretador do Fanuc desenha. Avisos, passo a passo e "ir à linha" apontam para a linha escrita pelo usuário. Colunas dos avisos do MCS marcam a linha toda.
- ISO misturado: `:G54`, `:G42/:G40`, `:T1 D1` (vira T0101), `:F0.2` sozinho (próximos POS em avanço), G71 = mm, G95/G94 = por rotação/minuto, G90/G91 = absoluto/incremental. G20 do MCS: só informa "X em diâmetro".
- `CYC CALL 0` (início), `CYC CALL 2` (M, S, T, D), `%0.103`, número de bloco `:0009.`.
- Códigos M da apostila: M13/M14/M15, M58 (Vcc → G96), M59 (rpm → G97, ou limite G50 com Vcc ativa), M90/M91/M92 (comp. de raio); placa, contraponto, gamas e M97 não mexem no desenho.
- Opção "MCS" no seletor "Controle" do Code desktop e web; a web lembra a escolha.

**S2 movimentos e perfil**
- `POS` / `POS L` com XA/ZA (absoluto), XI/ZI (incremental), X/Z sem letra seguem G90/G91; aceita "X A 15.000" e "Z A - 13.000". F0 = rápido, F > 0 = avanço.
- `POL` (centro) + `POS CH` / `POS C H` (horário, G02) e `POS CAH` / `POS C AH` (anti-horário, G03), com o centro exato (I/K).
- `RND` / `RND R` e `CHF`: raio e chanfro no canto entre o movimento anterior e o próximo.
- `LBS SET n` / `LBS ST n` depois do fim do programa = sub-rotina; `LBR CALL n` / `LBC CL n` chama.
- Parâmetros dos ciclos 3, 22, 23, 24, 33, 34 já são lidos e guardados (`McsCycle`) para a S3/S4; hoje o ciclo avisa "ainda não é simulado".

## Conferido
- 11 testes novos em `Mcs01Tests` com o programa real da foto do Igor (transcrito como está): detecção, uma linha por linha, torno, só os 5 avisos esperados (3 ciclos + `FO` + `ZA` sem valor), faceamento, perfil com arco R8 pelo POL via LBR CALL, arco anti-horário e incremental, formato do artigo COBEF 2013, RND/CHF, avisos de bloco desconhecido/REP/arco sem sentido, parâmetros do CYC CALL 22 e 24.
- Suíte do Core: 2592 passaram, 2 pulados (inclui `CamJobGoldenTests`, 8 G-codes sem mudança).
- Solução e `CncStudio.Web` compilam sem aviso.
- Fotos 1280×720 do desktop sem tela (Controle = MCS detectado, 0 erros): programa real e perfil chamado com LBR CALL.

## Não deu para conferir
- .exe no Windows e a web publicada (dev preview depois do merge).
- Comportamento real da máquina em pontos sem fonte: REP do LBR CALL (desenha 1 vez e avisa), LBS SET no meio do programa (desenha no lugar, avisa), CYC CALL 1/4 (avisam), comentário no MCS (bloco desconhecido avisa).
- Depois de um ciclo, o programa real volta a Ø150 Z150 sem F0: o Code desenha em avanço (modal), como está escrito.

## Testes alterados
Nenhum teste existente mudou.

## Decisões pendentes
- S3 (CYC CALL 24/34/23/1/4 + LBR REP) e S4 (CYC CALL 33/3/22): esperam o OK do Igor depois de ver esta parte.
