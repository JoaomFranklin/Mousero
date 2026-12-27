# Mousero

Macros de mouse e teclado para Windows, com reprodução de movimento **relativo** para jogos de navegador com ponteiro travado (Pointer Lock).

**[Baixar o Mousero](https://github.com/JoaomFranklin/Mousero/releases/latest)**: extraia o zip e abra o `Mousero.exe`. Baixe só daqui: cópias de outros lugares podem ter sido alteradas.

![Configuração da mira na tela](docs/mira-na-tela.png)

Precisa de Windows 10 ou 11 de 64 bits.

## Compilar

`compilar.cmd` — usa o compilador do .NET Framework 4 que já vem no Windows. Não instala nada. Gera `Mousero.exe`. O ícone vem de `icone\*.ico`, desenhado por `icone\Gerar.cs`.
Autoteste: `Mousero.exe --test` (código de saída 0 = passou; leva uns 15 s).

## Arquivos

| Arquivo | Papel |
|---|---|
| `Injecao.cs` | SendInput relativo, teclas por scancode, relógio de precisão |
| `Captura.cs` | Raw Input em janela oculta |
| `Alvo.cs` | navegador em foco, título, ponteiro travado, monitor |
| `Traco.cs` | compressão, curva a cada 4 ms, sequência de passos, relatório de desvio |
| `Reproducao.cs` | motor em thread própria, pausa e retomada |
| `Perfil.cs` | perfis JSON por arma |
| `Mira.cs`, `Hud.cs` | janela Mira, aviso na tela, desenho do traço |
| `MiraNaTela.cs` | mira na tela: desenho, posição, auto-ocultar |
| `ConfigMira.cs` | janela de configuração da mira na tela, com prévia |
| `Apoio.cs` | convite de doação por Pix: botão, janela e frequência |
| `Infra.cs` | gravação segura de arquivos, log, estatística de jitter |
| `MacroMouse.cs` | janela principal, macros de cliques e de passos |
| `Testes.cs` | testes do motor |

Dados em `%APPDATA%\MacroMouse`: `config.xml` (macros), `mira.json` (ajustes), `profiles\` (perfis; `.bruto` é a gravação crua e `.anterior` a versão antes da última regravação), `logs\mousero.log`.

## Usar a Mira

1. Na janela principal, clique em **Mira**.
2. No jogo, com o ponteiro travado, aperte **Gravar**, atire compensando o recuo e aperte **Gravar** de novo.
3. Escolha o modo: Toque, Rajada, Automatico ou Segurar (padrão: move enquanto você segura o gatilho).
4. No jogo, aperte **Iniciar**. O aviso na tela mostra o estado ou o motivo de não ter começado.

Atalhos padrão: F6 iniciar/parar, F7 pausar, F8 pânico, F9 gravar, F10 mira na tela, F11 ajustar a mira na tela, Ctrl+F10 calibrar. Se uma macro já usa a tecla, ela vira Ctrl+tecla. Todos podem ser trocados, inclusive pelos botões laterais do mouse. Eles só ficam ativos com o navegador em foco, ou enquanto o Mousero toca ou grava.

**Disparo**: Nenhum (você atira), Gravado (repete os botões e teclas gravados) ou Cadencia (clica no ritmo da arma).

## Mira na tela

Um X (ou cruz) desenhado por cima do jogo, atravessado pelos cliques. Só aparece com o navegador em foco e o título da aba escolhido. Fica salva em cada perfil de arma: **+ Luneta** cria um perfil com ela ligada; os outros começam com ela desligada. Importar e exportar o perfil leva a mira junto.

- **F10** liga e desliga. **F11** entra e sai do ajuste: setas movem 1 px, Shift+seta 10 px, e as setas não chegam ao jogo. **Ctrl+Shift+F11** volta ao centro.
- Com a mira ligada, F11 deixa de ser a tela cheia do navegador. Entre em tela cheia antes, ou troque o atalho.
- Botão **Mira na tela** na janela principal: prévia parada à esquerda, ajustes rolando à direita.

| Ajuste | Faixa | Padrão |
|---|---|---|
| Formato | X, cruz, cruz em T | X |
| Ponto central | sim, não | não |
| Comprimento do braço | 0 a 30 px, a partir da borda do vão | 7 |
| Vão central | 0 a 20 px, de uma ponta à outra | 4 |
| Espessura | 1 a 6 px | 1 |
| Contorno preto | 0 a 3 px | 1 |
| Cor | vermelho, verde e azul, 0 a 255 | #FF0000 |
| Opacidade | 30 a 100% | 100 |
| Posição | px a partir do centro | 0, 0 |
| Ocultar dentro da luneta | sim, não | não |

O centro é o da área da página: em janela, o centro da janela inteira ficaria deslocado pelas abas e pela barra de endereço. A cruz com espessura ímpar numa tela de lado par fica meio pixel ao lado do centro, senão sairia borrada; o X é sempre exato.

As opções dinâmicas do CS2 (abrir ao atirar, seguir o recuo, aviso de aliado, vão por arma) não existem aqui: dependem de dados internos do jogo.

"Ocultar dentro da luneta" olha 3 pixels junto ao centro e esconde a mira quando pelo menos 2 estão pretos. Se a sua luneta só escurece as bordas, ele não age.

**Medido** no Chrome em tela cheia, neste computador: mira parada, 0,031% de um núcleo (16 s); com o auto-ocultar, 0,44%. Os números são só da mira, sem o resto do Mousero. Da tecla até aparecer: até 5 ms.

## Doação por Pix

O botão de QR ao lado do minimizar abre o convite. Ao clicar no X, ele pode aparecer sozinho: nunca na primeira vez nem nos 10 primeiros minutos, no máximo uma vez por execução, com 72 h entre convites (7 dias depois de 3 recusas, 60 dias depois de "Já doei"). Tudo local, sem internet; a contagem fica em `apoio.json`.

O QR e o código são fixos: o programa confere os dois e, se forem trocados, a doação não aparece.

![Tela de doação](docs/doacao.png)

## Calibrar

Preencha a **distância conhecida (px)**. No jogo, segure **Calibrar**, mova a mira exatamente essa distância e solte. O eixo é o que mais andou: faça uma vez na horizontal e outra na vertical.
Mudou a sensibilidade do jogo? Calibre de novo com a mesma distância: o traço antigo é reescalado sozinho.

## Limites

- **Sem recentralizar o cursor.** Medido no Chrome em tela cheia: `SetCursorPos` a cada 250 ms é contado como movimento da mira (recebido -240, 436 em vez de -1184, 1872). O navegador já recentraliza sozinho.
- **Escala de 125% e 150%**: o Chrome arredonda o movimento que entrega à página. Com a escala forçada por parâmetro, a diferença foi de até 0,9% em 4 s. Calibre na escala em que joga.
- Desligue "Aprimorar precisão do ponteiro" no Windows; o Mousero avisa se estiver ligado.
- As teclas numéricas saem por scancode: com Num Lock desligado, viram setas/Home/End, como num teclado real.
- Esc nunca é enviado.
- Os botões laterais do mouse também chegam ao navegador.
- Se o navegador rodar como administrador, o Mousero também precisa.

## Conferência manual

- [ ] Chrome e Edge, em janela e em tela cheia: gravar, iniciar, pausar e pânico
- [ ] Alt+Tab no meio: pausa, solta o botão e retoma ao voltar
- [ ] Iniciar com o ponteiro solto: não injeta e mostra o motivo
- [ ] Windows em 100%, 125% e 150%: janelas legíveis e calibração refeita
- [ ] Trocar a sensibilidade do jogo, recalibrar e conferir o mesmo giro
- [ ] Depois de jogar, `mousero.log` com p95 abaixo de 2 ms
- [ ] Mira na tela: aparece no centro do jogo, em janela e em tela cheia; some no Alt+Tab e não aparece na lista dele
- [ ] F11, setas e Shift+setas movem a mira sem mover o personagem; Ctrl+Shift+F11 centraliza
- [ ] Fechar e abrir o Mousero, trocar de perfil e mudar a resolução: a posição continua
- [ ] Mira na tela com o Windows em 125% e 150%, e no segundo monitor
- [ ] 20 cliques no jogo com a mira ligada: todos chegam

## Apoie o projeto

O Mousero é gratuito. Se ele te poupou tempo, um Pix de qualquer valor ajuda.

<img src="apoio.png" width="240" alt="QR Code Pix para apoiar o projeto">

## Licença

Código aberto para ler, usar e adaptar, com uma condição: o QR Code e a chave Pix de doação não podem ser trocados nem removidos em cópias distribuídas. Veja [LICENSE](LICENSE).
