# Redesign da interface (branch `interface`, versão 1.2.0)

## Partes
- [x] 1 Base: tema, escala, controles, ícones, textos, verificador
- [x] 2 Janela única, bandeja, barra inferior
- [x] 3 Macros
- [x] 4 Movimentos
- [x] 5 Mira fixa e Catálogo
- [x] 6 Opções, aviso no jogo, diálogos, instalador
- [x] 7 Desfazer, avisos, conflitos, tempos editáveis, pedido em espera
- [x] 8 Verificador, percursos, dados anteriores, testes do motor

O código só compila com as sete partes juntas: os commits separam o assunto, não versões utilizáveis.

## Onde ficou cada função
| Antes | Agora |
|---|---|
| Matriz de macros, passos, gravação, camadas, programa e título | Macros (conjunto e "Funciona em" no topo) |
| Mira: perfis, importar, exportar, gravar | topo de Movimentos |
| Mira: iniciar, pausar, modo, gatilho, cadência, ciclos, velocidade | Movimentos, Uso |
| Mira: disparo, botão, rajada, espera, clique inicial, trocar perfil, medir cadência | Movimentos, Uso, Mais opções |
| Pulsos (intervalo, clique, ajuste vertical, variação) | grupo "Cliques repetidos", só nesse disparo |
| Tempos de teclas gravadas (sem tela antes) | Movimentos, Uso, "Tempos" |
| Ciclo de disparo, classes, re-mira, espaços | Movimentos, Ciclo de disparo |
| px por contagem, tolerância, recomprimir, desvio, multiplicador, humanização, semente | Movimentos, Ajuste fino |
| Janela Mira na tela e atalhos dela | Mira fixa |
| Catálogo: calibrar, testar, fixar, voltar, votar, diagnóstico | Catálogo (detalhe e menu de três pontos) |
| Sincronizar, HUD, retomar, minimizado, título da página, pânico | Opções |
| Ver tudo (atalhos) | Opções, Todos os atalhos |
| Botão flutuante de QR | removido; Apoiar em Opções e na bandeja |

## Decisões
- Chaves e enums gravados não mudaram; preferências novas em `interface.json`; cópia em `copia-da-versao-anterior`.
- Intervalo da macro conta de um aperto ao outro (é o que o motor faz); o ritmo mostrado usa o tempo já limitado.
- Sequência sem "Começar com" sempre responde ao atalho: aparece Ligada.
- O mesmo botão em dois gatilhos só vira aviso quando os dois estão valendo.
- F2 em tabela edita a célula; nas áreas com atalhos próprios, o atalho da pessoa vence.
- Mudou a escala: a janela é refeita; o estado vive em `MacroHost`, `AimHost` e `CatalogDesk`.

## Mapa
`Tema` `Controles` `Textos` base · `Janela` · `Area*` telas · `Macros` `Mira` serviços · `Conflitos` · `TesteInterface` `TestePercursos`

## Pendências
- Conferir no jogo, num segundo monitor físico e com leitor de tela.
- Mensagens de validação do catálogo e motivos do motor seguem fora de `Textos.cs`.
