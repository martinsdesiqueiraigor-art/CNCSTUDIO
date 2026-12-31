# Produtos da plataforma Casillas CNC

Um arquivo curto por produto, sempre com as mesmas partes: o que é, onde roda, o que está pronto, limites, falta conferir, próximos passos e onde está o código.
O detalhe de cada entrega está na Volta dela, em `docs/tarefas/<ID>-volta.md`.

| Produto | Web | Windows | Situação em 31/12/2026 |
|---|---|---|---|
| [Code web](code-web.md) | sim | | no ar; não recebe trabalho novo |
| [Code desktop](code-desktop.md) | | sim | 1.3.0 publicada |
| [DNC](dnc.md) | sim | sim | pronto na tela; falta a máquina real. Aparelho com firmware, sem teste na placa |
| [CAM](cam.md) | só o CAM rápido | sim | pronto na tela; nunca rodou em máquina |
| [Assist](assist.md) | | sim | plano de fresa e de torno; dados de corte em rascunho |
| [Macro](macro.md) | sim | sim | 9 geradores de fresa, Fanuc e Siemens |
| [Otimizador](otimizador.md) | sim | sim | saída só para simulador |
| [Academy](academy.md) | sim | abre a web | 2 módulos no ar, em rascunho |
| [Loja](loja.md) | sim | abre a web | catálogo em teste |
| [Biblioteca](biblioteca.md) | em breve | em breve | sem conteúdo |
| [Calculadoras](calculadoras.md) | app separado | abre a web | outro repositório |

## Outros repositórios
| Repositório | O que é |
|---|---|
| `Casillas_app_2` | Calculadoras (ver [calculadoras.md](calculadoras.md)) |
| `Casillas-landing` | site casillas.com.br e a página de download |
| `Sistema-f-brica-pro-vteste` | Fábrica (controle de produção), programa separado, sem ligação com o código daqui |

Este repositório é público: preço, estratégia, dados de cliente e o SQL de licença não entram aqui.

## Regra
PR que muda um produto atualiza, no mesmo PR, o arquivo dele, o [PLANO-MESTRE](../PLANO-MESTRE.md) e a [lista de defeitos](../auditoria-engenharia-casillas/CAM/11-diagnostico-tecnico.md#situação-dos-achados-em-28122026). Produto novo ganha arquivo novo com as mesmas partes.
