#!/bin/sh
# LDR CLI pelo código: precisa do Python 3.11+.
PYTHONPATH="$(dirname "$0")${PYTHONPATH:+:$PYTHONPATH}" exec python3 -m ldr "$@"
