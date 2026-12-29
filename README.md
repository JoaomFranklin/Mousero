<h1 align="center"><img src="docs/topo.svg" width="100%" alt="Mousero: macros de mouse e teclado para Windows"></h1>

<p align="center">
O <b>Mousero</b> é um programa gratuito de macros de mouse e teclado para Windows 10 e 11.<br>
Repete cliques, aperta teclas em sequência e reproduz movimento <b>relativo</b>, que funciona em jogos de navegador com ponteiro travado (Pointer Lock).
</p>

<p align="center">
<a href="https://github.com/JoaomFranklin/Mousero/releases/latest/download/Instalador-Atualizador.Mousero.exe"><img src="docs/baixar.svg" height="52" alt="Baixar o Mousero"></a>
<a href="https://github.com/JoaomFranklin/Mousero/releases/latest/download/Mousero.zip"><img src="docs/baixar-zip.svg" height="52" alt="Versão sem instalar"></a>
</p>

<p align="center">
<a href="https://github.com/JoaomFranklin/Mousero/releases/latest"><img src="https://img.shields.io/github/v/release/JoaomFranklin/Mousero?style=flat-square&label=vers%C3%A3o&labelColor=0D120F&color=00802B" alt="Versão mais nova"></a>
<img src="https://img.shields.io/badge/Windows-10%20e%2011%20%C2%B7%2064%20bits-00802B?style=flat-square&labelColor=0D120F" alt="Windows 10 e 11, 64 bits">
<img src="https://img.shields.io/badge/administrador-n%C3%A3o%20precisa-00802B?style=flat-square&labelColor=0D120F" alt="Não precisa de administrador">
</p>

<p align="center">
<a href="https://joaomfranklin.github.io/Mousero/"><b>Site oficial</b></a> · <a href="#instalar">Instalar</a> · <a href="https://joaomfranklin.github.io/Mousero/guia/">Primeiros passos</a> · <a href="https://joaomfranklin.github.io/Mousero/macros-prontas/">Macros prontas</a> · <a href="#manual">Manual</a> · <a href="#limites">Limites</a> · <a href="#perguntas-frequentes">Perguntas</a> · <a href="#compilar">Compilar</a> · <a href="#apoie-o-projeto">Apoiar</a> · <a href="README.en.md">English</a>
</p>

<img src="docs/img/mousero-editor-de-macros.png" width="100%" alt="Área Macros: lista de macros à esquerda e os passos da sequência à direita">

<table>
<tr>
<td width="33%" align="center" valign="top">
<a href="#macros"><img src="docs/icones/macros.svg" width="72" alt=""></a><br>
<b><a href="#macros">Macros</a></b><br>
Repete um clique ou aperta várias teclas em ordem. Monte passo a passo ou grave.
</td>
<td width="33%" align="center" valign="top">
<a href="#movimentos"><img src="docs/icones/movimentos.svg" width="72" alt=""></a><br>
<b><a href="#movimentos">Movimentos</a></b><br>
Grava o movimento do mouse e reproduz no jogo, mesmo com o ponteiro travado.
</td>
<td width="33%" align="center" valign="top">
<a href="#cadência"><img src="docs/icones/cadencia.svg" width="72" alt=""></a><br>
<b><a href="#cadência">Cadência</a></b><br>
Cliques no ritmo da arma, com medição pelo contador de munição.
</td>
</tr>
<tr>
<td width="33%" align="center" valign="top">
<a href="#ciclo-de-disparo"><img src="docs/icones/ciclo.svg" width="72" alt=""></a><br>
<b><a href="#ciclo-de-disparo">Ciclo de disparo</a></b><br>
Para arma de luneta: você atira, ele troca de arma e pode abrir a mira de novo.
</td>
<td width="33%" align="center" valign="top">
<a href="#mira-fixa"><img src="docs/icones/mira.svg" width="72" alt=""></a><br>
<b><a href="#mira-fixa">Mira fixa</a></b><br>
X, cruz ou T por cima do jogo, com cor, tamanho e posição por perfil.
</td>
<td width="33%" align="center" valign="top">
<a href="#catálogo-de-scripts"><img src="docs/icones/catalogo.svg" width="72" alt=""></a><br>
<b><a href="#catálogo-de-scripts">Catálogo</a></b><br>
109 macros prontas para jogos, programas, sites e acessibilidade, e 35 modelos para jogos de tiro. Funciona sem internet.
</td>
</tr>
</table>

## Para quem é

Para quem repete a mesma ação muitas vezes no mouse ou no teclado, em qualquer programa do Windows. Movimentos, mira na tela e ciclo de disparo foram feitos para jogos de tiro em navegador, porque gravam o quanto o mouse andou, e não a posição do cursor.

