# Mousero

[Português](README.md) · [Website](https://joaomfranklin.github.io/Mousero/en/) · [Download](https://github.com/JoaomFranklin/Mousero/releases/latest)

**Mousero** is a free mouse and keyboard macro program for 64-bit Windows 10 and 11. It repeats clicks, sends key sequences, plays back relative mouse movement (which works in browser games that use Pointer Lock) and draws an on-screen crosshair.

The program's interface and the [full manual](README.md) are in Brazilian Portuguese.

![Mousero window: macro list on the left, sequence steps on the right](docs/img/mousero-editor-de-macros.png)

## Areas of the program

| In the program | What it is |
|---|---|
| **Macros** | Repeated clicks and key sequences, in four sets you can switch by shortcut |
| **Movimentos** (Movements) | Records and plays back relative mouse movement, one profile per weapon; also holds the click cadence and the shot cycle |
| **Mira fixa** (Fixed crosshair) | X, cross or T drawn over the browser game; clicks pass through it |
| **Catálogo** (Catalogue) | 35 built-in templates that work offline; **Duplicar** makes an editable copy |
| **Opções** (Options) | Shortcuts, in-game notice and optional online catalogue |

## Install

Download [`Instalador-Atualizador.Mousero.exe`](https://github.com/JoaomFranklin/Mousero/releases/latest/download/Instalador-Atualizador.Mousero.exe) and open it. The same file updates Mousero. It installs for your user only, without administrator rights. For a portable copy, use [`Mousero.zip`](https://github.com/JoaomFranklin/Mousero/releases/latest/download/Mousero.zip).

The files have no paid code signature, so Windows may show a warning. SHA-256 hashes are in the release notes.

## Build

Run `compilar.cmd`. It uses the .NET Framework 4 compiler that ships with Windows. Run the self-test with `Mousero.exe --test` (exit code 0 means it passed).

## Limits

- Macros work in any program. Movement, crosshair and pointer-lock features recognise Chrome, Edge, Brave, Vivaldi, Opera and Chromium.
- It does not read game memory, find targets or control weapon recoil.
- Template timings are class defaults, not measured in each game.
- Many online games forbid macros and may ban you. Do not use it where it is forbidden. PB Web, for example, states that it does not authorise macros; Mousero is not affiliated with it or recommended for it.

## Licence

The source is public and free to use and adapt under a [custom licence](LICENSE) (in Portuguese): keep the donation QR code and Pix key, keep the licence and repository link, state your changes, and do not sell it.
