# Whiplash no Launcher do Rafa

## Whiplash v2.0 (integração nova)

O pacote v2 fornecido em 06/12/2026 contém o AMD e o NVIDIA best com código-fonte. O workflow
`build-whiplash-v2.yml` compila estes dois, sem executar o launcher de terceiros e sem usar o binário PCMM.
As fontes normalizadas e o SHA-256 são identificados em `v2-source.json`; a origem original é conferida por
`.github/scripts/whiplash_v2.py`. Os binários ficam em `whiplash-amd/v2` e `whiplash-nvidia/v2`.

As novas tags têm prefixos **whiplash-v2-amd-** e **whiplash-v2-nvidia-**: launchers antigos não recebem
pacotes com comandos incompatíveis. A integração nova reúne também as tags antigas na tela VERSÕES.
Não substituir assets nem apagar as releases antigas. O workflow de compilação só produz artifacts;
a publicação dos ports é uma etapa separada, depois de validar o launcher compatível.

O AMD v2 usa `whiplash.exe run`; o NVIDIA best usa `whiplash-nvidia.exe run`, F9 para telemetria e
F10 para configurações. Ele não oferece os antigos comandos `play` e `preload`. Ambos levam o Agility SDK
620 do pacote fornecido, com assinatura da Microsoft verificada. NVIDIA DLSS é obtido separadamente.

## Geração anterior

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
