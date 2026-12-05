"""Ponto de entrada do ldr.exe (PyInstaller)."""

import sys

from ldr.cli import main

if __name__ == "__main__":
    sys.exit(main())
