# Whiplash no Launcher do Rafa

O Whiplash (Whiplash-AMD e Whiplash-NVIDIA, forks do VIctory, GPL-3.0) não tem repositório público nem programa pronto:
sai como código-fonte num torrent. O workflow **Compilar o Whiplash** (`.github/workflows/build-whiplash.yml`) baixa
esse código, confere, compila os dois no GitHub e publica uma release para cada um:

- `whiplash-amd-v<versão>`: o `victory.exe` (placas AMD), em `whiplash-amd-win64.zip`;
- `whiplash-nvidia-v<versão>`: o `whiplash-nvidia.exe` (placas NVIDIA), em `whiplash-nvidia-win64.zip`.

Cada release leva o código-fonte usado (GPL-3.0) e o SHA256SUMS.txt. O launcher mostra as versões em VERSÕES, como os
outros ports.

## Versão nova do Whiplash
**Pelo painel (o jeito fácil):** aba WHIPLASH, cole o magnet e clique em COMPILAR E PUBLICAR. A versão é sugerida pelo
nome do torrent. Cada release leva o código-fonte e o .torrent (o backup).

**Pelo GitHub:**
1. Pegue o magnet da build nova (ex.: no Discord deles).
2. Em Actions > **Compilar o Whiplash** > Run workflow: cole o magnet em "fonte" e a versão em "versao"
   (ex.: `2026.12.05-b1`).
3. O GitHub baixa pelo torrent (confere cada peça), compila e publica. Se o torrent não tiver ninguém compartilhando, dá
   para usar um link https de um .zip com o mesmo conteúdo, junto com o SHA-256 dele.

Os arquivos `.torrent` desta pasta são os das versões já compiladas (o metadado, sem o conteúdo): guardam de onde cada
versão veio e deixam o GitHub achar os arquivos sem depender de um site de terceiros.
