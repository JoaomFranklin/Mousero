# Publicar ou mudar o catálogo

[Manual](README.md) · [Código](codigo.md)

Para quem quer oferecer as próprias macros prontas e modelos pela internet, ou mudar os que vêm no programa.

## Publicar o seu catálogo

É um arquivo JSON num endereço `https://`, com o mesmo formato de [`catalog.seed.json`](../assets/catalog/catalog.seed.json). Cole o endereço em **Opções** e clique em **Buscar scripts**. Vazio (padrão), o Mousero não faz nenhuma requisição.

1. Copie o arquivo nativo, deixe só os seus itens e mude `id`, `version` e `generatedAt`.
2. Calcule o `sha256` de cada item: `start /wait Mousero.exe --catalogo-selar meu.json`
3. Confira: `start /wait Mousero.exe --catalogo-validar meu.json`
4. Opcional: em `gameBuild`, escreva `Nome do jogo: versão` e o item entra no filtro daquele jogo. Sem os dois-pontos, vale para qualquer jogo; em `macro`, é obrigatório. As versões antigas do Mousero aceitam o item do mesmo jeito.
5. Publique. A cada mudança, aumente a `version` do item e o `generatedAt`, e sele de novo.

## Tipos de item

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

### Item `macro`

Pede `minEngine` 2.7.0, `class` "any", `weapons` ["*"] e o nome do jogo ou programa em `gameBuild`. Um Mousero anterior ao 2.0 oculta esses itens.

- `params`: `Tipo` é "passos" ou "mouse" (clique repetido). `Ligar` é só o atalho sugerido e `Gatilho` é a tecla de **Começar com**; sem tecla, "(nenhuma)". `Modo`: "Uma vez", "Enquanto segurar", "Liga/desliga", "No lugar do clique", "Ao soltar" ou "Apertar, segurar e soltar". `Toque`: "Normal", "Duplo" ou "Longo". `Vezes` vai de 1 a 9999. Campo que falta fica no padrão.
- `Passos`: até 500, cada um com `Tecla` (o nome que aparece na tela), `Acao` ("Clicar", "Pressionar", "Soltar" ou "Pausa"), `Segurar` e `Esperar` em ms (0 a 600000) e `Fase` ("Ao apertar", "Enquanto segurar" ou "Ao soltar"). Esc não é aceito. Tecla que fica apertada no fim só vale em "Liga/desliga".
- `about`: `for` ("game", "program", "platform" ou "access"), `when`, `not`, `needs`, `untested` e `process` (nome do programa no Windows, ou vazio), todos em texto. Em jogo, `online` é obrigatório.
- `about.rule`: `verdict` ("permitido", "permitido com limite" ou "sem regra encontrada"), `text`, `url` e `read` (aaaa-mm-dd). Jogo online precisa de regra que permita.
- `about.sources`: de 1 a 10 fontes, cada uma com `url` https, `proves` e `read`.

## Limites e regras

Limites: arquivo de 1 MiB, 500 itens, 256 KiB por item.

O remoto só acrescenta: os nativos nunca somem, e entre versões do mesmo `id` vale a maior. Item com campo desconhecido, valor fora da faixa ou `sha256` errado fica oculto, com o motivo no `mousero.log`. Um arquivo mais antigo que o já baixado é recusado. O item é só dado: nada dele é executado.

## Mudar o catálogo que vem no programa

Cada item é uma linha de `assets\catalog\catalog.seed.json`. Para corrigir um, edite a linha, aumente a `version`, compile e rode `Mousero.exe --test catalogo`. Os itens nativos não precisam de `sha256`.

Para trocar todas as macros prontas de uma vez há o `assets\catalog\converter.ps1`, que lê os `.json` de uma pasta de pesquisa. Compile antes, porque quem confere cada item é o próprio `Mousero.exe`:

    powershell -ExecutionPolicy Bypass -File assets\catalog\converter.ps1 -Pesquisa C:\pasta -SoConferir

Com `-SoConferir` ele só mostra o que recusaria; sem ele, regrava o catálogo. **As macros prontas que não estiverem na pasta saem do arquivo**; os 35 modelos ficam como estão. Ele recusa item sem fonte, com regra que proíbe macros, de Point Blank e de jogo online sem regra que permita. Os campos que ele lê estão na função `Converter-Item`.
