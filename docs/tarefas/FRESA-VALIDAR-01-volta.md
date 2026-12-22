## FRESA-VALIDAR-01: relatório

**Feito:**
- S1: as conferências no Core (`CamJobValidation`), com o mesmo tipo de linha do torno. O que não dá para conferir aparece com "!", nunca com ✓.
- S2: G00 no material pela simulação do programa gerado. Sem bruto no programa ou com a peça girada, a linha diz "não conferido".
- S3: botão Validar no grupo Conferir e painel à direita, com "Ir ao campo". A linha do painel passou a ser a mesma na fresa e no torno.
- Correção da F1: a broca de centro F5 ganhou comprimento de corte 12 mm (2×D). Sem ele, desde o PR 340 a F1 não gerava o programa na tela.

**Testes:**
- Aprovados: suíte completa do Core já com o dev atual (PR 341), 2.940 e 2 ignorados; build do App.
- Teste mestre (8 G-codes): verde, arquivos intactos.
- Não executados: testes de STEP; build da web (fica com a Prévia).
- Testes alterados, autorizado pelo Igor em 22/12: `F1Part.cs` e `F1.casillas-ferramentas` (F5 com corte 12); em `F1.nc`, `F1-lateral.nc` e `F1-unico.nc` muda só a linha da F5. Novos: `CamJobValidationTests`.

**Limitações e pendências:**
- Porta-ferramenta não é conferido (ficha CAM-SUPORTE-01).
- Cursos da máquina não são conferidos; a rotação só com perfil que informe o limite.
- A linha peça × bruto depende do comparativo da tela; desligado, fica "não conferido".
- Quem já importou o banco da F1 precisa preencher o corte da F5 (ou importar de novo).
- Não testado no .exe do Windows nem a vista 3D (fotos no Linux, sem tela, 1280×720).

**Como validar:**
1. Abrir a F1 com o banco da F1 e clicar em Validar: só dois avisos (rotação sem perfil de máquina e porta-ferramenta).
2. Apagar a rotação de uma operação: aparece "!" e "Ir ao campo" leva até ela.
3. Trocar o T de uma ferramenta: o Validar continua reconhecendo pelo F.
