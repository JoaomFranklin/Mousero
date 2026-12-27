# Mousero

Macros de mouse e teclado para Windows, com reprodução de movimento **relativo** para jogos de navegador com ponteiro travado (Pointer Lock).

## [⬇ Baixar o Mousero](https://github.com/JoaomFranklin/Mousero/releases/latest/download/Instalador.exe)

Abra o `Instalador.exe` que foi baixado. Ele baixa a versão mais nova, instala e cria o ícone na área de trabalho. Para atualizar, abra o mesmo arquivo de novo ou use **Atualizar Mousero** no menu Iniciar.

Se o Windows mostrar um aviso azul (o programa não tem assinatura digital paga), clique em **Mais informações** e em **Executar assim mesmo**. Baixe só daqui: cópias de outros lugares podem ter sido alteradas.

![Configuração da mira na tela](docs/mira-na-tela.png)

Precisa de Windows 10 ou 11 de 64 bits. Não pede administrador: instala só para o seu usuário, em `%LOCALAPPDATA%\Programs\Mousero`. Para remover, use **Aplicativos instalados** no Windows; suas macros ficam guardadas.

Prefere sem instalar? Baixe o [Mousero.zip](https://github.com/JoaomFranklin/Mousero/releases/latest/download/Mousero.zip), extraia e abra o `Mousero.exe`.

## Compilar

`compilar.cmd` — usa o compilador do .NET Framework 4 que já vem no Windows. Não instala nada. Gera `Mousero.exe` e `Instalador.exe`. O ícone vem de `icone\*.ico`, desenhado por `icone\Gerar.cs`.
Autoteste: `Mousero.exe --test` (código de saída 0 = passou; leva uns 60 s). Para rodar por partes ao mesmo tempo: `--test macros`, `motor`, `tela`, `catalogo` ou `cadencia`.

Versão nova: mude o número em `Versao.cs`, compile e publique a versão `vX.Y.Z` com `Instalador.exe` e `Mousero.zip` (com `Mousero.exe` e `LICENCA.txt` dentro). O instalador já publicado passa a baixar essa.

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
| `Ciclo.cs` | ciclo de disparo: tempos, travas e sequência |
| `Armados.cs` | quem está armado e com que botão; bloqueio de conflito |
| `Calibrador.cs` | contador de munição, medição de cadência e a janela dela |
| `Catalogo.cs`, `PainelCatalogo.cs` | catálogo de scripts: regras, sincronização, conversão em perfil; aba da janela |
| `assets\catalog\catalog.seed.json` | os 27 scripts nativos, embutidos no exe |
| `JanelaTecla.cs` | janela do "...": aperte a tecla |
| `instalador\Instalador.cs`, `Versao.cs` | instalador e número da versão |
| `Apoio.cs` | convite de doação por Pix: botão, janela e frequência |
| `Infra.cs` | gravação segura de arquivos, log, estatística de jitter |
| `MacroMouse.cs` | janela principal, macros de cliques e de passos |
| `Testes.cs` | testes do motor |

Dados em `%APPDATA%\MacroMouse`: `config.xml` (macros), `mira.json` (ajustes), `catalog\` (favoritos, votos e o catálogo baixado), `profiles\` (perfis; `.bruto` é a gravação crua e `.anterior` a versão antes da última regravação), `logs\mousero.log`.

## Escolher teclas

Todo campo de tecla tem a lista e um botão **...** no canto. O **...** abre uma janelinha: aperte a tecla (ou Ctrl, Shift ou Alt com ela) e pronto. Para um botão do mouse, clique dentro da área. Esc cancela.

## Usar a Mira

1. Na janela principal, clique em **Mira**.
2. No jogo, com o ponteiro travado, aperte **Gravar**, atire compensando o recuo e aperte **Gravar** de novo.
3. Escolha o modo: Toque, Rajada, Automatico ou Segurar (padrão: move enquanto você segura o gatilho).
4. No jogo, aperte **Iniciar**. O aviso na tela mostra o estado ou o motivo de não ter começado.

Atalhos padrão: F6 iniciar/parar, F7 pausar, F8 pânico, F9 gravar, F10 mira na tela, F11 ajustar a mira na tela, Ctrl+F10 calibrar. Se uma macro já usa a tecla, ela vira Ctrl+tecla. F1 a F5 são do [ciclo de disparo](#ciclo-de-disparo). Todos podem ser trocados, inclusive pelos botões laterais do mouse. Eles só ficam ativos com o navegador em foco, ou enquanto o Mousero toca ou grava.

**Disparo**: Nenhum (você atira), Gravado (repete os botões e teclas gravados), Cadencia (clica no ritmo da arma) ou Pulsos (reclica no intervalo medido enquanto o gatilho estiver apertado).

O rodapé mostra os atalhos principais; **Ver tudo** abre a lista completa e a última mensagem inteira.

## Cadência

O anti-recuo daqui é reclique: apertos curtos e repetidos, cada um recomeçando o recuo. No modo **Pulsos**, o seu aperto é o primeiro tiro e o Mousero repete os seguintes. Soltar o botão termina no fim do pulso em andamento; se o ponteiro destravar, para e solta o botão.

| Ajuste | Faixa | Padrão |
|---|---|---|
| Intervalo entre cliques | 40 a 250 ms | da classe da arma |
| Tempo segurado | 8 a 25 ms | 10 |
| Ajuste vertical por clique (trimDy) | -6 a 6, positivo desce | 0 |
| Variação do intervalo | 0 a 15% | 0 |

### Medir cadência

Botão **Medir cadência**, na janela **Mira**. Procura o menor intervalo em que todos os tiros são registrados, olhando o contador de munição na tela. Leva até 90 s por arma.

1. Na sala de treino, escolha a arma (perfil), encha o pente e aponte para uma parede lisa.
2. **Marcar contador de munição**: arraste bem justo em volta do número. Sem esse retângulo, só o trimDy é medido.
3. Informe quantos tiros cabem no pente. A recarga usa a tecla R.
4. Clique em **Começar** e volte ao jogo. Começa 1 s depois de o ponteiro travar. O atalho de pânico cancela.

Cada intervalo só passa com 12 de 12 tiros em duas rodadas seguidas. O valor gravado é o menor aprovado mais 10%, com o menor tempo segurado que também acerta tudo. Com menos de 100% na conferência final, nada é gravado: o relatório mostra os valores só como sugestão. Um perfil do catálogo não é alterado: a medida vai para uma cópia, "(calibrado)".

O trimDy é opcional: três rajadas de 10 tiros, comparando as marcas novas na parede com o centro da região do alvo.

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

O atalho de ligar e desligar e o de ajustar a posição ficam no alto da janela de configuração.

## Ciclo de disparo

Para arma de luneta: com o botão direito apertado, seu clique é o tiro e o Mousero faz o resto, faca (3) e primária (1). Com a re-mira ligada, a mira abre de novo se o direito ainda estiver apertado. Sem o botão direito, o clique é só um clique. Segurar o esquerdo repete a cada ciclo.

| Tecla | No jogo, com o ponteiro travado |
|---|---|
| F1, F2, F3 | classe: ferrolho, semiautomática, qualquer |
| F4 | re-mira automática (começa desligada) |
| F5 | liga e desliga o ciclo (começa desligado) |
| F8 | pânico: para tudo e solta teclas e botões |

Fora do jogo essas teclas voltam ao normal. Todas podem ser trocadas na janela **Mira**, e os tempos ficam no perfil da arma:

| Tempo (ms) | Ferrolho | Semiautomática | Qualquer | Faixa útil |
|---|---|---|---|---|
| T1: tiro até a faca | 90 | 70 | 90 | 70 a 140, nunca menos de 70 |
| T3: faca até a primária | 50 | 50 | 50 | 40 a 80 |
| T5: primária até a mira | 400 | 250 | 400 | 200 a 500 |
| Ciclo completo | 1100 | 650 | 1100 | conforme a arma |
| Duração do clique | 30 | 30 | 30 | 25 a 45 |

Exemplo para importar: [`exemplos/ciclo-de-disparo.json`](exemplos/ciclo-de-disparo.json).

### Conflito com macros

Ciclo, cadência e macros com o mesmo gatilho não ligam juntos, porque sairia tiro duplo. A macro que usa o botão do ciclo aparece com ▲ na coluna do gatilho. Ao ligar o segundo, o Mousero bloqueia e diz qual já está ligado: na janela, o botão **Desligar o outro e iniciar** resolve; no jogo, aperte a mesma tecla de novo em até 6 s.

### Calibrar os tempos

Numa sala de treino, um tempo por vez, na ordem T1, T3, T5 e ciclo:

1. Comece no maior valor da faixa útil.
2. Faça 20 acionamentos e conte as falhas. T1: tiro que não saiu. T3: arma que não voltou. T5: mira que não abriu. Ciclo: tiro que faltou com o botão segurado.
3. Zero falhas: diminua 10 ms e repita os 20.
4. Uma falha: volte ao valor anterior. Fica o menor valor com zero falhas em 20.
5. Repita para cada classe e confira o `mousero.log`: p95 abaixo de 2 ms.

## Catálogo de scripts

Aba **Catálogo**, na janela principal. São 27 scripts prontos, que funcionam sem internet.

![Catálogo](docs/catalogo.png)

1. Procure por nome, arma ou tipo e selecione.
2. **Testar sem injetar** mostra a linha do tempo, sem mexer em nada.
3. **Aplicar** cria um perfil com o script e o deixa ativo. O painel diz qual tecla usar no jogo. A mira na tela que você já usa é mantida.
4. Esse perfil é só leitura. Para mudar os tempos, use **Criar cópia editável** e ajuste na janela **Mira**.

**Fixar versão** impede a atualização automática, **Voltar versão** desfaz a última e **Remover** tira o script. Se ele for o perfil ativo, o perfil fica como seu. Com o jogo em uso, nada muda: o pedido espera você sair. Um perfil alterado fora do programa aparece como *corrompido* e não toca até ser aplicado de novo.

### Calibrar um script

Os itens com "Calibrar: sim" dependem da arma e da sua sensibilidade. Crie a cópia editável e, numa sala de treino:

- **Cadência**: aplique e use [Medir cadência](#medir-cadência). Não precisa de cópia.
- **Anti-recuo** (traço): atire na parede. Se as marcas sobem, aumente o Multiplicador Y em 0,05; se descem, diminua. Fica o menor desvio em 5 pentes.
- **Ciclos**: siga [Calibrar os tempos](#calibrar-os-tempos).
- **Rajadas e movimento**: os tempos estão na gravação do perfil. Para mudá-los, grave a sua sequência na janela **Mira** ou publique o script com outros números.

### Publicar o seu catálogo

É um arquivo JSON num endereço `https://`, com o mesmo formato de [`catalog.seed.json`](assets/catalog/catalog.seed.json). Cole o endereço no pé da aba e clique em **Sincronizar**. Vazio (padrão), o Mousero não faz nenhuma requisição.

1. Copie o arquivo nativo, deixe só os seus itens e mude `id`, `version` e `generatedAt`.
2. Calcule o `sha256` de cada item: `start /wait Mousero.exe --catalogo-selar meu.json`
3. Confira: `start /wait Mousero.exe --catalogo-validar meu.json`
4. Publique. A cada mudança, aumente a `version` do item e o `generatedAt`, e sele de novo.

| Tipo (`kind`) | Campos em `params` |
|---|---|
| `cycle` | lmbHold, t1, slotA, t3, slotB, t5, cycle, rescore |
| `burst` | shots, hold, gap, intraGap, cycle |
| `cadence` | interval (40 a 250), hold (8 a 25); opcionais: trimDy (-6 a 6), jitterPct (0 a 15) |
| `recoil` | hold, gap, shots, tick (7 a 16 ms), amplitude, steps: um `[t, dx, dy]` por tiro |
| `movement` | keys: `k`, `holdMs`, `atMs`; opcionais: lmbHold, cycle (repete) |
| `crosshair` | arm, gapPx, thickness, color, opacity, dx, dy, enabled |
| `hybrid` | os de `recoil` mais os de `crosshair` |

Em `steps`, `t` é o instante do passo em ms desde o primeiro tiro. O movimento começa nele e se espalha, de `tick` em `tick`, até o próximo passo ou o próximo tiro. Passo com `dy` 0 não emite nada, nem o `dx`. `cadence` e o novo `tick` pedem `minEngine` 2.5.0.

O remoto só acrescenta: os nativos nunca somem, e entre versões do mesmo `id` vale a maior. Item com campo desconhecido, valor fora da faixa ou `sha256` errado fica oculto, com o motivo no `mousero.log`. Um arquivo mais antigo que o já baixado é recusado. O script é só dado: nada dele é executado.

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
- [ ] Ciclo de disparo no jogo: 20 acionamentos dão 20 tiros, sem tiro duplo e sem botão direito preso
- [ ] Cadência no jogo: 20 pulsos dão 20 tiros no contador; soltar no meio não deixa o botão preso
- [ ] Medir cadência com o contador marcado: termina em menos de 90 s e grava só com 100%
- [ ] Soltar o botão direito no meio, 10 vezes: nunca fica preso; Alt+Tab no meio: nenhuma tecla fica apertada

## Apoie o projeto

O Mousero é gratuito. Se ele te poupou tempo, um Pix de qualquer valor ajuda.

<img src="apoio.png" width="240" alt="QR Code Pix para apoiar o projeto">

## Licença

Código aberto para ler, usar e adaptar, com uma condição: o QR Code e a chave Pix de doação não podem ser trocados nem removidos em cópias distribuídas. Veja [LICENSE](LICENSE).