**Jogos online:** muitos proíbem macros e podem banir a conta. Leia as regras e não use onde for proibido. A página [Jogos que permitem ou proíbem macros](https://joaomfranklin.github.io/Mousero/regras-dos-jogos/) reúne o que lemos nas regras de vários jogos, com a fonte e a data. O PB Web (também escrito PBWeb ou PBWebb), por exemplo, avisa na própria página que não autoriza macros e bane contas e aparelhos: o Mousero não tem vínculo com ele e não é indicado para ele.

## <img src="docs/icones/baixar.svg" width="32" align="top" alt="" hspace="6">Instalar

[Baixe o `Instalador-Atualizador.Mousero.exe`](https://github.com/JoaomFranklin/Mousero/releases/latest/download/Instalador-Atualizador.Mousero.exe) e abra. Ele baixa a versão mais nova, instala e cria o ícone na área de trabalho. Para atualizar, abra o mesmo arquivo de novo ou use **Atualizar Mousero** no menu Iniciar.

Já tem o `Instalador.exe`, o nome antigo? Ele continua funcionando e atualiza para a versão mais nova do mesmo jeito.

Se o Windows mostrar um aviso azul (o programa não tem assinatura digital paga), clique em **Mais informações** e em **Executar assim mesmo**. Baixe só daqui: cópias de outros lugares podem ter sido alteradas.

Precisa de Windows 10 ou 11 de 64 bits. Não pede administrador: instala só para o seu usuário, em `%LOCALAPPDATA%\Programs\Mousero`. Para remover, use **Aplicativos instalados** no Windows; suas macros ficam guardadas.

Prefere sem instalar? Baixe o [Mousero.zip](https://github.com/JoaomFranklin/Mousero/releases/latest/download/Mousero.zip), extraia e abra o `Mousero.exe`.

## Manual

As cinco áreas do programa, com todos os ajustes e tempos.

## <img src="docs/icones/janela.svg" width="32" align="top" alt="" hspace="6">A janela

Cinco áreas no topo: **Macros**, **Movimentos**, **Mira fixa**, **Catálogo** e **Opções**. Trocar de área não interrompe nada. O que é usado menos fica em **Mais opções**.

Fechar no X deixa o programa perto do relógio. Para sair, use **Sair** no ícone.

| Tecla | Faz |
|---|---|
| Ctrl+Tab | troca de área |
| Ctrl+N, Ctrl+D, F2, Delete | cria, duplica, renomeia, remove |
| Ctrl+Z | desfaz remoção, mudança em vários passos, ordem dos passos, importação e o que foi ligado ou desligado no catálogo, até fechar o programa |
| Ctrl+F | busca no catálogo |
| Alt+↑, Alt+↓ | move os passos escolhidos |

Se um desses for atalho seu, o seu vence.

**Escolher teclas**: clique no campo e aperte a tecla, sozinha ou com Ctrl, Shift ou Alt. Para um botão do mouse, clique dentro da área; onde a roda é aceita, basta girá-la ali. **Escolher da lista** também tem a tecla Win, Print Screen e as teclas de música e volume. A lista tem busca. Esc cancela. Uma tecla já usada em outro lugar aparece com o aviso embaixo do campo; **Opções** mostra todas, com as repetidas no topo.

## <img src="docs/icones/macros.svg" width="32" align="top" alt="" hspace="6">Macros

- **Clique repetido**: aperta a mesma tecla várias vezes enquanto você segura outra. **Manter apertado** é a duração de cada aperto; 0 deixa automático (metade do intervalo).
- **Sequência**: aperta várias teclas em ordem. Dá para montar passo a passo ou gravar; F12 encerra a gravação.

Em uma sequência, **Ligar** é o atalho. Com **Começar com** em Nenhuma, ele já dispara os passos; com uma tecla ali, **Ligar** só arma a macro e a outra tecla dispara. Em **Repetir**, escolha:

| Repetir | O que acontece |
|---|---|
| Uma ou mais vezes | faz todos os passos e para. **Quantas vezes** vai de 1 a 9999 |
| Enquanto seguro | repete os passos até você soltar a tecla |
| Até apertar de novo | repete os passos até você apertar de novo |
| No lugar do clique | só no jogo, com o ponteiro travado: o seu clique não chega ao jogo e saem só os passos. Se você já segura um botão que os passos usam, o clique segue normal |
| Quando eu soltar | só no jogo, com o ponteiro travado: o botão funciona normalmente e os passos saem quando você solta. Um clique de menos de 200 ms continua sendo só um clique |
| Apertar, segurar e soltar | cada passo sai num momento, como explicado abaixo |

**No lugar do clique** e **Quando eu soltar** pedem um botão do mouse em **Começar com** e também têm **Quantas vezes**. Com mais de uma vez, apertar o atalho de novo no meio não interrompe: use **Parar tudo** (F8).

### Apertar, segurar e soltar

Os passos ficam em três grupos: **Ao apertar** sai uma vez, **Enquanto segurar** repete até você soltar e **Ao soltar** sai uma vez. O **+** de cada grupo cria um passo nele. Para mudar um passo de grupo, arraste-o ou use **Quando sai**, embaixo da lista. Um toque rápido faz os passos de apertar e os de soltar.

### Toque duplo, toque longo e roda do mouse

Em **Toque**, escolha como a tecla responde: **Normal**, **Duplo** (dois toques seguidos, no tempo de clique duplo do Windows) ou **Longo** (segurar por meio segundo). A mesma tecla pode ter uma macro no toque duplo e outra no longo; o toque normal não convive com nenhum dos dois, porque sairia junto. **No lugar do clique** não tem essa escolha.

**Roda para cima** e **Roda para baixo** também servem de atalho, um aperto a cada dente. Como a roda não fica apertada, ela não vale onde é preciso segurar. A tecla, o botão e a roda continuam chegando ao programa da frente: a página ainda rola.

### Mudar vários passos de uma vez

Clique com Ctrl ou Shift para escolher vários passos (ou Shift com as setas). A barra que aparece embaixo muda a ação e os tempos **Manter** e **Esperar** de todos os escolhidos, ou remove todos. Para mudar a ordem, arraste; o bloco escolhido vai junto e Esc desiste do arraste. Ctrl+Z desfaz cada mudança inteira.

### Conjuntos e programas

Os quatro **conjuntos** separam grupos de macros: só as do conjunto em uso, e as de **Todos**, respondem. Em **Conjunto**, **Atalhos e programas**, cada um pode ter um atalho para entrar em uso.

Ali também fica **Trocar sozinho**: escolha o programa de cada conjunto e, quando você entra nele, o conjunto passa a valer.

- O título é opcional e serve para um site ou arquivo só.
- Se mais de um conjunto servir, vale o primeiro, do 1 ao 4.
- Num programa sem conjunto, volta o que estava em uso antes. Deixe esse sem programa: as macros dele respondem em qualquer lugar.
- Se você trocar à mão, a sua escolha vale até mudar de janela.

**Funciona em** é outra coisa: limita todas as macros, de qualquer conjunto, a um programa ou título de janela.

### Importar e exportar

O arquivo `.mousero` leva macros e perfis de Movimentos para outro computador, ou guarda uma cópia. Exporte tudo em **Opções**, **Seus dados**, **Exportar tudo**, ou uma macro só, nos três pontos dela, em **Exportar...**. Importe em **Opções**, em **Nova macro**, **Importar de um arquivo**, ou solte o arquivo na janela do Mousero.

| Vai no arquivo | Não vai |
|---|---|
| Macros: nome, atalhos, tempos, passos e número do conjunto | Opções, inclusive os atalhos dos conjuntos e os do jogo |
| Perfis de Movimentos: movimento, tempos, ciclo e mira fixa | Programas e títulos de janela |
| | A gravação original dos movimentos (o arquivo `.bruto`) |

Antes de importar, uma janela mostra cada item, o que ele faz e como entra. Nada entra ligado, mas uma sequência com atalho e sem **Começar com** já responde assim que entra; a janela avisa quais são, e **Importar sem atalhos** deixa todas paradas. Se a tecla já é usada, a macro entra sem atalho. Item com defeito fica de fora sem derrubar os outros. O arquivo só tem dados: nada dele é executado. Ctrl+Z desfaz a importação inteira.

Limites: 1000 itens por arquivo, 500 passos por macro e 10 minutos por tempo.

## <img src="docs/icones/movimentos.svg" width="32" align="top" alt="" hspace="6">Movimentos

1. No jogo, com o ponteiro travado, aperte **Gravar**, faça o movimento e os cliques que quer repetir e aperte **Gravar** de novo.
2. Escolha o modo: Uma vez, Rajada, Automático ou Segurar (padrão: move enquanto você segura o botão).
3. No jogo, aperte **Iniciar e parar**. Um aviso rápido no jogo confirma o início ou diz por que não começou.

**Mudar enquanto toca:** o que você altera no perfil em uso vale na próxima volta do movimento, sem parar e sem religar. Se a volta demora, um aviso diz “A mudança entra quando esta volta do movimento terminar.” Com o modo Segurar esperando o botão, vale na hora. Só para quando não sobra nada para reproduzir.

Atalhos padrão: F6 iniciar e parar, F7 pausar, F8 parar tudo, F9 gravar, F10 mira fixa, F11 ajustar a posição da mira, Ctrl+F10 medir a sensibilidade. Se uma macro já usa a tecla, ela vira Ctrl+tecla. F1 a F5 são do [ciclo de disparo](#ciclo-de-disparo). A roda do mouse também pode ser atalho aqui, menos em **Enquanto seguro** e em **Medir sensibilidade**, que precisam ficar apertados. Eles só agem com o navegador na frente, ou enquanto o Mousero reproduz ou grava.

**Disparo**, em Mais opções: Só move a mira (você atira), Como gravado (repete os botões e teclas gravados), Na cadência (clica no ritmo da arma) ou Cliques repetidos (clica de novo no intervalo medido enquanto você segura o botão).

## <img src="docs/icones/cadencia.svg" width="32" align="top" alt="" hspace="6">Cadência

São cliques consecutivos: enquanto você segura o botão, o Mousero solta e aperta de novo no intervalo definido, um clique por tiro. Só isso: ele não lê o recuo da arma, não corrige a mira e não reduz o espalhamento dos tiros. No disparo **Cliques repetidos**, o seu aperto é o primeiro tiro e o Mousero repete os seguintes. Soltar o botão termina no fim do pulso em andamento; se o ponteiro destravar, para e solta o botão.

| Ajuste | Faixa | Padrão |
|---|---|---|
| De um clique ao outro | 40 a 250 ms | da classe da arma |
| Manter o clique | 8 a 25 ms | 10 |
| Ajuste vertical | -6 a 6 px por clique, positivo desce | 0: só clica |
| Variação | 0 a 15% | 0 |

### Sensibilidade igual à do CS2

Em Opções, No jogo, **Igualar**. O Mousero lê a sensibilidade e a resolução da pasta do CS2 na Steam, sem alterar nada, e descobre o valor que deixa a mira do outro jogo andando na tela na mesma velocidade, inclusive no navegador.

1. Escolha a **janela do outro jogo** e digite a sensibilidade que está hoje nele. No navegador, deixe a aba do jogo na frente.
2. Clique em **Mostrar no jogo**. O jogo vem para a frente com um círculo no centro e as instruções no alto.
3. Coloque a quina de uma parede no círculo e aperte **Insert** (dá para trocar a tecla).
4. Mova o mouse para a esquerda até a mesma quina chegar na linha verde e aperte a tecla de novo.
5. Troque o valor nas opções do jogo, como o guia disser, e repita para conferir, até aparecer **Igual ao CS2**.

O que fica igual é a velocidade da imagem na tela, perto da mira e na horizontal. A volta de 360° só fica igual também se os dois jogos tiverem o mesmo campo de visão. Se o CS2 roda em 4:3 com faixas pretas, desligue **CS2 enche o monitor**. Use o mesmo mouse e o mesmo DPI. O Mousero só lê o mouse durante a medição: não escreve no jogo nem na página.

### Medir cadência

Botão **Medir cadência**, em Movimentos, Uso, Mais opções. Procura o menor intervalo em que todos os tiros são registrados, olhando o contador de munição na tela. Leva até 90 s por arma.

1. Na sala de treino, escolha a arma (perfil), encha o pente e aponte para uma parede lisa.
2. Em **Munição**, clique em **Marcar** e arraste bem justo em volta do número. Sem esse retângulo, só o ajuste vertical é medido.
3. Informe quantos tiros cabem no pente. A recarga usa a tecla R.
4. Clique em **Começar** e volte ao jogo. Começa 1 s depois de o ponteiro travar. O atalho de Parar tudo cancela.

Cada intervalo só passa com 12 de 12 tiros em duas rodadas seguidas. O valor gravado é o menor aprovado mais 10%, com o menor tempo segurado que também acerta tudo. Com menos de 100% na conferência final, nada é gravado: o relatório mostra os valores só como sugestão. Um perfil do catálogo não é alterado: a medida vai para uma cópia, "(calibrado)".

O ajuste vertical é opcional, começa em 0 e nenhum modelo do catálogo usa. Com outro valor, o Mousero move o mouse essa distância fixa a cada clique. Para medir: três rajadas de 10 tiros, comparando as marcas novas na parede com o centro da região do alvo.

## <img src="docs/icones/mira.svg" width="32" align="top" alt="" hspace="6">Mira fixa

Um X (ou cruz) desenhado por cima do jogo, atravessado pelos cliques. Só aparece com o navegador em foco e o título da aba escolhido. Fica salva em cada perfil de arma: **Novo, Perfil para luneta** cria um perfil com ela ligada; os outros começam com ela desligada. Exportar o perfil leva a mira junto.

- **F10** liga e desliga. **F11** entra e sai do ajuste: setas movem 1 px, Shift+seta 10 px, e as setas não chegam ao jogo. **Ctrl+Shift+F11** volta ao centro.
- Com a mira ligada, F11 deixa de ser a tela cheia do navegador. Entre em tela cheia antes, ou troque o atalho.
- Os ajustes ficam na área **Mira fixa**, com a prévia ao lado. **Copiar código** e **Colar código** levam a mira de um lugar para outro.

![Área Mira fixa: prévia da cruz e controles de forma e cor](docs/img/mousero-mira-na-tela.png)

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

## <img src="docs/icones/ciclo.svg" width="32" align="top" alt="" hspace="6">Ciclo de disparo

Para arma de luneta: com o botão direito apertado, seu clique é o tiro e o Mousero faz o resto, faca (3) e primária (1). Com **Abrir a mira de novo** ligado, a mira abre de novo se o direito ainda estiver apertado. Sem o botão direito, o clique é só um clique. Segurar o esquerdo repete a cada ciclo.

| Tecla | No jogo, com o ponteiro travado |
|---|---|
| F1, F2, F3 | classe: ferrolho, semiautomática, qualquer |
| F4 | abrir a mira de novo (começa desligado) |
| F5 | liga e desliga o ciclo (começa desligado) |
| F8 | parar tudo e soltar teclas e botões |

Fora do jogo essas teclas voltam ao normal. Todas podem ser trocadas em **Movimentos, Ciclo de disparo**, e os tempos ficam no perfil da arma:

| Tempo (ms) | Ferrolho | Semiautomática | Qualquer | Faixa útil |
|---|---|---|---|---|
| Até a primeira troca (T1) | 90 | 70 | 90 | 70 a 140, nunca menos de 70 |
| Entre as trocas (T3) | 50 | 50 | 50 | 40 a 80 |
| Da arma até a mira (T5) | 400 | 250 | 400 | 200 a 500 |
| Ciclo completo | 1100 | 650 | 1100 | conforme a arma |
| Manter o clique | 30 | 30 | 30 | 25 a 45 |

Exemplo para importar: [`exemplos/ciclo-de-disparo.json`](exemplos/ciclo-de-disparo.json).

### Conflito com macros

Ciclo, cadência e macros com o mesmo gatilho não ligam juntos, porque sairia tiro duplo. Ao ligar o segundo, o Mousero bloqueia e diz qual já está ligado: na janela, o botão **Desligar o outro e iniciar** resolve; no jogo, aperte a mesma tecla de novo em até 6 s.

### Calibrar os tempos

Numa sala de treino, um tempo por vez, na ordem T1, T3, T5 e ciclo:

1. Comece no maior valor da faixa útil.
2. Faça 20 acionamentos e conte as falhas. T1: tiro que não saiu. T3: arma que não voltou. T5: mira que não abriu. Ciclo: tiro que faltou com o botão segurado.
3. Zero falhas: diminua 10 ms e repita os 20.
4. Uma falha: volte ao valor anterior. Fica o menor valor com zero falhas em 20.
5. Repita para cada classe e confira o `mousero.log`: p95 abaixo de 2 ms.

## <img src="docs/icones/catalogo.svg" width="32" align="top" alt="" hspace="6">Catálogo de scripts

O catálogo vem no programa e funciona sem internet. Ele tem duas partes:

- **Macros prontas**: 109, que você copia para as suas. São 25 para 14 jogos, 61 para o Windows e programas, 16 para sites de vídeo e emuladores e 7 de acessibilidade.
- **Modelos para jogos de tiro**: 35, reunidos em 12 linhas, uma por macro. Ligam e desligam por uma chave e agem no perfil em uso.

Busque por nome, jogo ou arma, ou escolha em **Jogos e programas** um jogo, um programa ou **Acessibilidade**. **Filtros** separa por arma, favoritos e outros.

![Catálogo: lista de macros prontas à esquerda e, à direita, o que a escolhida faz, do que precisa e como entra](docs/img/mousero-catalogo-de-modelos.png)

### Usar uma macro pronta

1. Escolha a macro. Ao lado aparecem o que ela faz, quando usar, o que não faz, do que precisa, os passos, o que ninguém testou e as fontes, com a data em que foram lidas.
2. Em **Ao adicionar**, use o atalho sugerido ou **Sem atalho**. Se um conjunto já troca sozinho para aquele programa, dá para pôr a macro nele.
3. Clique em **Adicionar às minhas macros**. Ela vira uma macro comum em **Macros**: mude o que quiser. O catálogo não muda.

**Nenhuma foi testada no jogo ou programa real.** As teclas vêm das fontes indicadas em cada item; os tempos são ponto de partida. Teste primeiro num arquivo sem importância.

O atalho vale em todos os programas, até no jogo. Num [conjunto ligado a um programa](#conjuntos-e-programas), a macro só sai de uso quando você entra no programa de outro conjunto. As que escrevem palavras digitam na janela que estiver na frente. A lista completa está em [Macros prontas](https://joaomfranklin.github.io/Mousero/macros-prontas/).

Jogo online só entra aqui se a regra lida permite a macro: hoje, Path of Exile e Guild Wars 2, com limite. Nos outros jogos, as macros são para jogar sozinho.

### Usar um modelo para jogos de tiro

1. Escolha a linha e, se houver mais de uma, a **Arma**. Ao lado aparecem o que ligar muda no perfil em uso, a regra do jogo, o que acontece, quando usar, o que o modelo não faz, como usar e, fechados, os tempos.
2. Para usar como está, ligue a chave na linha. Se o perfil já tem ajustes seus ou outro modelo ligado, a janela **Antes de ligar** diz o que será trocado e espera a sua resposta. **Não perguntar de novo** cala essa pergunta; ela volta nos três pontos do catálogo.
3. No jogo ele começa sozinho; **Como usar** diz o que segurar. A mira fixa que você já usa é mantida. Os da internet mostram **Baixar e usar**: um clique baixa e liga.
4. A mesma chave desliga, com um clique, e o perfil volta a ser o que era. **Desligar tudo** faz isso com todos. Ctrl+Z desfaz os dois, até fechar o programa.
5. Para personalizar, clique em **Duplicar** (Ctrl+D). O ícone ao lado explica o que acontece.

### Os modelos para jogos de tiro

| Nome | O que faz |
|---|---|
| Rapid fire | clica de novo, no intervalo definido, enquanto você segura o botão |
| Burst | rajadas de 5 tiros, com pausa, enquanto você segura |
| Quick switch com mira | depois do seu tiro com luneta (quickscope), troca para a faca, volta e abre a mira de novo. O quickscope em si continua sendo seu |
| Quick switch sem mira | o mesmo depois de um tiro sem luneta (no-scope), sem abrir a mira |
| Quick switch | o mesmo numa pistola lenta |
| Pump cancel | o mesmo em escopeta de bombear ou de alavanca; o duplo dá dois tiros seguidos |
| Quick melee | faca, um golpe e a arma de volta |
| Reload cancel | recarrega e troca de arma para cortar o fim da animação |
| Bunny hop | pula sem parar, em ritmo fixo |
| Crouch shot | atira e agacha. Não é drop shot, que é deitar atirando |
| Mira X | desenha um X no centro da tela |

**Jogo**: 24 modelos usam nomes de armas do Point Blank; os outros 11 servem em qualquer jogo e aparecem junto, marcados **Qualquer jogo**. O jogo diz de onde são as armas, não que os tempos foram medidos nele.

**Point Blank**: a Zepetto proíbe macros no jogo inteiro, não só em torneios. A punição prevista é suspensão de 30 dias, ou de 120 ou 240 dias com a conta zerada. Fonte: [política de penalidades](https://pointblank-latam.zepetto.com/br/member/policy/penalty), lida em 29/12/2026.

### Duplicar

**Duplicar** cria um perfil seu em **Movimentos**, com os valores do modelo e o nome "(cópia)". Ele nasce desligado e não troca o perfil em uso; **Abrir a cópia** leva até ele. Dali em diante é um perfil como os outros: renomeie, edite, ligue em **Ligado** ou exclua.

- Pode duplicar o mesmo modelo quantas vezes quiser: cada cópia tem nome próprio e não muda as outras.
- A cópia não tem vínculo com o catálogo. Quando o modelo recebe versão nova, a cópia fica como está; para ter os valores novos, duplique de novo.
- Excluir a cópia não mexe no catálogo. Ctrl+Z traz de volta, até fechar o programa.
- Menos no modelo de mira, a cópia leva a mira fixa que você já usa.

Um perfil com o modelo ligado não pode ser alterado. **Duplicar para editar**, em Movimentos, troca o modelo por uma cópia já ligada.

### Estados

Valem para os modelos com chave. Desligado, ele mostra só o que faz. O estado aparece quando há algo a dizer.

| Estado | Quer dizer |
|---|---|
| Pronto para usar | não tem tempos que mudem de arma para arma |
| Pronto, pode precisar de ajuste | funciona como está, com os tempos padrão da classe ou da sequência. Não foram medidos na sua arma e podem ser ajustados numa cópia |
| Ligado, Ligado em outro perfil | está valendo, neste perfil ou em outro |
| Atualização disponível | o modelo ligado tem versão nova no catálogo |
| Alterado fora do programa | o arquivo do perfil foi mexido por fora; não roda até **Refazer** |
| Exige versão mais nova | precisa de um Mousero mais novo |

Nenhum dos 35 modelos exige ajuste para ligar. Cada um diz quanto o mecanismo está confirmado: por mais de uma fonte, por uma só, ou ainda sem fonte.

No menu de três pontos: **Ver a sequência** mostra tempo, ação e posição, sem mexer em nada; **Manter nesta versão** impede a atualização automática; **Voltar versão** desfaz a última; **Remover** desliga o modelo ou tira o que foi baixado; os que vieram com o programa nunca saem. Com o jogo na frente e o ponteiro travado, nada muda: o pedido espera você sair.

### Ajustar os tempos

Só se quiser, ou se alguma ação falhar no jogo. Duplique o modelo, abra a cópia e, numa sala de treino:

- **Rapid fire**: use [Medir cadência](#medir-cadência). O que muda é o tempo entre os cliques.
- **Quick switch e pump cancel**: siga [Calibrar os tempos](#calibrar-os-tempos).
- **Os outros**: na cópia, os tempos de cada tecla ficam em Movimentos, Uso, **Tempos**.

### Publicar o seu catálogo

<details>
<summary><b>Formato do arquivo, selo e regras</b></summary>

É um arquivo JSON num endereço `https://`, com o mesmo formato de [`catalog.seed.json`](assets/catalog/catalog.seed.json). Cole o endereço em **Opções** e clique em **Buscar scripts**. Vazio (padrão), o Mousero não faz nenhuma requisição.

1. Copie o arquivo nativo, deixe só os seus itens e mude `id`, `version` e `generatedAt`.
2. Calcule o `sha256` de cada item: `start /wait Mousero.exe --catalogo-selar meu.json`
3. Confira: `start /wait Mousero.exe --catalogo-validar meu.json`
4. Opcional: em `gameBuild`, escreva `Nome do jogo: versão` e o item entra no filtro daquele jogo. Sem os dois-pontos, vale para qualquer jogo; em `macro`, é obrigatório. As versões antigas do Mousero aceitam o item do mesmo jeito.
5. Publique. A cada mudança, aumente a `version` do item e o `generatedAt`, e sele de novo.

| Tipo (`kind`) | Campos em `params` |
|---|---|
| `cycle` | lmbHold, t1, slotA, t3, slotB, t5, cycle, rescore |
| `burst` | shots, hold, gap, intraGap, cycle |
| `cadence` | interval (40 a 250), hold (8 a 25); opcionais: trimDy (-6 a 6), jitterPct (0 a 15) |
| `recoil` (na tela, Tiro que move a mira; nenhum nativo usa) | hold, gap, shots, tick (7 a 16 ms), amplitude, steps: um `[t, dx, dy]` por tiro |
| `movement` | keys: `k`, `holdMs`, `atMs`; opcionais: lmbHold, cycle (repete) |
| `crosshair` | arm, gapPx, thickness, color, opacity, dx, dy, enabled |
| `hybrid` | os de `recoil` mais os de `crosshair` |
| `macro` (macro pronta) | Tipo, Ligar, Gatilho, Botao, Intervalo, Segurar, Modo, Vezes, Toque e Passos; pede também o objeto `about` |

Em `steps`, `t` é o instante do passo em ms desde o primeiro tiro. O movimento começa nele e se espalha, de `tick` em `tick`, até o próximo passo ou o próximo tiro. Passo com `dy` 0 não emite nada, nem o `dx`. `cadence` e o novo `tick` pedem `minEngine` 2.5.0.

**Item `macro`**: pede `minEngine` 2.7.0, `class` "any", `weapons` ["*"] e o nome do jogo ou programa em `gameBuild`. Um Mousero anterior ao 2.0 oculta esses itens.

- `params`: `Tipo` é "passos" ou "mouse" (clique repetido). `Ligar` é só o atalho sugerido e `Gatilho` é a tecla de **Começar com**; sem tecla, "(nenhuma)". `Modo`: "Uma vez", "Enquanto segurar", "Liga/desliga", "No lugar do clique", "Ao soltar" ou "Apertar, segurar e soltar". `Toque`: "Normal", "Duplo" ou "Longo". `Vezes` vai de 1 a 9999. Campo que falta fica no padrão.
- `Passos`: até 500, cada um com `Tecla` (o nome que aparece na tela), `Acao` ("Clicar", "Pressionar", "Soltar" ou "Pausa"), `Segurar` e `Esperar` em ms (0 a 600000) e `Fase` ("Ao apertar", "Enquanto segurar" ou "Ao soltar"). Esc não é aceito. Tecla que fica apertada no fim só vale em "Liga/desliga".
- `about`: `for` ("game", "program", "platform" ou "access"), `when`, `not`, `needs`, `untested` e `process` (nome do programa no Windows, ou vazio), todos em texto. Em jogo, `online` é obrigatório.
- `about.rule`: `verdict` ("permitido", "permitido com limite" ou "sem regra encontrada"), `text`, `url` e `read` (aaaa-mm-dd). Jogo online precisa de regra que permita.
- `about.sources`: de 1 a 10 fontes, cada uma com `url` https, `proves` e `read`.

Limites: arquivo de 1 MiB, 500 itens, 256 KiB por item.

O remoto só acrescenta: os nativos nunca somem, e entre versões do mesmo `id` vale a maior. Item com campo desconhecido, valor fora da faixa ou `sha256` errado fica oculto, com o motivo no `mousero.log`. Um arquivo mais antigo que o já baixado é recusado. O item é só dado: nada dele é executado.

**Mudar o catálogo que vem no programa**: cada item é uma linha de `assets\catalog\catalog.seed.json`. Para corrigir um, edite a linha, aumente a `version`, compile e rode `Mousero.exe --test catalogo`. Os itens nativos não precisam de `sha256`.

Para trocar todas as macros prontas de uma vez há o `assets\catalog\converter.ps1`, que lê os `.json` de uma pasta de pesquisa. Compile antes, porque quem confere cada item é o próprio `Mousero.exe`:

    powershell -ExecutionPolicy Bypass -File assets\catalog\converter.ps1 -Pesquisa C:\pasta -SoConferir

Com `-SoConferir` ele só mostra o que recusaria; sem ele, regrava o catálogo. **As macros prontas que não estiverem na pasta saem do arquivo**; os 35 modelos ficam como estão. Ele recusa item sem fonte, com regra que proíbe macros, de Point Blank e de jogo online sem regra que permita. Os campos que ele lê estão na função `Converter-Item`.

</details>

## <img src="docs/icones/sensibilidade.svg" width="32" align="top" alt="" hspace="6">Medir a sensibilidade

Em Movimentos, Ajuste fino, Mais opções, preencha a **Distância conhecida**. No jogo, segure a tecla de **Medir sensibilidade**, mova a mira exatamente essa distância e solte. O eixo é o que mais andou: faça uma vez na horizontal e outra na vertical.
Mudou a sensibilidade do jogo? Meça de novo com a mesma distância: o traço antigo é reescalado sozinho.

## <img src="docs/icones/limites.svg" width="32" align="top" alt="" hspace="6">Limites

- **Sem recentralizar o cursor.** Medido no Chrome em tela cheia: `SetCursorPos` a cada 250 ms é contado como movimento da mira (recebido -240, 436 em vez de -1184, 1872). O navegador já recentraliza sozinho.
- **Escala de 125% e 150%**: o Chrome arredonda o movimento que entrega à página. Com a escala forçada por parâmetro, a diferença foi de até 0,9% em 4 s. Calibre na escala em que joga.
- Desligue "Aprimorar precisão do ponteiro" no Windows; o Mousero avisa se estiver ligado.
- As teclas numéricas saem por scancode: com Num Lock desligado, viram setas/Home/End, como num teclado real.
- Esc nunca é enviado.
- Os botões laterais do mouse também chegam ao navegador.
- Se o navegador rodar como administrador, o Mousero também precisa.

## Perguntas frequentes

**O Mousero mira sozinho ou controla o recuo?** Não. Ele repete cliques, teclas e movimentos definidos por você. Não lê a memória do jogo nem encontra alvos.

**Em quais navegadores funciona?** As macros agem em qualquer programa. Movimentos, mira na tela e o que depende do ponteiro travado reconhecem Chrome, Edge, Brave, Vivaldi, Opera e Chromium.

**Funciona no Mac, no Linux ou no celular?** Não, só no Windows.

**Uma macro não dispara. E agora?** Veja [Não funcionou?](https://joaomfranklin.github.io/Mousero/guia/#problemas), no guia.

Outras respostas estão no [site](https://joaomfranklin.github.io/Mousero/#perguntas).

## <img src="docs/icones/codigo.svg" width="32" align="top" alt="" hspace="6">Compilar

`compilar.cmd` — usa o compilador do .NET Framework 4 que já vem no Windows. Não instala nada. Gera `Mousero.exe` e `Instalador-Atualizador Mousero.exe`. O ícone vem de `icone\*.ico`, desenhado por `icone\Gerar.cs`.
Autoteste: `Mousero.exe --test` (código de saída 0 = passou; leva cerca de dois minutos). Eles abrem janelas e podem apertar teclas e mover o mouse: não use o computador enquanto rodam. Partes, que podem rodar ao mesmo tempo:

| `--test` | Confere |
|---|---|
| `macros` | macros, atalhos, toques, conjuntos e o `config.xml` |
| `motor` | movimentos, perfis e o que `arquivo` confere |
| `arquivo` | importar e exportar `.mousero` |
| `tela` | mira e avisos no jogo |
| `catalogo` | regras, sincronização e uso do catálogo |
| `cadencia` | cadência, cliques repetidos e medição |
| `desempenho` | processador, memória e objetos do Windows, com limite para cada um; quase um minuto |
| `custo` | tempo e memória de cada volta das macros e do gancho do mouse e do teclado |
| `interface [pasta ou -] [escala]` | layout das cinco áreas em 14 tamanhos e quatro escalas; lista só as falhas. Com uma pasta, grava as imagens |
| `percursos [pasta ou -]` | uso da janela por teclado e botões |

Os quatro últimos só rodam quando pedidos pelo nome; `custo` também faz parte de `macros`.

Versão nova: mude o número em `Versao.cs`, compile e publique a versão `vX.Y.Z` com três arquivos: `Mousero.zip` (com `Mousero.exe` e `LICENCA.txt` dentro), `Instalador-Atualizador Mousero.exe` (o GitHub troca o espaço por ponto) e uma cópia dele chamada `Instalador.exe`, para os links antigos. O site em `docs\` é publicado pelo GitHub Pages a cada envio à `main` e aponta sempre para a versão mais nova; ao mudar uma página, atualize a data dela em `docs\sitemap.xml`. Quem já instalou depende só do nome `Mousero.zip`, do `Mousero.exe` dentro dele e da etiqueta `vX.Y.Z`: não mude nenhum dos três.

<details>
<summary><b>O que cada arquivo faz e onde ficam os dados</b></summary>

| Arquivo | Papel |
|---|---|
| `Injecao.cs` | SendInput relativo, teclas por scancode, relógio de precisão |
| `Captura.cs` | Raw Input em janela oculta |
| `Alvo.cs` | navegador em foco, título, ponteiro travado, monitor |
| `Traco.cs` | compressão, curva a cada 4 ms, sequência de passos, relatório de desvio |
| `Reproducao.cs` | motor em thread própria: pausa, retomada e mudança enquanto toca |
| `Perfil.cs` | perfis JSON por arma |
| `Janela.cs` | janela única: áreas, faixa, barra inferior, bandeja |
| `AreaMacros.cs`, `AreaMovimentos.cs`, `AreaMira.cs`, `AreaCatalogo.cs`, `AreaOpcoes.cs` | as cinco áreas |
| `Tema.cs`, `Controles.cs`, `Textos.cs` | cores, medidas e ícones; controles; todos os textos da interface |
| `Macros.cs`, `Mira.cs` | serviços de macros e de movimentos, sem tela; conjuntos, toques, desfazer e preferências |
| `Modelo.cs` | uma macro fora do programa (arquivo, catálogo, cópia) e a conferência dela |
| `Exportar.cs` | arquivo `.mousero` e as janelas de importar e exportar |
| `Conflitos.cs` | todas as teclas num lugar só, para avisar repetidas |
| `Hud.cs` | aviso no jogo |
| `MiraNaTela.cs` | mira na tela: desenho, posição, auto-ocultar |
| `Ciclo.cs` | ciclo de disparo: tempos, travas e sequência |
| `Armados.cs` | quem está armado e com que botão; bloqueio de conflito |
| `Sensibilidade.cs` | leitura do CS2, medição no outro jogo e a janela dela |
| `Calibrador.cs` | contador de munição, medição de cadência e a janela dela |
| `Catalogo.cs` | catálogo: regras do formato, sincronização, conversão em perfil |
| `assets\catalog\catalog.seed.json` | os 144 itens nativos (35 modelos e 109 macros prontas), embutidos no exe |
| `assets\catalog\converter.ps1` | transforma a pesquisa em itens do catálogo |
| `JanelaTecla.cs` | escolher tecla: apertar ou buscar na lista |
| `instalador\Instalador.cs`, `Versao.cs` | código do `Instalador-Atualizador Mousero.exe` e número da versão |
| `Apoio.cs` | convite de doação por Pix: janela e frequência |
| `Infra.cs` | gravação segura de arquivos, log, estatística de jitter |
| `MacroMouse.cs` | início do programa, leitura do teclado, configuração e execução das macros |
| `Testes.cs`, `TesteArquivo.cs`, `TesteDesempenho.cs`, `TesteInterface.cs`, `TestePercursos.cs` | testes do motor, do arquivo `.mousero`, do peso, do layout e de uso |

Dados em `%APPDATA%\MacroMouse`: `config.xml` (macros), `mira.json` (ajustes), `interface.json` (tamanho da janela, área aberta), `catalog\` (favoritos, votos e o catálogo baixado), `profiles\` (perfis; `.bruto` é a gravação crua e `.anterior` a versão antes da última regravação), `logs\mousero.log`. Na primeira vez que a 1.2.0 abre, uma cópia do que havia vai para `copia-da-versao-anterior\`.

</details>

<details>
<summary><b>Conferência manual antes de publicar</b></summary>

- [ ] Chrome e Edge, em janela e em tela cheia: gravar, iniciar, pausar e parar tudo
- [ ] Alt+Tab no meio: pausa, solta o botão e retoma ao voltar
- [ ] Iniciar com o ponteiro solto: não injeta e mostra o motivo
- [ ] Windows em 100%, 125% e 150%: janelas legíveis e calibração refeita
- [ ] Trocar a sensibilidade do jogo, recalibrar e conferir o mesmo giro
- [ ] Depois de jogar, `mousero.log` com p95 abaixo de 2 ms
- [ ] Mira fixa: aparece no centro do jogo, em janela e em tela cheia; some no Alt+Tab e não aparece na lista dele
- [ ] F11, setas e Shift+setas movem a mira sem mover o personagem; Ctrl+Shift+F11 centraliza
- [ ] Fechar e abrir o Mousero, trocar de perfil e mudar a resolução: a posição continua
- [ ] Mira fixa com o Windows em 125% e 150%, e no segundo monitor
- [ ] 20 cliques no jogo com a mira ligada: todos chegam
- [ ] Ciclo de disparo no jogo: 20 acionamentos dão 20 tiros, sem tiro duplo e sem botão direito preso
- [ ] Cadência no jogo: 20 pulsos dão 20 tiros no contador; soltar no meio não deixa o botão preso
- [ ] Medir cadência com o contador marcado: termina em menos de 90 s e grava só com 100%
- [ ] Toque duplo, toque longo e roda disparam em um programa de verdade, e a página continua rolando
- [ ] Trocar sozinho: Alt+Tab entre dois programas muda o conjunto; a troca à mão vale até mudar de janela
- [ ] Exportar tudo, importar em outro computador e conferir macros, perfis e o que ficou sem atalho
- [ ] Mudar a cadência com o movimento tocando: vale na volta seguinte, sem tiro duplo
- [ ] Macros prontas: experimentar algumas no programa real, com um arquivo sem importância
- [ ] Soltar o botão direito no meio, 10 vezes: nunca fica preso; Alt+Tab no meio: nenhuma tecla fica apertada

</details>

## <img src="docs/icones/apoio.svg" width="32" align="top" alt="" hspace="6">Apoie o projeto

O Mousero é gratuito. Se ele te poupou tempo, um Pix de qualquer valor ajuda.

<img src="apoio.png" width="240" alt="QR Code Pix para apoiar o projeto">

<details>
<summary><b>Quando o convite de doação aparece no programa</b></summary>

**Apoiar o Mousero**, em Opções e no menu do ícone, abre o convite. Ao clicar no X, ele pode aparecer sozinho: nunca na primeira vez nem nos 10 primeiros minutos, no máximo uma vez por execução, com 72 h entre convites (7 dias depois de 3 recusas, 60 dias depois de "Já doei"). Tudo local, sem internet; a contagem fica em `apoio.json`.

O QR e o código são fixos: o programa confere os dois e, se forem trocados, a doação não aparece.

</details>

## <img src="docs/icones/licenca.svg" width="32" align="top" alt="" hspace="6">Licença

O código é público para ler, usar e adaptar de graça, com três condições: não trocar nem remover o QR Code e a chave Pix de doação em cópias distribuídas, manter esta licença e o link do repositório (dizendo que a cópia foi modificada) e não vender. O texto que vale é o de [LICENSE](LICENSE).

## Links oficiais

- Site: https://joaomfranklin.github.io/Mousero/
- Repositório: https://github.com/JoaomFranklin/Mousero
- Versões e códigos SHA-256: https://github.com/JoaomFranklin/Mousero/releases
- Problemas e sugestões: https://github.com/JoaomFranklin/Mousero/issues
