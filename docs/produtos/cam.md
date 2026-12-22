# CAM

**O que é:** do desenho ou modelo 3D ao programa Fanuc ou Siemens, para fresa e torno.
**Onde roda:** o CAM completo só no desktop. Na web existe apenas o CAM rápido (ver abaixo).
**Nada do CAM rodou em máquina real:** simule e rode a primeira vez no ar.

## Pronto: fresa
- **Entrada:** DXF, STEP e STL. As faces e arestas do STEP viram operações.
- **Operações 2D:** Faceamento, Contorno, Bolsão com ilhas, Desbaste adaptativo, Desbaste de resto, Chanfro, Furação e Furação reconhecida no STEP.
- **Volta na parede do adaptativo:** sai também quando o canto do bolsão tem o raio da fresa. Se a fresa não entra em algum canto, a operação avisa que sobra material na parede.
- **3D:** desbaste por níveis e acabamento por varredura.
- **Rotativo:** texto no cilindro, face girada no 4º eixo e 3+2 na mesa dupla.
- **Preparação:** máquina, peça, bruto (bloco, cilindro, tubo ou STEP), zero de 9 pontos.

## Pronto: torno
- **Entrada:** DXF por camadas (FORA, FURO, FACE) ou meia seção, e perfil tirado de STEP ou STL de peça de revolução.
- **Operações:** Faceamento, Torneamento externo e interno, Furação, Rosca, Canal radial, Canal de face e Sangramento.
- **Geometria por operação:** trechos, limites de Z, alcance da pastilha no rebaixo e "Só o resto".
- **Compensação do raio da ponta:** no computador, no comando ou nenhuma.
- **Setup:** barra ou tubo, castanha, folga mínima, contraponto e luneta.
- **Validar:** peça, fixação, folga, alcance, alívio da rosca, balanço da barra, suporte e G00 no material, com a simulação do programa.
- **Sequência:** tabela das operações com corte e avanço editáveis.

## Comum
- Banco de ferramentas de fresa e de torno, separados. O torno tem pastilha e suporte pelo código ISO e bedame de face próprio.
- Novo e Abrir perguntam antes de perder alteração.
- "Enviar ao Code para simular" leva bruto, ferramentas e fixação no pacote `.casillas-cam`.

## Arquivos
- `.casillas-job` da fresa: versões 1 a 10. Torno: versão 1, com chaves novas só quando usadas.
- Programa antigo recusa versão maior com aviso. Enquanto não há usuários, o formato pode mudar sem manter trabalho antigo.

## Limites
- Colisão, fixação e queda da peça não são garantidas.
- Fresa ainda não tem Validar nem confere o porta-ferramenta.
- Gerar com bruto STEP está travado. IGES não abre. STEP só no desktop.
- Contorno lido da malha 3D da fresa é poligonal (arco vira trechos retos).
- Chanfro com ponta plana sai menor que o digitado.
- Canal e sangramento não compensam o raio de canto do bedame.
- O perfil do torno pelo 3D avisa o trecho que não é de revolução (rasgo, furo transversal) e o deixa de fora.
- Não existem ainda: 2ª fixação, macho e mandrilhar próprios, ranhura, rosca fresada. Lista em `docs/transicao/CAM-operacoes-faltam.md`.

## Falta conferir
- Roteiros no `.exe`: `docs/testes/F1-roteiro.md` e `docs/testes/T1-roteiro.md` (partes H, J e K nunca vistas no Windows).
- STEP real, na fresa e no torno. STEP muito grande.
- Primeira peça em máquina.

## CAM rápido da web
Formulário com retângulo ou círculo, contorno ou bolsão e texto no cilindro. Vem com valores de exemplo preenchidos. O Igor decidiu em 18/12 tirar esse cartão depois que o 4º eixo passar para o Macro (MACRO-4EIXO-01, ainda sem ficha); hoje ele continua no ar.

## Próximos passos
A trilha do torno (FERR-01 a RESTO-01) terminou. Propostas de 21/12, **nenhuma aprovada**:
1. FRESA-VALIDAR-01: Validar também na fresa.
2. CAM-SUPORTE-01: porta-ferramenta da fresa conferido.
3. TORNO-VINCULOS-01: aba Vínculos.
4. CAM-FOLHA-01: folha de setup no CAM.
5. TORNO-BEDAME-RAIO-CAM-01: raio do bedame no canal e no sangramento.

## Código
Core `src/CncStudio.Core/Cam/` e `Cam3D/`; telas em `src/CncStudio.App/Modules/` (`JobView*` na fresa, `LatheJobView*` no torno); STEP em `src/CncStudio.Step`. Teste mestre: `CamJobGoldenTests` (8 G-codes).
