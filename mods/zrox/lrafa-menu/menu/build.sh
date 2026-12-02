#!/usr/bin/env sh
# Recompila o visual do LRafa Menu (menu.gfx) a partir do Menu.hx (precisa do Haxe 4). O menu.gfx vai no
# repositório, então compilar o LRafa Menu em si não precisa do Haxe. Igual ao build.sh do menu do Z-ROX.
set -eu
cd "$(dirname "$0")"
haxe -cp . -main Menu -swf menu.swf -swf-version 10 -D swf-header=1920:1080:30:000000 -D no-swf-compress \
  -D swf-script-timeout=5 --macro 'addGlobalMetadata("flash.Boot", "@:build(MenuBuild.rootFields())", false)' "$@"
# o jogo só carrega GFX de verdade (veja swf2gfx.py); o menu.swf fica só para prévias
python3 -I swf2gfx.py menu.swf menu.gfx
printf 'menu.gfx: %s bytes, header %s\n' "$(wc -c < menu.gfx | tr -d ' ')" "$(head -c 3 menu.gfx)"
