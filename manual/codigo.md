# Código do Mousero

[Início do repositório](../README.md) · [Manual](README.md) · [Catálogo próprio](catalogo.md)

C# com Windows Forms, sem dependências para baixar.

## Compilar

Rode `compilar.cmd`, no Windows 10 ou 11 de 64 bits. Ele usa o compilador do .NET Framework 4 que já vem no Windows e não instala nada. Gera `Mousero.exe` e `Instalador-Atualizador Mousero.exe`. O aviso `CS0649` é normal. O ícone vem de `icone\*.ico`, desenhado por `icone\Gerar.cs`.

## Testar

Rode `Mousero.exe --test` (código de saída 0 = passou). Ele abre janelas e pode apertar teclas e mover o mouse: não use o computador enquanto ele roda. As partes podem rodar ao mesmo tempo:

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

## O que cada arquivo faz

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

## Onde ficam os dados

Dados em `%APPDATA%\MacroMouse`: `config.xml` (macros), `mira.json` (ajustes), `interface.json` (tamanho da janela, área aberta), `catalog\` (favoritos, votos e o catálogo baixado), `profiles\` (perfis; `.bruto` é a gravação crua e `.anterior` a versão antes da última regravação), `logs\mousero.log`. Ao vir de uma versão anterior à 1.2.0, uma cópia do que havia vai para `copia-da-versao-anterior\`.

## Lançar uma versão

Mude o número em `Versao.cs`, compile e publique a versão `vX.Y.Z` com três arquivos: `Mousero.zip` (com `Mousero.exe` e `LICENCA.txt` dentro), `Instalador-Atualizador Mousero.exe` (o GitHub troca o espaço por ponto) e uma cópia dele chamada `Instalador.exe`, para os links antigos. O site em `docs\` é publicado pelo GitHub Pages a cada envio à `main` e aponta sempre para a versão mais nova; ao mudar uma página, atualize a data dela em `docs\sitemap.xml`. Quem já instalou depende só do nome `Mousero.zip`, do `Mousero.exe` dentro dele e da etiqueta `vX.Y.Z`: não mude nenhum dos três.

### Conferência manual antes de publicar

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
