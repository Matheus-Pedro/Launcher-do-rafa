# Carregador do Rafa: d3dcompiler_47.dll (MinGW-w64; no Windows, o mesmo com o gcc do MSYS2)
CC ?= x86_64-w64-mingw32-gcc
ifeq ($(CC),cc)
CC = x86_64-w64-mingw32-gcc
endif

d3dcompiler_47.dll: rafa_loader.c rafa_loader.def
	$(CC) -O2 -s -Wall -Wextra -Werror -shared -o $@ rafa_loader.c rafa_loader.def -static-libgcc -Wl,--kill-at -lshell32

clean:
	rm -f d3dcompiler_47.dll
