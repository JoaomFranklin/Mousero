<h1 align="center"><img src="docs/topo.svg" width="100%" alt="Mousero: macros de mouse e teclado para Windows"></h1>

<p align="center">
O <b>Mousero</b> é um programa gratuito de macros para Windows: repete cliques e teclas por atalho, com 109 macros prontas para adaptar. Uma macro é uma sequência de cliques e teclas que o computador repete por você.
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
<a href="https://joaomfranklin.github.io/Mousero/"><b>Site oficial</b></a> · <a href="#instalar">Instalar</a> · <a href="https://joaomfranklin.github.io/Mousero/guia/">Primeiros passos</a> · <a href="https://joaomfranklin.github.io/Mousero/macros-prontas/">Macros prontas</a> · <a href="manual/README.md">Manual</a> · <a href="#perguntas-frequentes">Perguntas</a> · <a href="#compilar">Compilar</a> · <a href="README.en.md">English</a>
</p>

<img src="docs/img/mousero-editor-de-macros.png" width="100%" alt="Área Macros: lista de macros à esquerda e os passos da sequência à direita">

<table>
<tr>
<td width="33%" align="center" valign="top">
<a name="macros" href="manual/README.md#macros"><img src="docs/icones/macros.svg" width="72" alt=""></a><br>
<b><a href="manual/README.md#macros">Macros</a></b><br>
Repete um clique ou aperta várias teclas em ordem. Monte passo a passo ou grave.
</td>
<td width="33%" align="center" valign="top">
<a name="catálogo-de-scripts" href="#macros-prontas"><img src="docs/icones/catalogo.svg" width="72" alt=""></a><br>
<b><a href="#macros-prontas">Macros prontas</a></b><br>
109 para o Windows, programas, sites, jogos e acessibilidade. Copie e mude o que quiser.
</td>
<td width="33%" align="center" valign="top">
<a href="manual/README.md#conjuntos-e-programas"><img src="docs/icones/janela.svg" width="72" alt=""></a><br>
<b><a href="manual/README.md#conjuntos-e-programas">Conjuntos por programa</a></b><br>
Quatro grupos de macros. O Mousero pode trocar sozinho conforme o programa aberto.
</td>
</tr>
<tr>
<td width="33%" align="center" valign="top">
<a name="movimentos" href="manual/README.md#movimentos"><img src="docs/icones/movimentos.svg" width="72" alt=""></a><br>
<b><a href="manual/README.md#movimentos">Movimentos</a></b><br>
Só em jogo no navegador: grava o quanto o mouse andou e repete, mesmo com o ponteiro travado.
</td>
<td width="33%" align="center" valign="top">
<a name="cadência" href="manual/README.md#cadência"><img src="docs/icones/cadencia.svg" width="72" alt=""></a><br>
<b><a href="manual/README.md#cadência">Cadência e ciclo</a></b><br>
Só em jogo no navegador: cliques em ritmo fixo e troca de arma depois do tiro.
</td>
<td width="33%" align="center" valign="top">
<a name="mira-fixa" href="manual/README.md#mira-fixa"><img src="docs/icones/mira.svg" width="72" alt=""></a><br>
<b><a href="manual/README.md#mira-fixa">Mira fixa</a></b><br>
X, cruz ou T no centro da tela, com cor e tamanho. No navegador ou no jogo instalado que você escolher.
</td>
</tr>
</table>

## Para quem é

Para quem repete os mesmos cliques, teclas ou atalhos no Windows e quer fazer isso com um botão, sem escrever script. Movimentos, cadência, ciclo de disparo e modelos de tiro são só para jogos abertos no navegador.

