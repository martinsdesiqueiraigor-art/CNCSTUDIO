# TORNO-PERFIL-01: Volta (contorno de fora, furo e face; modo, trechos e limites por operação)

Ficha G e plano aprovados pelo Igor em 29/11 (às 17:29 e às 17:39). Base: `dev` em `ea7f642`. Ramo `ajuste-TORNO-PERFIL-01`, com quatro commits, um por fatia:
- F1: contornos e DXF;
- F2: região da operação;
- F3: tela;
- F4: T1, roteiro e esta Volta.

Referências: Fusion Turning Profile (confinement e modos OD/ID) e Mastercam (chain do trecho inicial ao final). Telas `Torno-Operacao` e `Torno-Trabalho` do quadro.

## O que mudou
- **Contornos no trabalho** (`LatheContours`, `LatheJob.Bore` e `LatheJob.FaceProfile`):
  - O contorno de fora continua sendo o `Profile`.
  - O furo vai da face rumo ao fundo.
  - A face vai do contorno de fora para o furo. Ela só é desenhada; o Faceamento não a usa.
  - Nomes automáticos dos trechos: "Chanfro 1 × 45°", "Cilindro Ø30", "Raio R2", "Ombro Ø34 → Ø40", "Cone Ø40 → Ø46" e "Face Ø28 → Ø27".
- **DXF:**
  - As camadas `FORA`, `EXTERNO` e `PERFIL`, `FURO` e `INTERNO`, e `FACE` têm prioridade, sem diferença de maiúsculas.
  - Sem essas camadas, vale a cadeia mais longa: se for uma meia seção, ela é dividida na face da frente; senão, a cadeia inteira vira o contorno de fora (como antes).
  - Camada desconhecida gera o aviso "Camada X ignorada."
  - "Y em diâmetro" vale para os 3 contornos.
  - Novo `DxfImporter.OpenChainsByLayer`; o `Parse` de antes não mudou.
- **Pontos na Preparação:** a escolha entre "Contorno de fora" e "Furo".
- **Região da operação de torneamento** (`TurningParams.Region`, `LatheRegion`):
  - Trechos `from`/`to` (de 1 em diante) e limites `zFront`/`zBack`, todos opcionais.
  - O contorno vem do modo: externo usa o contorno de fora; interno usa o furo.
  - Um limite no meio de um trecho divide o trecho no Z exato, também no arco e no cone.
  - **Erros com motivo** (a operação não gera):
    - trechos não seguidos;
    - nenhum trecho dentro dos limites;
    - Z da frente menor que o Z de trás;
    - modo interno com região e sem furo;
    - trechos que não existem no contorno;
    - "A entrada pela frente corta a peça: inclua os trechos anteriores."
- **Compensação do raio sobre o pedaço** (sobrecarga de `LatheNoseCompensation.Apply`):
  - O cálculo usa os trechos vizinhos e depois os tira. Assim, no canto côncavo da borda o percurso para no encontro, sem cortar a mais (o teste mede: o centro da ponta fica sempre a pelo menos R da peça inteira).
  - Só se prolonga por R a ponta do pedaço que é também ponta do contorno.
- **Arquivo:**
  - Chaves `bore` e `faceProfile` no trabalho, e `region` no `turning`, só quando existem.
  - Arquivo antigo: perfil completo, programa igual. O teste mestre e os exemplos não mudaram.
  - Operação interna antiga, sem `bore` e sem região: usa o perfil único, como antes.
- **Tela (F3):**
  - **Árvore:**
    - "Peça" com os filhos "Contorno de fora (7 trechos)", "Furo (5 trechos)" e "Face", cada um com o quadradinho da cor do desenho;
    - as operações com o quadradinho da cor do tipo.
    - A etiqueta do T à direita **não** entrou: o T já está no título ("2 · DESBASTE EXTERNO — T1 …"), e a linha de baixo é a do tempo estimado.
  - **Abas da operação:** Ferramenta (com a seção Corte), Geometria (só no torneamento), Alturas (a antiga Segurança) e Passes (a antiga Estratégia, com a compensação no alto).
  - **Aba Geometria:**
    - Modo (Externo, Interno, e Face apagado com a dica "use a operação Faceamento");
    - Região (Perfil completo ou Selecionar trechos);
    - a lista dos trechos com caixa, nome e faixa de Z;
    - os limites "Z da frente" e "Z de trás": vazio = sem limite; texto = campo pendente;
    - a seção "Área de corte" com o texto.
    - Trechos salteados ou nenhum marcado deixam a operação Incompleta ("Falta Trechos seguidos"), com o motivo na aba.
  - **Desenho** (`LatheProfileView`, no lugar do `CamPreview` do torno):
    - o contorno de fora em azul, o furo em verde, a face em lilás, a peça cheia em cinza e a barra tracejada;
    - os percursos das outras operações apagados e o da operação escolhida em destaque;
    - os trechos escolhidos em laranja grosso, com "início" e "fim", os limites de Z tracejados e a área de corte em laranja claro;
    - clique num trecho marca ou desmarca;
    - a caixa "Encadear" (Externo, Interno, Face, Limpar, "n de m trechos").
  - **Linha Info**, por exemplo: "desbaste dos trechos 2 a 5 (Z−1 a Z−30), compensação no computador R0,8 (ponta teórica)".
  - Fotos sem tela em 1280×720: Geometria do desbaste com os trechos 2 a 5 e Z de trás −30, Geometria do interno, Passes do acabamento e trechos salteados. Tudo cabe sem rolar a tela; o painel da direita rola como antes.

