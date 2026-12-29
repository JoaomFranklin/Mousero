# Mousero

[Português](README.md) · [Website](https://joaomfranklin.github.io/Mousero/en/) · [Download](https://github.com/JoaomFranklin/Mousero/releases/latest)

**Mousero** is a free mouse and keyboard macro program for 64-bit Windows 10 and 11. It repeats clicks, sends key sequences, plays back relative mouse movement (which works in browser games that use Pointer Lock) and draws an on-screen crosshair.

The program's interface and the [full manual](README.md) are in Brazilian Portuguese.

![Mousero window: macro list on the left, sequence steps on the right](docs/img/mousero-editor-de-macros.png)

## Areas of the program

| In the program | What it is |
|---|---|
| **Macros** | Repeated clicks and key sequences, repeated as many times as you set. Shortcuts can be a double tap, a long press or the mouse wheel. Four sets, switched by shortcut or by the program in use |
| **Movimentos** (Movements) | Records and plays back relative mouse movement, one profile per weapon; also holds the click cadence and the shot cycle. Changes made while it plays apply on the next round |
| **Mira fixa** (Fixed crosshair) | X, cross or T drawn over the browser game; clicks pass through it |
| **Catálogo** (Catalogue) | 109 ready-made macros for games, programs, video sites, emulators and accessibility (**Adicionar às minhas macros** copies one to yours), and 35 templates for shooting games (a switch turns one on; **Duplicar** makes an editable copy). Works offline |
| **Opções** (Options) | Shortcuts, in-game notice, import and export, and optional online catalogue |

A `.mousero` file carries macros and movement profiles: names, keys, timings and movements. It leaves out options, programs, window titles and the original movement recording. Before importing, you see what each item does.

## Install

Download [`Instalador-Atualizador.Mousero.exe`](https://github.com/JoaomFranklin/Mousero/releases/latest/download/Instalador-Atualizador.Mousero.exe) and open it. The same file updates Mousero. It installs for your user only, without administrator rights. For a portable copy, use [`Mousero.zip`](https://github.com/JoaomFranklin/Mousero/releases/latest/download/Mousero.zip).

The files have no paid code signature, so Windows may show a warning. SHA-256 hashes are in the release notes.

## Build

Run `compilar.cmd`. It uses the .NET Framework 4 compiler that ships with Windows. Run the self-test with `Mousero.exe --test` (exit code 0 means it passed). It may press keys and move the mouse, so leave the computer alone while it runs. The [Portuguese readme](README.md) lists the separate parts, the source files and the catalogue format.

## Limits

- Macros work in any program. Movement, crosshair and pointer-lock features recognise Chrome, Edge, Brave, Vivaldi, Opera and Chromium.
- It does not read game memory, find targets or control weapon recoil.
- Template timings are class defaults, not measured in each game. None of the ready-made macros was tested in the real game or program.
- Many online games forbid macros and may ban you. Do not use it where it is forbidden. Point Blank, for example, forbids macros in the whole game, not only in tournaments. [What each game’s rules say](https://joaomfranklin.github.io/Mousero/regras-dos-jogos/) (in Portuguese, with sources). PB Web, for example, states that it does not authorise macros; Mousero is not affiliated with it or recommended for it.

## Licence

The source is public and free to use and adapt under a [custom licence](LICENSE) (in Portuguese): keep the donation QR code and Pix key, keep the licence and repository link, state your changes, and do not sell it.
