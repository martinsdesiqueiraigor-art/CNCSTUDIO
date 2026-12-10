## TORNO-RESTO-01: relatório
**Feito:**
- S1: `LatheReach` calcula o alcance da pastilha num rebaixo: 180° − κ − ε − 2° (κ do ângulo de posição do cadastro ou do código do suporte; ε do código ISO). DCMT + SDJCR = 30°, VCMT + SVJCR = 50°, CCMT + SCLCR = 3°. Sem um dos códigos, ou pastilha redonda: "não conferido". O envelope segue o perfil e, onde ele desce mais íngreme que o alcance, vai em reta até encontrar o perfil de novo. Os trechos fora do resto ficam iguais (arcos inclusive). A área entre os dois é o resto (faixa de Z e mm²). No interno, "descer" é o raio crescer.
- S2: `TurningParams.Undercut` ("mergulhar", como antes, ou "alcance") e `RestOnly`. Em "alcance", o ciclo usa o envelope. Trechos por número viram limites de Z, porque o envelope muda a contagem dos trechos. A "Só o resto" (`LatheRest`) pega as operações de torneamento ligadas antes, do mesmo lado. Basta uma delas mergulhar para não sobrar resto, e aí dá erro. Senão, corta só a faixa de Z do resto com o mesmo G71/CYCLE95, entrando pelo ponto mais alto da faixa. Avisos do gerador: "Fica resto em …" e "Rebaixo mais íngreme que a pastilha alcança … a aresta de trás corta a peça". O arquivo grava `"undercut": "alcance"` e `"restOnly": true` só quando valem. Operação nova da tela nasce em "alcance" (decisão do Igor, 10/12).
- S3: no Validar entram três linhas (`LatheJobValidation.Reach.cs`). Alcance: por operação, ✓ quando uma "Só o resto" depois corta o resto, ! quando não, ! ao mergulhar e "não conferido" sem os códigos. Rosca sem alívio: o fim do passe (fim − recuo − meio passo) não pode achar material acima da crista. O material é o perfil, rebaixado pelos canais ligados antes. Balanço da barra interna: fundo do corte ÷ Ø da barra pelo código. Aço (S, A) até 4×Ø; outra letra fica "não conferido".
- S4 (imagem aprovada pelo Igor em 10/12): aba Geometria com a seção "Rebaixo e resto" (alcance, campo Rebaixo, caixa "Só o resto das operações anteriores", notas). No Perfil, o resto da operação escolhida aparece hachurado em laranja, com a reta do alcance tracejada e um item na legenda. Na "Só o resto" aparece a faixa que ela corta. A prévia do percurso da "Só o resto" sozinha usa a faixa calculada no trabalho inteiro. Saiu a nota antiga "Área de corte… Nesta versão: do bruto da operação".
- S5: roteiro da T1, parte K. Trabalho de exemplo `EIXO-REBAIXO.casillas-job` na pasta do projeto (`torno-resto-01/`), fora do repositório.

**Testes:**
- Aprovados: suíte do Core inteira em cada portão (S1: 2.566; S2: 2.575; S3 e S4: 2.581; 2 pulados de antes), com o teste mestre (8 G-codes) dentro.
- Novos (`TornoResto01Tests.cs`, 29 casos): ângulos por pastilha e suporte; sem código; rebaixo de 60° com 30°; parede a 90°; perfil que termina descendo; interno; arco convexo; T1 sem resto; operação em alcance segue o envelope; mergulhar gera como antes e avisa; "Só o resto" corta só a faixa; sem anterior e sem resto dão erro; o programa com resto simulado pela forma não tem aresta de trás, e mergulhando tem; arquivo ida e volta; arquivo sem os campos; operação nova; T1 gera o mesmo `T1.nc`; T1 com as três linhas ✓; resto cortado; resto sem operação; mergulhar e sem código; rosca sem alívio; barra de aço acima de 4×Ø.
- Nenhum teste existente mudou. `T1.nc`, `T1.casillas-job` e os 8 G-codes de referência não mudaram.

**Conferido na nuvem:** app sem tela a 1280×720 com o `EIXO-REBAIXO` (fotos em `/mnt/project-files/torno-resto-01/fotos/`): seção Rebaixo e resto nas operações 1 e 3, resto hachurado no Perfil e Validar com as linhas novas.

**Não deu para conferir:** o .exe do Windows (roteiro da T1, parte K) e o 3D. A web não muda (o CAM é só do desktop).

**Diferenças da ficha:**
- A faixa do resto ignora os trechos e limites das operações anteriores: o resto é calculado no contorno inteiro.
- Na "Só o resto", os trechos e limites da própria operação não valem (a tela avisa).
- A linha da barra interna na T1 dá 1,9×Ø: o corte interno vai até Z-15, e não até Z-30 como a ficha supôs.

**Decisões pendentes:** aba Vínculos como ficha própria (TORNO-VINCULOS-01); resto do raio da ponta nos cantos; resto cortado sem passar no ar.

**Como validar:** roteiro da T1, parte K.