## T1
- `T1.dxf`: camadas `FORA` (as 7 entidades de antes), `FURO` (chanfro 0,5, Ø18 × 15, ombro, Ø12 e ponta 118°) e `FACE` (Ø28 → Ø19, com o canal de face).
- Lidos do DXF: contorno de fora com 7 trechos, furo com 5 e face com 5.
- `T1.casillas-job`: operação 8 nova, "INTERNO D18":
  - T7, barra interna R0,4, Vc 200;
  - desbaste e acabamento com o pré-furo Ø12, ap 1, avanços 0,15 e 0,08;
  - compensação no computador;
  - trechos 1 a 3 do furo.
  - Agora são 10 operações.
  - **Mudança em relação à ficha:** trechos 1 a 3, e não o furo completo. O furo inteiro desce até a ponta da broca (Ø0) e o pré-furo Ø12 não caberia. Estava no plano aprovado.
- `T1.nc`: 182 → 202 linhas. Só entrou o cabeçalho da T7 e o bloco do interno; o resto ficou igual:

```
(INTERNO D18)
T0707 (Barra interna R0.4)
G96 S200 M3
G00 X8. Z2.
G71 U1. R0.5
G71 P300 Q306 U-0.4 W0.1 F0.15
N300 G00 X19.8
N301 G01 Z0.166 F0.08
N302 G01 X18.234 Z-0.617
N303 G02 X18. Z-0.9 I0.283 K-0.283
N304 G01 X18. Z-15.
N305 G01 X12.8 Z-15.
N306 G01 X8.
G70 P300 Q306
```

- `N305` para em X12,8 (ponta teórica). O centro da ponta fica em Ø12 e a pastilha R0,4 encosta no ombro até Ø12: o ombro sai inteiro.
- No Code, o interno em Z−8 tem Ø18 e o furo em Z−20 tem Ø12.

## Testes
- **Novos:** `TornoPerfil01Tests`, 23 testes:
  - DXF por camada, de meia seção, o de antes e o da T1;
  - Y em diâmetro;
  - nomes dos trechos;
  - arquivo (ida e volta, chaves ausentes);
  - perfil completo igual;
  - trechos 2 a 5 e Z de trás −30;
  - limite no meio do cone e do arco;
  - canto côncavo com TNR sem corte a mais;
  - entrada pela frente;
  - trechos inexistentes, limites trocados, nenhum trecho e salteados;
  - interno com e sem furo;
  - limite com texto pendente;
  - linha Info.
- **Alterados:**
  - pela ficha: `T1.dxf`, `T1.casillas-job` e `T1.nc` (regravados com `T1_REGRAVAR=1`); `T1CodeTests` (agora confere Ø18 em Z−8 e Ø12 em Z−20, no lugar de Ø12 em Z−15, que é o ombro do interno).
  - **Autorizados pelo Igor na execução** (não estavam na ficha):
    - `T1Tests.Dxf_e_stl_da_peca`: lê o `T1.dxf` pela leitura nova e confere os 3 contornos. A leitura antiga emendava fora, face e furo numa cadeia de 17 trechos.
    - `TornoTnr01Tests.No_computador_o_ciclo_leva_o_perfil_deslocado_da_ponta_teorica`: troca a compensação só do desbaste e do acabamento externos (o INTERNO D18 ficaria diferente também). O ajudante `T1With` ganhou o parâmetro opcional `externalOnly`; os outros testes o usam como antes.
  - `LatheT1PrepTests`: não precisou mudar.
- **Resultado:** suíte do Core com 2400 verdes e 2 em Skip. Teste mestre (8 G-codes) igual.

## Teste no Linux (Igor, 29/11, 19:15: o Claude testa no Linux, sem o .exe)
O App sem tela (Avalonia headless, janela de 1280×720) abriu o `T1.casillas-job` do ramo e fez a parte G do roteiro. As ações foram feitas pelos mesmos métodos da tela. Os 11 pontos passaram:
1. **G1:** os três contornos (fora com 7 trechos, furo com 5, face com 5), as 10 operações e a árvore com "Contorno de fora (7 trechos)", "Furo (5 trechos)" e "Face".
2. **G2:**
   - trechos 2 a 5: o desbaste, que ia até Z−71,6, para em Z−45,68 (ponta teórica com R0,8);
   - linha Info: "desbaste dos trechos 2 a 5 (Z−1 a Z−45), compensação no computador R0,8 (ponta teórica)";
   - com Z de trás −30, o desbaste para em Z−30,8.
3. **G3:** o INTERNO D18 sai com `T0707`, `U-0.4`, `X19.8` e `X12.8 Z-15.`.
4. **G4:**
   - trechos 1 e 3: a operação fica Incompleta, e o arquivo salva e abre de novo, com "Trechos seguidos";
   - marcando o 2 também, ela volta a gerar.
5. **G5:** o `torno-eixo` (trabalho antigo) gera igual ao `torno-eixo.nc` de referência.

Fotos: árvore, trechos com Z−30 e interno.

**Não testado no Linux:** o 3D do CAM e do Code, e o .exe do Windows. A compilação do Windows roda no check `windows` do PR.

## Pendências e observações
- O desenho não tem zoom (como o `CamPreview` de antes).
- O clique no trecho funciona no contorno de fora e no furo; a face não é clicável (Face fica para o Faceamento).
- A ligação do Faceamento ao contorno Face, os limites de Ø e a direção de corte ficam para depois, como diz a ficha.
- Fica para a PERFIL-02: Setup com castanha, Validar, cotas, tabela da Sequência, Vínculos, maciço/tubo e estado com motivo.
