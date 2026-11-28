<p align="center"><img src="docs/logo-horizontal.png" alt="Launcher do Rafa" width="600"></p>

# Launcher do Rafa · Victory NVIDIA

Launcher open-source que deixa o [Victory NVIDIA](https://github.com/trustno1-coder/VIctory-NVIDIA) sempre na última versão.
Você abre, ele confere o GitHub, baixa o `victory.exe` novo se tiver e é só clicar em **JOGAR**.

> **Este repositório não tem nenhum arquivo do jogo.** O Victory roda o **seu próprio dump** do build de Xbox Series (v1.0.2.1).
> O `game_scarlett_master.exe` e o resto da pasta do jogo são seus, e o launcher não baixa nem distribui esses arquivos.

## Como usar

1. Baixe o `LauncherDoRafa.exe` na [última release](https://github.com/RParagon/Launcher-do-rafa/releases/latest).
2. Abra. O Windows pode avisar que o editor é desconhecido: clique em "Mais informações" e depois em "Executar assim mesmo".
3. Em **PASTA DO JOGO**, escolha a pasta do seu build, a que tem o `game_scarlett_master.exe`.
   Se você escolher a pasta de cima (ex.: `F:\`), o launcher procura o build até dois níveis abaixo.
4. Ele baixa o `victory.exe` para essa pasta, ao lado do `game_scarlett_master.exe`. Clique em **JOGAR**.

Se a pasta não tiver o `game_scarlett_master.exe`, o launcher instala o Victory mesmo assim, mas avisa e não deixa jogar até você apontar a pasta certa.

## O que ele faz

| | |
|---|---|
| **Victory sempre atualizado** | A cada abertura confere a release mais nova do Victory NVIDIA e instala. A versão anterior fica como `victory.exe.bak`. |
| **Confere o download** | Tamanho e SHA-256, quando o GitHub informa. |
| **Backup** | Um GitHub Action guarda uma cópia de cada release do Victory aqui, como release `victory-<versão>`. Se o GitHub oficial falhar, o launcher baixa desse backup. |
| **Atualiza a si mesmo** | Quando sai uma release `launcher-vX.Y.Z` aqui, o launcher se troca sozinho na próxima abertura. |
| **Aviso de versão nova** | Com o launcher aberto, ele confere de novo a cada 15 minutos (e quando a janela volta ao foco) e mostra um aviso no alto quando sai launcher ou Victory novo, com **ATUALIZAR** e **×** (depois). Não fecha nem troca nada sozinho no meio do uso. |
| **Atalhos** | Na primeira abertura pergunta se quer atalho na área de trabalho e no Menu Iniciar (só do seu usuário, sem administrador). Dá para mudar depois no botão ↗ lá em cima. Se você mudar o `.exe` de pasta, os atalhos são corrigidos na próxima abertura. |
| **Configurações (⚙ ou F1)** | As principais opções do menu F1 do Victory (DLSS, geração de quadros, limite de FPS, perfil Series X/S, resolução, tela cheia...). Cada mudança já fica salva (não tem botão de salvar) e vale ao clicar em JOGAR. Ele grava no mesmo `victory-settings.txt` que o F1 usa, em `%LOCALAPPDATA%\victory` (ou `%VICTORY_HOME%`), e grava só o que você mudou, então as opções avançadas que você mudou no F1 são mantidas. |
| **Teclas e mouse** | Em ⚙ → **TECLAS E MOUSE**: clique numa tecla e aperte a nova (ou clique com o mouse), adicione mais de uma por botão e ajuste a sensibilidade. Grava o `bindings.ini` do Victory (na mesma pasta das configurações) só com teclas que ele aceita, porque uma linha inválida desliga o mouse e teclado inteiro. |
| **Tamanho da janela** | Em ⚙: limita a janela do jogo (1280x720 até 3840x2160, ou automático). Não muda a resolução em que o jogo renderiza, que fica nas opções de resolução do Series X/S. |
| **Idiomas** | Português (Brasil), English, Español e Русский. Abre no idioma do Windows (se não for um desses, em português) e dá para trocar no globo 🌐 lá em cima. |
| **Pré-compilar shaders** | Botão ⚡ **PRÉ-COMPILAR** na tela principal: faz a mesma pré-compilação do "PRELOAD SHADERS" do F1 (traduz os shaders, monta os pipelines das partidas anteriores e guarda na biblioteca), com as configurações do jogo, mostrando cada etapa com contagem, barra e tempo. Dá para esconder ou parar (o que foi feito fica guardado). Mostra se já foi feito com a versão instalada do Victory. |
| **Controle** | Mostra na tela principal o controle conectado (Xbox/XInput, DualShock 4, DualSense) e avisa quando é um que o Victory não lê (Switch, DualShock 3, genéricos), com a dica do Steam Input/DS4Windows. Com o **Mouse e teclado** ligado o Victory ignora o controle de Xbox: ao clicar em JOGAR com um conectado, o launcher desliga o mouse e teclado e liga de novo quando o controle não estiver. |

Dentro do jogo continuam valendo os atalhos do Victory: **F1** abre o menu completo e **F3** o painel de estatísticas.

## Para quem mantém o repositório

### Lançar uma versão nova do launcher

```powershell
git tag launcher-v3.0.1
git push origin launcher-v3.0.1
```

O Action **Release do launcher** compila o `LauncherDoRafa.exe` (um arquivo só, não precisa instalar .NET) e publica a release.
Os launchers instalados se atualizam na próxima abertura.

### Backup do Victory

O Action **Backup do Victory NVIDIA** roda sozinho a cada 3 horas e pode ser disparado na aba Actions ("Run workflow").
Cada backup leva o `victory.exe`, o código-fonte daquela versão (o Victory é GPL-3.0), um `SHA256SUMS.txt` e o link da release original.
Os backups nunca viram a "latest", que fica sempre com o launcher.

### Compilar na sua máquina

Precisa do [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
dotnet run --project LauncherDoRafa
```

```powershell
dotnet publish LauncherDoRafa -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o out
```

Prévia das telas em PNG, sem abrir janela:

```powershell
dotnet run --project Preview -- .
```

### Configuração opcional

Um `launcher.json` ao lado do `.exe` muda de onde ele baixa (veja `launcher.example.json`).

## Licenças

- O código deste launcher é MIT (veja [LICENSE](LICENSE)).
- O Victory NVIDIA é de [trustno1-coder](https://github.com/trustno1-coder/VIctory-NVIDIA), sob GPL-3.0. Os backups daqui são cópias sem alteração, publicadas junto com o código-fonte.
- Os arquivos da NVIDIA (DLSS) e da AMD (FSR) são baixados pelo próprio Victory, das fontes oficiais, e não ficam neste repositório.
- A faixa "Tropa do Juvitando" usa a fonte Pricedown, de Ray Larabie ([Typodermic](https://typodermicfonts.com/pricedown/)), convertida em desenho. O arquivo da fonte não faz parte do launcher.
- Este projeto não tem relação com o desenvolvedor ou a distribuidora do jogo, nem com a NVIDIA.
