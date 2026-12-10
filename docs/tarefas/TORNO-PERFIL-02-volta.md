## TORNO-PERFIL-02: relatório
**Feito:**
- F1 (Core): bruto maciço ou **tubo** (Ø interno obrigatório, > 0 e < externo; comentário `BRUTO D50 X D20 X 90 EM Z1`, lido de volta pelo Code); fixação com **frente da castanha (Z)** e **folga mínima**, opcionais e vazios; `TryMoveOperation` recusa tirar o sangramento do fim.
- F2 (Core): `LatheJobValidation` (Validar com ✓ ! ✗, alvo do "Ir ao campo", folga dos cortes até a castanha, G00 no material pela simulação do programa gerado) e `LatheJobSequence` (linhas, edição de Vc/rpm e avanço, resumo, cotas).
- F3 (App): botão **Validar** no grupo CONFERIR da faixa e painel à direita; Preparação com Tipo (Barra maciça/Tubo), Ø interno, frente da castanha e folga; desenho com castanha cinza (altura ilustrativa), folga âmbar, faixa do sangramento, tubo e cotas; legenda numa faixa no alto.
- F4 (App): aba **Sequência** ao lado de Perfil: Vc/rpm e avanço editáveis (dois no torneamento, passo só leitura na rosca), vazio em amarelo, Estado com o motivo, ▲ ▼ para a ordem (sangramento 🔒 por último), Desfazer, rodapé com a contagem.
- F5: T1 com castanhas Ø50, preso 13, balanço 77, frente Z-76, folga 2; roteiro T1 parte H.

**Arquivos:**
- Core: `Cam/LatheJob.cs`, `LatheFixation.cs`, `LatheJobJson.cs`, `CamHandoff.cs`, `CamHandoffProgram.cs`, `CamHandoffCode.cs` (Ø da barra aceita tubo; fora da lista da ficha, uma linha), novos `LatheJobValidation.cs` e `LatheJobSequence.cs`.
- App: `LatheJobView.axaml` (abas Perfil/Sequência), `LatheJobView.axaml.cs`, `.Geometry.cs`, `.Prep.cs`, `.Props.cs`, novos `LatheJobView.Validar.cs` e `LatheJobView.Sequence.cs` (no lugar do `LatheSequenceView.cs` da ficha), `LatheProfileView.cs`, `UiKit.cs` (só o ícone "validar").
- Testes e peças: novo `TornoPerfil02Tests.cs` (25), `PecasTeste/T1Part.cs` (fixação), `tests/pecas-teste/T1/T1.casillas-job` (regravado com `T1_REGRAVAR=1`).
- Docs: `docs/tarefas/TORNO-PERFIL-02.md`, `docs/testes/T1-roteiro.md` (parte H).

**Testes:**
- Aprovados: suíte do Core inteira, 2.523 (2 pulados, os de antes), no portão da F5; filtros TornoPerfil02, LathePalette e T1 durante as fatias.
- Reprovados: nenhum.
- Não executados: `CncStudio.Step.Tests` (Step não mudou).
- Teste mestre (8 G-codes): verde. `T1.nc` não mudou.
- Testes alterados: nenhum existente. Só o `T1.casillas-job` mudou (fixação), como a ficha autoriza.

**Conferido na nuvem (App sem tela, 1280×720):** T1 com castanha no Perfil, Validar ("1 aviso" sem perfil de máquina: rotação não conferida; com perfil 4000 rpm tudo ✓ no teste), Sequência com 10 linhas e a célula vazia em amarelo com "Incompleta: Falta Avanço do acabamento". Fotos em /mnt/project-files/torno-perfil-02/ (fora do repositório).

**Limitações e pendências:**
- A ordem na Sequência muda com ▲ ▼, não arrastando o ≡ da imagem de referência. Arrastar pode vir depois, se o Igor quiser.
- O G00 no material do Validar simula pelo caminho do Code com as pastilhas do cabeçalho (`SetupBinding.ProgramFirst`): T1 dá 0. Pelo pacote do CAM sem as formas das pastilhas, o simulador acusa um G00 falso na linha 27 (`G00 X54. Z0.5`, depois do faceamento). É limite do simulador, não do programa; fica para uma ficha própria.
- Não deu para conferir: 3D (OpenGL sai em branco no headless) e o `.exe` do Windows. Para o Igor no PC: roteiro T1 parte H inteira; foco no clique em "Ir ao campo", no Tab entre as células da Sequência e no Desfazer depois de editar.
- A altura da castanha no desenho é ilustrativa (o trabalho não tem esse dado), e a legenda diz isso.

**Como validar:**
1. Abrir `tests/pecas-teste/T1/T1.casillas-job` no CAM torno.
2. Perfil: castanha de Z-76 a Z-89, folga 2, faixa do sangramento e as cotas 70, 90 (+1 na face), Ø46 e Ø50.
3. Faixa › CONFERIR › Validar: "Corte vai até Z-73: 3 mm da castanha (op. 10, SANGRAR)" e "G00 no material: nenhum (simulação)".
4. Aba Sequência: apagar o avanço do acabamento da op. 3 deixa a célula amarela e a operação incompleta; Desfazer volta.
5. Preparação › Bruto › Tubo com Ø interno 20: o código traz `BRUTO D50 X D20 X 90 EM Z1`.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01B7m9DwU6YvsRAs3vcs3jfw
