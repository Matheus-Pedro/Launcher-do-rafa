<p align="center"><img src="docs/logo-horizontal.png" alt="Launcher do Rafa" width="600"></p>

# Launcher do Rafa · NVIDIA e AMD

Launcher open-source que deixa a sua versão do port sempre atualizada, para placa **NVIDIA** ou **AMD**:

| Placa | Port | De onde vem |
|---|---|---|
| **NVIDIA** | [Victory NVIDIA](https://github.com/trustno1-coder/VIctory-NVIDIA) | releases do repositório oficial |
| **AMD** | [RAZDA4A XEN](https://github.com/crossducking/RAZDA4A-XEN) | branch `main` do repositório oficial (o XEN não tem releases) |
| **NVIDIA** | [sixmoon](https://github.com/srmooon/sixmoon) | releases do repositório oficial |
| **NVIDIA e AMD** | [cool_fox](https://github.com/DoubleGhosty/cool_fox) | releases do repositório oficial |
| **NVIDIA** (em teste) | [foxhound](https://github.com/readmet3xt-lab/foxhound) | releases do repositório oficial |
| **AMD** | [VIctory AMD, hoje jaxe](https://github.com/eikkapine/jaxe) | releases do repositório oficial |
| **NVIDIA e AMD** (em teste) | [mandy (Leonida Continued)](https://github.com/ProjectLeonida/mandy) | compilado pelo launcher (o mandy não publica o programa pronto) |
| **NVIDIA e AMD** (em teste) | [ScarlettPort](https://github.com/ZigZagBoi1/ScarlettPort) | releases do repositório oficial |
| **AMD RX 9000** (em teste) | [ReVIctory](https://github.com/ReTerryDavis/ReVIctory) | compilado pelo launcher (o ReVIctory não publica o programa pronto) |
| **AMD RDNA 3+** (em teste) | Whiplash AMD (time Whiplash, GPL-3.0) | Whiplash v2.0, compilado pelo launcher a partir dos fontes do pacote v2 (`build-whiplash-v2.yml`); a geração anterior continua em VERSÕES (veja `ports/whiplash`) |
| **NVIDIA RTX** (em teste) | Whiplash NVIDIA (time Whiplash, GPL-3.0) | Whiplash v2.0 NVIDIA best, compilado pelo launcher a partir dos fontes do pacote v2; a geração anterior continua em VERSÕES |
| **Placas sem mesh shaders: RX 580, GTX 10** (em teste) | [Old Wolf](https://github.com/bymsec/victory-rx580) | compilado pelo launcher: só o `victory.exe`, do código deles (`build-oldwolf.yml`), sem o launcher, o mod menu e o ScriptHook do zip deles |
| **AMD RX 7000 e mais novas** (em teste) | [Belobug](https://git.gtahub.st/github/Belobug--VIctory-Belobug-AMD) | compilado pelo launcher: o `victory.exe` do código deles (`build-belobug.yml`), da cópia guardada no GTA HUB (o repositório saiu do GitHub); cada release leva também um backup do repositório inteiro |
| **NVIDIA** (em teste) | [larp](https://github.com/gamingwithhomie/larp) (Community Enhanced Fork do larp da CNF) | backups das releases oficiais (`backup-larp.yml`: o pacote completo, o código-fonte e o repositório inteiro; se o GitHub deles cair, pelo espelho no Codeberg) |
| **AMD** (em teste) | [larp AMD](https://github.com/gamingwithhomie/larp) | o pacote de AMD das mesmas releases, guardado do mesmo jeito |
| **NVIDIA RTX 30+ com Resizable BAR** (em teste) | [SandBar](https://github.com/SandBar-developer/VIctory-SandBar) | compilado pelo launcher: só o `victory.exe`, do código deles (`build-sandbar.yml`), com o D3D12 Agility SDK e o FSR 3 da AMD |
| **Placas de 8 GB, NVIDIA e AMD** (em teste) | [MiniVI](https://github.com/Androtim/MiniVI) | compilado pelo launcher: só o `MiniVI.exe`, do código deles (`build-minivi.yml`, a tag mais nova a cada 6 horas), com o D3D12 Agility SDK e o FSR 3 da AMD |
| **NVIDIA RTX 20 com 6 GB e 16 GB de RAM** (em teste) | [VIctory-Turing](https://github.com/AirKyzzZ/VIctory-Turing) | compilado pelo launcher: só o `victory.exe`, do commit mais novo deles (`build-turing.yml`, a cada 12 horas: eles não têm releases), com o D3D12 Agility SDK e o FSR 3 da AMD |
| **Linux, AMD** (em teste) | [VIctory xmem](https://github.com/lobomfz/VIctory-xmem) | branch `main`, preparado no seu PC pelo `setup.sh` dele |

Você abre, ele confere o GitHub, baixa a versão nova se tiver e é só clicar em **JOGAR**.

> **Ports sem repositório oficial:** em 01/12/2026 os repositórios do Victory NVIDIA e do ScarlettPort foram bloqueados no GitHub, e o do RAZDA4A XEN saiu do ar. O launcher percebe isso sozinho, marca o port com **SÓ BACKUP** e instala pelas versões guardadas aqui (os backups abaixo).

<p align="center">
  <a href="https://github.com/RParagon/Launcher-do-rafa/releases/latest/download/LauncherDoRafa.exe"><img src="https://img.shields.io/badge/Baixar-Windows-FF2A6D?style=for-the-badge&logo=windows&logoColor=white" alt="Baixar o LauncherDoRafa.exe para Windows" height="40"></a>
  <a href="https://github.com/RParagon/Launcher-do-rafa/releases/latest/download/LauncherDoRafa-linux-x64"><img src="https://img.shields.io/badge/Baixar-Linux%20(AMD)-24D6C5?style=for-the-badge&logo=linux&logoColor=white" alt="Baixar o LauncherDoRafa-linux-x64 para Linux" height="40"></a>
  <a href="#macos-experimental"><img src="https://img.shields.io/badge/macOS-experimental-FFA45C?style=for-the-badge&logo=apple&logoColor=white" alt="macOS: experimental" height="40"></a>
  <br>
  <sub>Windows 10/11 · Linux com placa AMD (<a href="#linux-placa-amd">como usar</a>) · macOS só por um port em teste, fora do launcher (<a href="#macos-experimental">detalhes</a>) · baixa sempre a versão mais nova · <a href="https://github.com/RParagon/Launcher-do-rafa/releases">todas as versões</a></sub>
</p>

<p align="center"><img src="docs/telas/principal.png" alt="A Biblioteca do Launcher do Rafa" width="820"><br><sub>A Biblioteca: continuar jogando e todos os ports, do mais estável para o menos</sub></p>

<table align="center">
  <tr>
    <td align="center"><img src="docs/telas/port.png" alt="A tela do port" width="400"><br><sub>A tela de cada port: JOGAR, mod menu, configurar e a saúde dele</sub></td>
    <td align="center"><img src="docs/telas/configuracoes.png" alt="Configurações com preset rápido" width="400"><br><sub>As opções do port no launcher, com preset rápido</sub></td>
  </tr>
  <tr>
    <td align="center"><img src="docs/telas/saves.png" alt="Backup dos saves" width="400"><br><sub>Backup dos saves e os saves dos outros ports</sub></td>
    <td align="center"><img src="docs/telas/presente.png" alt="Download do presente por torrent" width="400"><br><sub>O presente pelo launcher ou pelo seu uTorrent</sub></td>
  </tr>
  <tr>
    <td align="center" colspan="2"><img src="docs/telas/procurado.png" alt="Alerta de procurado" width="400"><br><sub>O alerta de procurado: ajude o projeto com uma estrela no GitHub</sub></td>
  </tr>
</table>

> **Este repositório não tem nenhum arquivo do jogo.** Os ports rodam o **seu próprio dump** do build de Xbox Series (v1.0.2.1).
> O `game_scarlett_master.exe` e o resto da pasta do jogo são seus, e o launcher não baixa nem distribui esses arquivos.

## Como usar

1. Clique em **Baixar** lá em cima (ou pegue o `LauncherDoRafa.exe` na [última release](https://github.com/RParagon/Launcher-do-rafa/releases/latest)).
2. Abra. O Windows pode avisar que o editor é desconhecido: clique em "Mais informações" e depois em "Executar assim mesmo".
3. Escolha **NVIDIA** ou **AMD** na tela principal (ou **SIXMOON**, outro port para placas NVIDIA RTX). O launcher já sugere pela placa do seu PC e avisa se a escolha não bater com ela.
4. Em **PASTA DO JOGO**, escolha a pasta do seu build, a que tem o `game_scarlett_master.exe`.
   Se você escolher a pasta de cima (ex.: `F:\`), o launcher procura o build até dois níveis abaixo.
5. Ele instala o port nessa pasta e é só clicar em **JOGAR**:
   - **NVIDIA:** o `victory.exe` fica ao lado do `game_scarlett_master.exe` (a versão anterior fica como `victory.exe.bak`).
   - **AMD:** o XEN fica em `<pasta do jogo>\RAZDA4A-XEN`, sem mexer no cache, nas escolhas e na configuração dele.
   - **COOL FOX:** fica em `<pasta do jogo>\cool_fox` (o `victory.exe` dele não encosta no do Victory NVIDIA). O launcher abre o script do perfil da sua placa (`Play-VIctory*.cmd`) e guarda saves e cache em `%LOCALAPPDATA%\cool_fox`, separados do Victory NVIDIA. No CONFIGURAR: perfil, limite de FPS, resolução e escala.
   - **SIXMOON:** o `sixmoon.exe` fica em `<pasta do jogo>\sixmoon`. As principais opções do F1 dele dão para mudar no CONFIGURAR do launcher (gravadas no mesmo `sixmoon-settings.txt`) e a linha **SHADERS** pré-traduz os shaders como o F1 faz; as teclas mudam no F1, em CONTROLES. Saves, logs e cache ficam em `%LOCALAPPDATA%\sixmoon`.
   - **FOXHOUND (em teste):** fica em `<pasta do jogo>\foxhound`. O launcher abre o `Foxhound.exe` dele, e CONFIGURAR e PRÉ-COMPILAR abrem a janela de opções dele.
   - **VICTORY AMD (hoje jaxe):** fica em `<pasta do jogo>\victory-amd`. O launcher abre o `jaxe.ps1` dele (com `-NoGui` para jogar e `-Warm` para pré-compilar); saves, cache, logs e o `jaxe.ini` ficam nessa pasta. As versões de antes do nome novo (`VIctory.ps1`, `victory.ini`) continuam abrindo pela tela VERSÕES. CONFIGURAR abre a janela de opções dele.
   - **MANDY (em teste):** fica em `<pasta do jogo>\mandy`, com a estrutura do repositório dele e o `leonida.exe` compilado pelo workflow `build-mandy.yml` (sem o DLSS de imagem, que liga uma biblioteca da NVIDIA que não pode ser repassada; o Frame Generation funciona com o Streamline que o launcher baixa). O launcher abre o `scripts\play-d3d12.ps1` dele com as opções do CONFIGURAR; ele prepara os shaders que faltam antes de abrir. Saves e cache em `%LOCALAPPDATA%\Leonida\d3d12`, logs em `%LOCALAPPDATA%\Leonida\logs`. No Windows 10, baixa antes o Direct3D 12 novo da Microsoft (o `get-d3d12.ps1` dele).
   - **REVICTORY (em teste):** fica em `<pasta do jogo>\revictory`, com o `victory.exe` compilado pelo workflow `build-revictory.yml` e a pasta `fidelityfx` (as DLLs do FSR da AMD) ao lado. O launcher abre o `victory.exe run` direto com as mesmas variáveis que o launcher dele monta para cada escolha do CONFIGURAR (FSR 4 ou 3.1, geração de quadros, limite de FPS, Series S/X, mouse e teclado, ray tracing, modo seguro) e pré-compila com `shaders` e `warm --used`. Saves, cache e logs em `%LOCALAPPDATA%\revictory`, os mesmos do launcher dele. Feito para a RX 9070 XT, pede 32 GB de RAM ou mais.
   - **SCARLETTPORT:** fica em `<pasta do jogo>\scarlettport` (o `ScarlettPort.exe` e a pasta `runtime` com a engine). O launcher abre a engine direto (`ScarlettPort-Runtime.exe play ...`) com as opções do CONFIGURAR (perfil Series S/X, resolução, DLSS, geração de quadros, FPS, mouse e teclado) e pré-compila com o comando `preload` dela (nas versões antes da 0.6.0, `shaders` e `warm`). Tem mod menu, como os outros. Saves, cache, logs e as teclas (`bindings.ini`, o mesmo formato do Victory, editado em TECLAS) ficam em `%LOCALAPPDATA%\scarlett`. O Streamline da NVIDIA vai para `runtime\nvidia-sdk`, onde a engine procura.

Se a pasta não tiver o `game_scarlett_master.exe`, o launcher instala o port mesmo assim, mas avisa e não deixa jogar até você apontar a pasta certa.

## Linux (placa AMD)

No Linux o launcher mostra só o **VIctory xmem**, o único port que roda nele (os outros são programas de Windows). Ele usa um driver Mesa modificado que põe a memória do jogo direto na placa AMD, e roda o jogo pelo Wine ou pelo Proton.

1. Baixe o `LauncherDoRafa-linux-x64` na [última release](https://github.com/RParagon/Launcher-do-rafa/releases/latest), rode `chmod +x LauncherDoRafa-linux-x64` e abra.
2. Em **PASTA DO JOGO**, escolha a pasta do seu dump.
3. O launcher baixa o xmem (pelo `git`) em `~/.local/share/LauncherDoRafa/xmem` e roda o `setup.sh` dele, que compila o Mesa, o vkd3d-proton, um wineserver e o VIctory. **Na primeira vez demora bastante.** Se faltar alguma ferramenta no sistema (clang, mingw, wine...), o launcher mostra quais instalar.
4. **JOGAR** roda o `run.sh play`; **PRÉ-COMPILAR**, o `run.sh shaders` e o `warm`; **CONFIGURAR** tem as opções do README dele (console, resolução de saída, FSR 4, geração de quadros, ray tracing, pular os vídeos, preparar os pipelines antes, RAM livre, sem som). Saves, cache e logs ficam na pasta `local` dele.

A auto-atualização do launcher ainda é só no Windows: no Linux, baixe a versão nova na página de releases.

## macOS (experimental)

O launcher ainda não tem versão para Mac. Para quem quiser testar, existe um port nativo para Mac com Apple silicon: o
**[VIa (Mandy-MacOS)](https://github.com/ProjectLeonida/Mandy-MacOS)**, do ProjectLeonida, o mesmo time do mandy. Ele
roda o `.exe` do jogo pelo Rosetta 2 e desenha pelo Metal, sem Wine nem máquina virtual.

**Ainda não dá para jogar**, pelo próprio README dele (04/12/2026):

- chega ao mundo aberto, mas a uns **2 FPS**, e a partida para de 1 a 3 minutos depois;
- só foi testado num MacBook Pro M4 Pro com 24 GB;
- pede Mac com Apple silicon e **24 GB de memória ou mais**, Rosetta 2, Xcode, Homebrew e Rust;
- não tem programa pronto: você compila, e a preparação dos shaders leva **umas 16 horas** e uns 40 GB de disco.

Por isso ele ainda não entra no launcher. Quando ficar jogável, a ideia é o launcher para Mac preparar e abrir o VIa
sozinho, como faz com o VIctory xmem no Linux.

## O que ele faz

| | |
|---|---|
| **Port sempre atualizado** | A cada abertura confere a versão mais nova (NVIDIA: release do Victory; AMD: commit do `main` do XEN) e instala. |
| **Confere o download** | NVIDIA: tamanho e SHA-256, quando o GitHub informa. AMD: pelo `SHA256SUMS.txt` do XEN. |
| **Backup** | GitHub Actions guardam aqui uma cópia de cada versão (`victory-<versão>` e `xen-<commit>`). Se o GitHub oficial falhar, o launcher baixa desse backup. |
| **Atualiza a si mesmo** | Quando sai uma release `launcher-vX.Y.Z` aqui, o launcher se troca sozinho na próxima abertura. |
| **Aviso de versão nova** | Com o launcher aberto, ele confere de novo a cada 15 minutos (e quando a janela volta ao foco) e mostra um aviso no alto quando sai launcher ou port novo, com **ATUALIZAR** e **×** (depois). Não fecha nem troca nada sozinho no meio do uso. |
| **Segundo plano** | Fechar o launcher no meio do download do port ou da pré-compilação não para nada: ele fica perto do relógio do Windows (ícone LR) terminando, e sai sozinho quando acaba. Abrir o launcher de novo (ou clicar no ícone) traz a mesma janela de volta, no mesmo ponto. Um download do port parado no meio continua de onde parou na próxima vez. |
| **Atalhos** | Na primeira abertura pergunta se quer atalho na área de trabalho e no Menu Iniciar (só do seu usuário, sem administrador). Dá para mudar depois no botão ↗ lá em cima. Se você mudar o `.exe` de pasta, os atalhos são corrigidos na próxima abertura. |
| **Configurações (CONFIGURAR, na tela do port)** | **NVIDIA:** as principais opções do menu F1 do Victory (DLSS, geração de quadros, limite de FPS, perfil Series X/S, resolução, tamanho da janela, tela cheia...), gravadas no mesmo `victory-settings.txt` que o F1 usa, em `%LOCALAPPDATA%\victory` (ou `%VICTORY_HOME%`); grava só o que você mudou, então as opções avançadas do F1 são mantidas. **sixmoon:** as principais opções do F1 dele (DLSS e modelo, geração de quadros, limite de FPS, Series X/S, economizar memória, mouse na câmera, tela cheia...), no mesmo `sixmoon-settings.txt` que o F1 usa, em `%LOCALAPPDATA%\sixmoon`. **AMD:** perfil, geração de quadros, pular a abertura e as opções do Customizer do XEN, no mesmo formato do `launcher_prefs.bat` dele. Nos dois, cada mudança já fica salva e vale ao clicar em JOGAR. |
| **Teclas e mouse** | **NVIDIA:** no botão **TECLAS** (linha CONTROLE da tela do port), clique numa tecla e aperte a nova (ou clique com o mouse), adicione mais de uma por botão e ajuste a sensibilidade. Grava o `bindings.ini` do Victory só com teclas que ele aceita, porque uma linha inválida desliga o mouse e teclado inteiro. **AMD:** o XEN tem teclas fixas (sem arquivo de teclas); a tela mostra quais são, e a sensibilidade do mouse e o eixo Y ficam no CONFIGURAR. O controle funciona junto com o teclado. |
| **Pré-compilar shaders** | Na linha **SHADERS**: a mesma pré-compilação do port (NVIDIA: o "PRELOAD SHADERS" do F1; sixmoon: o "PRÉ-TRADUZIR" do F1 dele; AMD: o `warm_shaders.bat` do XEN), mostrando cada etapa com contagem, barra e tempo. Dá para esconder ou parar (o que foi feito fica guardado). Quando o port, a placa ou o driver de vídeo mudam, avisa para refazer, e o refazer só faz o que mudou. |
| **Controle** | Mostra o controle conectado e avisa quando é um que o port não lê, com a dica do Steam Input/DS4Windows. NVIDIA: lê Xbox (XInput), DualShock 4 e DualSense; com o **Mouse e teclado** ligado o Victory ignora o controle de Xbox, então ao clicar em JOGAR com um conectado o launcher desliga o mouse e teclado e liga de novo quando o controle não estiver. AMD: lê Xbox direto; PlayStation pelo Steam Input/DS4Windows. |
| **Backup dos saves** | **Saves**, no menu da esquerda: faz backup do seu progresso em zip (o launcher acha a pasta dos saves sozinho, NVIDIA ou AMD, e dá para escolher outra), escolhe onde guardar, faz backup automático ao clicar em JOGAR (guarda os 10 últimos) e restaura com o jogo fechado, guardando antes o save atual. O zip do NVIDIA tem o mesmo formato do EXPORT SAVE do F1. Em **SAVES PRONTOS** tem um save com **70% da história** para quem quer testar sem jogar desde o começo: **USAR ESTE SAVE** guarda o seu antes (aparece em BACKUPS) e troca só os saves, sem mexer nas configurações do jogo. |
| **Instalar onde quiser** | Na primeira abertura, uma tela mostra os discos do PC com o espaço livre de cada um: clique no disco (ou em OUTRA PASTA) e em **INSTALAR AQUI**. Tudo fica junto em `<disco>\Launcher do Rafa`: o próprio launcher (os atalhos passam a abrir de lá e o .exe baixado é apagado), os dados do Victory e do sixmoon (saves, configurações e o cache de shaders) e os backups dos saves. O XEN continua na pasta do jogo. Dá para mudar depois em PASTAS. |
| **Pastas** | **Pastas**, no menu da esquerda: **quanto espaço cada um ocupa** (Victory, sixmoon, XEN, backups e o launcher, com o total em GB e uma barra) e **LIMPAR CACHE** de qualquer port, mesmo o que você não usa mais; e embaixo, tudo do port escolhido num lugar só (saves, configurações, teclas, logs, cache de shaders, o port instalado, a pasta do jogo, os backups e as preferências do launcher), com o caminho, o tamanho e **ABRIR**. O launcher não move nada sozinho: são as pastas que o próprio port usa. Para pedir ajuda com um erro, é só abrir a de logs. **Espaço:** o cache de shaders do Victory e do sixmoon passa de 10 GB no disco do Windows. Em **DADOS DO PORT → MUDAR** dá para levar tudo para outro disco (o launcher move os arquivos e grava a variável `VICTORY_HOME` / `SIXMOON_HOME` que o próprio port lê, então vale até abrindo o port sem o launcher), e **LIMPAR** apaga o cache na hora (o jogo monta de novo; pré-compilar resolve). |
| **Idiomas** | Português (Brasil), English, Español e Русский. Abre no idioma do Windows (se não for um desses, em português) e dá para trocar no globo 🌐 lá em cima. |
| **"LRafa" ao abrir o jogo** | Quando a janela do jogo aparece, mostra "LRafa", o port e a versão por alguns segundos no canto de cima, com qualquer port. É uma janelinha à parte (não mexe no port, não pega o foco e o clique passa por ela). Aparece com o jogo em janela ou em tela cheia sem borda; em tela cheia exclusiva o Windows pode não mostrar. |
| **Volta quando o jogo fecha** | Depois do JOGAR o launcher não fecha: fica perto do relógio enquanto você joga (o ícone diz "jogo aberto") e a janela volta sozinha quando o jogo fecha, pronta para jogar de novo. Clique no ícone para abrir antes. No menu do ícone, **Voltar ao launcher quando o jogo fechar** desliga isso (aí ele fecha ao abrir o jogo, como antes). |
| **Torrent do presente mais rápido** | Porta fixa (47321) para receber conexões, retomar sem conferir tudo de novo e upload que se ajusta sozinho (~20% do download, entre 64 KB/s e 2 MB/s), para não lotar a internet e derrubar o download. Quem preferir o **uTorrent ou o qBittorrent**: **ABRIR NO MEU APP** abre o torrent no programa do PC (e copia a pasta), e **JÁ BAIXEI** confere pedaço por pedaço o que foi baixado; se o programa salvou numa pasta com o nome do torrent, o launcher põe os arquivos no lugar certo. |
| **Download em segundo plano** | Fechar o launcher com o Presente de Natal baixando não para o download: ele fica na bandeja do Windows, perto do relógio. Clique no ícone para ver; terminou, o launcher fecha sozinho. |
| **Não mexe no seu PC** | Não instala nem altera driver, e não grava no registro do Windows (a única exceção é a variável `VICTORY_HOME` / `SIXMOON_HOME`, só se você mudar a pasta de dados do port em PASTAS). Só grava o port na pasta do jogo, as configurações dele, as preferências do launcher em `%APPDATA%\LauncherDoRafa` e os atalhos, se você quiser. |

No jogo com o Victory (NVIDIA), **F1** abre o menu completo e **F3** o painel de estatísticas.

## Para quem mantém o repositório

### Lançar uma versão nova do launcher

Antes, anote as mudanças em **`NOVIDADES.md`**, na seção "Próxima versão" (uma por linha, em português simples). O launcher mostra isso como **"O QUE MUDOU NA vX.Y.Z"** na primeira vez que o pessoal abre a versão nova (e ao clicar no número da versão, lá em cima). O `publicar.cmd` coloca as mesmas linhas nas notas da release e depois troca "Próxima versão" pelo número publicado, abrindo uma seção nova (e manda isso para o GitHub se você estiver no `main`).

Dê dois cliques no `publicar.cmd` (ou rode `.\publicar.ps1`, ou `.\publicar.ps1 3.1.0` para escolher a versão).
Ele compila o `LauncherDoRafa.exe` no seu PC (um arquivo só, não precisa instalar .NET) e publica a release `launcher-vX.Y.Z`.
Os launchers instalados se atualizam na próxima abertura, ou pelo aviso de versão nova se estiverem abertos.

Precisa (uma vez só) do .NET SDK e do GitHub CLI logado (`gh auth login`).
O Action **Release do launcher** ficou só como reserva, manual, e gera o `.exe` sem a pasta `Extras`.

### Backups dos ports

- **Backup do Victory NVIDIA:** roda sozinho a cada 3 horas; cada backup leva o `victory.exe`, o código-fonte daquela versão (o Victory é GPL-3.0), um `SHA256SUMS.txt` e o link da release original.
- **Victory NVIDIA compilado da cópia:** o repositório foi bloqueado no GitHub e a cópia congelada em 01/12/2026 está em [git.gtahub.st](https://git.gtahub.st/github/trustno1-coder--VIctory-NVIDIA) (o autor seguiu no Darner). O `build-victory-nvidia.yml` compila o `victory.exe` da `main` dessa cópia, que tem commits depois da última release deles, e guarda o repositório inteiro num `git bundle` em cada release. Sai como versão de teste (`victory-v<data>-<commit>-test`, só em VERSÕES); rodado à mão com `estavel` = 1, vira a versão padrão.
- **Backup do cool_fox:** igual ao do sixmoon, como `coolfox-<tag>`, com o código-fonte (GPL-3.0-or-later).
- **Backup do VIctory AMD:** a cada hora, como `vamd-<tag>`, com o código-fonte (GPL-3.0) e o link da origem.
- **Backup do ScarlettPort:** a cada hora, como `scarlett-<tag>`, com o código-fonte (GPL) e o link da origem.
- **Compilação do mandy:** a cada 3 horas, se o `main` do mandy tem commit novo, o GitHub compila e publica `mandy-v<data>-<commit>`, com o código-fonte (GPL-3.0), o link da origem e a lista do que mudou.
- **Backup do sixmoon:** roda a cada 3 horas, igual ao do Victory, e guarda cada versão nova como `sixmoon-<tag>`, com o código-fonte (GPL-3.0-or-later) e o link da origem.
- **Backup do RAZDA4A XEN:** roda a cada 3 horas, confere o `main` do XEN e, se mudou, guarda a versão como `xen-<commit>`, com o código-fonte (o XEN também é GPL-3.0) e o link da origem.
- **Backup completo do código:** a cada 6 horas, o repositório inteiro de cada port (todos os branches, todas as tags e o histórico) vira um arquivo `.bundle` do git na release `codigo-<port>`. Cada bundle tem tudo dos anteriores: branch apagado na origem continua aqui, e branch reescrito guarda o que tinha antes em `refs/antigos/<data>/`. Restaurar: `git clone --mirror <arquivo>.bundle pasta.git`. Port novo no launcher entra na lista do `backup-codigo.yml`. Feito depois que o repositório do jaxe saiu do ar (04/12/2026) com o código da versão AMD mais nova fora de todos os backups (eles baixavam o código pela tag, que apontava para o branch NVIDIA).

Os quatro podem ser disparados na aba Actions ("Run workflow") e nunca viram a "latest", que fica sempre com o launcher.

### Backup das versões no seu PC

As releases deste repositório (os backups dos ports, o mod menu e as últimas versões do launcher) também ficam guardadas no seu PC, para o caso de o repositório precisar mudar de lugar ou sair do ar.

- Dê dois cliques no **`backup-versoes.cmd`**: na primeira vez ele pergunta a pasta (uns 3,5 GB hoje) e baixa tudo, com as notas de cada versão. Daí em diante, a cada `git pull` (e no fim do `publicar.cmd`) ele baixa só o que for novo, sozinho.
- Uma versão que sumir do GitHub continua guardada.
- Para publicar tudo num repositório novo: `.\restaurar-versoes.ps1 -Repo dono/repositorio`. Depois troque o repositório no `Config.cs` (LauncherOwner e LauncherRepo), no `publicar.ps1`, no `backup-versoes.ps1`, no `GITHUB_REPO` do servidor e nos links deste README.

### Compilar na sua máquina

Precisa do [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) ou mais novo.

```powershell
dotnet run --project LauncherDoRafa
```

```powershell
dotnet publish LauncherDoRafa -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o out
```

Prévia das telas em PNG, sem abrir janela (`LAUNCHERDORAFA_LANG=en|es|ru` gera em outro idioma):

```powershell
dotnet run --project Preview -- .
```

Os prints do topo deste README (`docs/telas`) saem dessa prévia, em 1470x870: `preview-library.png` → `principal.png`, `preview-ready.png` → `port.png`, `preview-settings.png` → `configuracoes.png`, `preview-saves.png` → `saves.png`, `preview-modsdl.png` → `presente.png` e `preview-starsnag.png` → `procurado.png` (com `-p:Version=X.Y.Z` o número da versão aparece no topo).

### Extras

Dois jeitos de pôr arquivos na pasta do jogo (e o `.torrent` / `magnet.txt` do presente):

- **Pelo painel (recomendado):** aba **EXTRAS** do painel. Suba os arquivos com o caminho dentro da pasta do jogo: ficam no rascunho, sem nenhum launcher ver. **PUBLICAR** manda para todo mundo: cada launcher baixa o que falta ou mudou na próxima abertura, conferindo a SHA-256, sem precisar lançar um launcher novo. Um arquivo que já estava na pasta da pessoa e não veio do launcher não é trocado.
- **Dentro do .exe:** a pasta `LauncherDoRafa\Extras` (fora do git) vai embutida no `LauncherDoRafa.exe` na hora de compilar.

### LDR CLI (testers e devs do Donnie)

A pasta [`ldr-cli/`](ldr-cli/README.md) tem o **LDR CLI**, a ferramenta de terminal para melhorar o Donnie com segurança: versões de teste lado a lado (`donnieteste-v*`, que o launcher não oferece), experimentos A/B às cegas, o veredito de cada versão nos mesmos PCs do painel, as travas antes de publicar (uma mudança por versão) e os forks da comunidade. Também é um servidor MCP para agentes (`ldr mcp`).

### Configuração opcional

Um `launcher.json` ao lado do `.exe` muda de onde ele baixa (veja `launcher.example.json`).

## Licenças

- O código deste launcher é MIT (veja [LICENSE](LICENSE)).
- O Victory NVIDIA é de [trustno1-coder](https://github.com/trustno1-coder/VIctory-NVIDIA) e o RAZDA4A XEN é de [crossducking](https://github.com/crossducking/RAZDA4A-XEN), os dois sob GPL-3.0. Os backups daqui são cópias sem alteração, publicadas junto com o código-fonte.
- Os arquivos da NVIDIA (DLSS) e da AMD (FSR) são baixados pelos próprios ports, das fontes oficiais, e não ficam neste repositório.
- A faixa "Tropa do Juvitando" usa a fonte Pricedown, de Ray Larabie ([Typodermic](https://typodermicfonts.com/pricedown/)), convertida em desenho. O arquivo da fonte não faz parte do launcher.
- Este projeto não tem relação com o desenvolvedor ou a distribuidora do jogo, nem com a NVIDIA ou a AMD.
