# Mods (modo história)

- `rafa-loader/`: o **Carregador do Rafa**, um `d3dcompiler_47.dll` que fica ao lado do `.exe` do port (Victory NVIDIA,
  RAZDA4A XEN) e liga o [ScriptHook VI](https://github.com/modpapi/scripthook-vi) quando o port mapeia o jogo, sem
  mudar o port. Repassa todas as funções do `d3dcompiler_47.dll` do Windows. Detalhes no começo de `rafa_loader.c`.

O workflow **Mod menu (pacote de teste)** compila o carregador e o ScriptHook VI (com o trainer de exemplo) e deixa o
pacote como artefato do Actions, com um `LEIA-ME.txt` de como instalar.
- `shvi-trainer/`: o controle no trainer de exemplo do ScriptHook VI (`rafa_pad.hpp`, aplicado por `aplicar.py` no
  workflow): RB + seta esquerda abre e fecha, setas andam e mudam valores, A escolhe, B volta.