**Jogos online:** muitos proíbem macros e podem banir a conta. Leia as regras e não use onde for proibido. O Point Blank, por exemplo, [proíbe macros no jogo inteiro](https://pointblank-latam.zepetto.com/br/member/policy/penalty), não só em torneios. Veja [o que diz a regra de cada jogo](https://joaomfranklin.github.io/Mousero/regras-dos-jogos/), com a fonte e a data.

## <img src="docs/icones/baixar.svg" width="32" align="top" alt="" hspace="6">Instalar

[Baixe o `Instalador-Atualizador.Mousero.exe`](https://github.com/JoaomFranklin/Mousero/releases/latest/download/Instalador-Atualizador.Mousero.exe) e abra. Ele baixa a versão mais nova, instala e cria o ícone na área de trabalho. Para atualizar, abra o mesmo arquivo de novo ou use **Atualizar Mousero** no menu Iniciar.

Se o Windows mostrar um aviso azul (o programa não tem assinatura digital paga), clique em **Mais informações** e em **Executar assim mesmo**. Baixe só daqui: cópias de outros lugares podem ter sido alteradas.

Precisa de Windows 10 ou 11 de 64 bits. Não pede administrador: instala só para o seu usuário, em `%LOCALAPPDATA%\Programs\Mousero`. Para remover, use **Aplicativos instalados** no Windows 11 ou **Aplicativos e recursos** no 10; suas macros ficam guardadas.

Prefere sem instalar? Baixe o [Mousero.zip](https://github.com/JoaomFranklin/Mousero/releases/latest/download/Mousero.zip), extraia e abra o `Mousero.exe`.

## <img src="docs/icones/catalogo.svg" width="32" align="top" alt="" hspace="6">Macros prontas

O catálogo vem no programa e funciona sem internet:

- **109 macros prontas**, que você copia para as suas e muda como quiser: 61 para o Windows e programas, 25 para 14 jogos, 16 para sites de vídeo e emuladores e 7 de acessibilidade. [Veja a lista](https://joaomfranklin.github.io/Mousero/macros-prontas/).
- **35 modelos para jogos de tiro no navegador**, que ligam e desligam por uma chave. Não agem em jogos instalados no Windows.

**Nenhuma macro pronta foi testada no jogo ou programa real.** Os tempos são ponto de partida: teste primeiro num arquivo sem importância. Cada uma mostra os passos, do que precisa, o que não faz e as fontes.

![Catálogo: lista de macros prontas à esquerda e, à direita, o que a escolhida faz, do que precisa e como entra](docs/img/mousero-catalogo-de-modelos.png)

## Manual

Para a primeira macro, siga o [guia](https://joaomfranklin.github.io/Mousero/guia/). O [manual](manual/README.md) explica cada área e os ajustes principais:

- [Macros](manual/README.md#macros): repetir, toque duplo e longo, roda do mouse, conjuntos, importar e exportar
- [Movimentos](manual/README.md#movimentos), [cadência](manual/README.md#cadência), <a name="ciclo-de-disparo" href="manual/README.md#ciclo-de-disparo">ciclo de disparo</a>, para jogos no navegador, e [mira fixa](manual/README.md#mira-fixa), que também aparece no jogo instalado que você escolher
- [Sensibilidade igual à do CS2](manual/README.md#sensibilidade-igual-à-do-cs2) em outro jogo ([explicação no site](https://joaomfranklin.github.io/Mousero/sensibilidade-cs2/))
- [Catálogo](manual/README.md#catálogo-de-scripts): usar uma macro pronta, ligar e duplicar modelos

## <img src="docs/icones/limites.svg" width="32" align="top" alt="" hspace="6">Limites

- Só funciona no Windows 10 e 11 de 64 bits, e a interface é só em português.
- A cadência é um intervalo fixo entre cliques: não lê o recuo da arma, não corrige a mira e não reduz o espalhamento dos tiros.
- Se o programa ou o navegador estiver aberto como administrador, abra o Mousero também como administrador; ele avisa e oferece o botão.
- A tecla Esc nunca é enviada.

Os outros estão no [manual](manual/README.md#limites).

## Perguntas frequentes

**O Mousero mira sozinho ou controla o recuo?** Não. Ele repete cliques, teclas e movimentos definidos por você. Não lê a memória do jogo nem encontra alvos.

**Em quais navegadores funciona?** As macros agem em qualquer programa. Movimentos, cadência, ciclo de disparo e os 35 modelos para jogos de tiro só agem em jogo aberto no Chrome, Edge, Brave, Vivaldi, Opera ou Chromium. A mira fixa aparece neles e no jogo instalado que você escolher em Opções.

**Funciona no Mac, no Linux ou no celular?** Não, só no Windows.

**Posso usar no PB Web?** Não indicamos. O aviso no código da página do jogo diz que o dono não autoriza macros e que contas e aparelhos ligados a isso são banidos. O Mousero não tem vínculo com ele.

**O Mousero usa a internet?** O instalador consulta e baixa a versão mais nova do GitHub. O programa só busca na internet se você puser o endereço de um catálogo em **Opções**; vazio, não faz nenhuma requisição.

**Uma macro não dispara. E agora?** Veja [Não funcionou?](https://joaomfranklin.github.io/Mousero/guia/#problemas), no guia.

Outras respostas estão no [site](https://joaomfranklin.github.io/Mousero/#perguntas).

## <img src="docs/icones/codigo.svg" width="32" align="top" alt="" hspace="6">Compilar

Precisa só do Windows 10 ou 11 de 64 bits: o compilador do .NET Framework 4 já vem nele.

1. Em **Code**, **Download ZIP**, baixe o código e extraia.
2. Abra `compilar.cmd`. Na mesma pasta aparecem `Mousero.exe` e `Instalador-Atualizador Mousero.exe`. O aviso `CS0649` é normal.
3. Para testar, rode `Mousero.exe --test`. O código de saída 0 quer dizer que passou. Ele abre janelas e pode apertar teclas e mover o mouse: não use o computador enquanto ele roda.

As partes do teste, o papel de cada arquivo e como lançar uma versão estão em [Código](manual/codigo.md). Para publicar as suas macros prontas, veja [Catálogo próprio](manual/catalogo.md).

## <img src="docs/icones/apoio.svg" width="32" align="top" alt="" hspace="6">Apoie o projeto

O Mousero é gratuito. Se ele te poupou tempo, um Pix de qualquer valor ajuda.

<img src="apoio.png" width="240" alt="QR Code Pix para apoiar o projeto">

## <img src="docs/icones/licenca.svg" width="32" align="top" alt="" hspace="6">Licença

O código é público para ler, usar e adaptar de graça, com três condições: não trocar nem remover o QR Code e a chave Pix de doação em cópias distribuídas, manter esta licença e o link do repositório (dizendo que a cópia foi modificada) e não vender. O texto que vale é o de [LICENSE](LICENSE).

## Links oficiais

- Site: https://joaomfranklin.github.io/Mousero/
- Repositório: https://github.com/JoaomFranklin/Mousero
- Versões e códigos SHA-256: https://github.com/JoaomFranklin/Mousero/releases
- Problemas e sugestões: https://github.com/JoaomFranklin/Mousero/issues

Ao relatar um problema, diga a versão do Mousero, a do Windows e o que você fez.
