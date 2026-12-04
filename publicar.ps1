# Publica tudo de uma vez, NO SEU PC:
#   1. pega o código mais novo do main (git pull)
#   2. compila o LauncherDoRafa.exe (com a pasta LauncherDoRafa\Extras embutida) e publica a release
#      "launcher-vX.Y.Z" no GitHub. Os launchers instalados se atualizam sozinhos.
#   3. o servidor (servidor-online) mudou desde a última versão? Faz o deploy no Easypanel (pelo webhook de deploy).
#   4. o mod menu (mods/) mudou desde o último pacote? Publica o pacote novo (workflow "Mod menu").
#   5. avisa o que mudou no canal de novidades do Discord (webhook no discord.txt, fora do git).
#
# Uso:  .\publicar.ps1                 -> próxima versão automática (ex.: 3.0.4 -> 3.0.5)
#       .\publicar.ps1 3.1.0           -> versão escolhida
#       .\publicar.ps1 -SoDeploy       -> só o deploy do servidor (sem compilar nem publicar)
#       .\publicar.ps1 -SempreDeploy   -> faz o deploy mesmo sem mudança no servidor
#       .\publicar.ps1 -Beta           -> publica a versão BETA (o visual novo) a partir do branch atual, como
#                                       "launcher-beta-vX.Y.Z" (pré-lançamento): só quem escolheu "NOVO (BETA)" em PASTAS
#                                       recebe. Não mexe no NOVIDADES, nem faz deploy nem publica o mod menu.
# Ou dê dois cliques no publicar.cmd.
#
# Precisa (uma vez só): .NET 8 SDK  e  GitHub CLI logado ("gh auth login").
# Deploy: o "Deploy Webhook" do serviço no Easypanel (serviço online > Deployments > Deploy Webhook) fica num
# deploy.txt na pasta do projeto, só com o endereço. Sem ele, na primeira vez o script pede e guarda nesse arquivo.
# Fica só no seu PC (o .gitignore deixa o deploy.txt fora do git: é uma senha).

param([string]$Versao = "", [switch]$SoDeploy, [switch]$SempreDeploy, [switch]$Beta)

# "Continue" de propósito: no Windows PowerShell 5.1, com "Stop", qualquer texto que o gh/dotnet
# escreve no stderr (ex.: "release not found", que aqui é o resultado esperado) derruba o script.
# Cada comando externo abaixo é conferido pelo $LASTEXITCODE.
$ErrorActionPreference = "Continue"
$Repo = "RParagon/Launcher-do-rafa"
$Raiz = $PSScriptRoot
$Proj = Join-Path $Raiz "LauncherDoRafa\LauncherDoRafa.csproj"
$Extras = Join-Path $Raiz "LauncherDoRafa\Extras"
$Out = Join-Path $Raiz "out"

function Falha($msg) { Write-Host ""; Write-Host "ERRO: $msg" -ForegroundColor Red; exit 1 }

# --- deploy do servidor no Easypanel (webhook no deploy.txt, fora do git; o publicar.local.txt antigo também vale)
$LocalFile = Join-Path $Raiz "deploy.txt"
$LocalFileAntigo = Join-Path $Raiz "publicar.local.txt"
$OnlineUrl = "https://automate-online.hr91bv.easypanel.host"
function Deploy {
    $hook = ""
    foreach ($f in @($LocalFile, $LocalFileAntigo)) {
        if (-not $hook -and (Test-Path $f)) { $hook = (Get-Content $f -Encoding UTF8 | ForEach-Object { $_.Trim() } | Where-Object { $_ -match '^https?://' } | Select-Object -First 1) }
    }
    if (-not $hook) {
        Write-Host ""
        Write-Host "Para o deploy automático, cole o Deploy Webhook do serviço no Easypanel" -ForegroundColor Cyan
        Write-Host "(serviço online > Deployments > Deploy Webhook). Fica só neste PC, em deploy.txt." -ForegroundColor Cyan
        $hook = (Read-Host "Deploy Webhook (Enter para pular)").Trim()
        if (-not $hook) { Write-Host "Deploy pulado: faça no Easypanel." -ForegroundColor Yellow; return }
        if ($hook -notmatch '^https?://') { Write-Host "Isso não parece um endereço. Deploy pulado." -ForegroundColor Yellow; return }
        [IO.File]::WriteAllText($LocalFile, "$hook`n")
    }
    Write-Host "Deploy do servidor no Easypanel..." -ForegroundColor Cyan
    try { Invoke-WebRequest -Uri $hook -Method Post -UseBasicParsing -TimeoutSec 60 | Out-Null }
    catch {
        try { Invoke-WebRequest -Uri $hook -Method Get -UseBasicParsing -TimeoutSec 60 | Out-Null }
        catch { Write-Host "O Easypanel não aceitou o deploy ($($_.Exception.Message)). Faça no painel, ou corrija o endereço no deploy.txt." -ForegroundColor Yellow; return }
    }
    # espera o servidor voltar (o deploy reinicia ele)
    Start-Sleep -Seconds 15
    for ($i = 0; $i -lt 24; $i++) {
        try { Invoke-WebRequest -Uri "$OnlineUrl/online" -UseBasicParsing -TimeoutSec 10 | Out-Null; Write-Host "Servidor no ar com a versão nova." -ForegroundColor Green; return }
        catch { Start-Sleep -Seconds 5 }
    }
    Write-Host "Mandei o deploy, mas o servidor ainda não respondeu. Confira no Easypanel." -ForegroundColor Yellow
}

# --- aviso no Discord (canal de novidades): o webhook fica num discord.txt na pasta do projeto, fora do git (é uma senha)
$DiscordFile = Join-Path $Raiz "discord.txt"
function AvisarDiscord([string]$versao, [string[]]$itens, [string]$link) {
    $hook = ""
    if (Test-Path $DiscordFile) { $hook = (Get-Content $DiscordFile -Encoding UTF8 | ForEach-Object { $_.Trim() } | Where-Object { $_ -match '^https://' -or $_ -eq 'nao' } | Select-Object -First 1) }
    if ($hook -eq 'nao') { return }  # escolheu não avisar
    if (-not $hook) {
        Write-Host ""
        Write-Host "Para avisar as novidades no Discord a cada versão, cole o webhook do canal de novidades" -ForegroundColor Cyan
        Write-Host "(Discord > canal > Editar canal > Integrações > Webhooks). Fica só neste PC, em discord.txt." -ForegroundColor Cyan
        $hook = (Read-Host "Webhook do Discord (Enter para pular desta vez, ""nao"" para nunca)").Trim()
        if ($hook -eq 'nao') { [IO.File]::WriteAllText($DiscordFile, "nao`n"); return }
        if ($hook -notmatch '^https://(discord|discordapp)\.com/api/webhooks/') { Write-Host "Aviso no Discord pulado." -ForegroundColor Yellow; return }
        [IO.File]::WriteAllText($DiscordFile, "$hook`n")
    }
    $texto = ($itens -join "`n")
    if ($texto.Length -gt 3900) { $texto = $texto.Substring(0, 3900) + "`n…" }
    $corpo = @{
        username = "Launcher do Rafa"
        # marca todo mundo do servidor (o webhook precisa de "allowed_mentions" para o @everyone notificar de verdade)
        content = "@everyone"
        allowed_mentions = @{ parse = @("everyone") }
        embeds = @(@{
            title = "🚀 Launcher do Rafa v$versao"
            url = $link
            description = "$texto`n`nQuem já tem o launcher recebe sozinho ao abrir."
            color = 16722541
        })
    } | ConvertTo-Json -Depth 5
    try {
        Invoke-RestMethod -Uri $hook -Method Post -ContentType "application/json; charset=utf-8" -Body ([Text.Encoding]::UTF8.GetBytes($corpo)) -TimeoutSec 30 | Out-Null
        Write-Host "Novidades avisadas no Discord." -ForegroundColor Green
    }
    catch { Write-Host "Não deu para avisar no Discord ($($_.Exception.Message)). Confira o endereço no discord.txt." -ForegroundColor Yellow }
}

if ($SoDeploy) { Deploy; exit 0 }

# --- ferramentas
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { Falha "Instale o .NET 8 SDK: https://dotnet.microsoft.com/download/dotnet/8.0" }
if (-not (Get-Command gh -ErrorAction SilentlyContinue)) { Falha "Instale o GitHub CLI: https://cli.github.com  e depois rode: gh auth login" }
gh auth status *> $null
if ($LASTEXITCODE -ne 0) { Falha "GitHub CLI não está logado. Rode: gh auth login" }

# --- o código mais novo do main (compilar uma cópia velha publicaria um launcher sem as últimas mudanças)
$PodeGit = [bool](Get-Command git -ErrorAction SilentlyContinue) -and (Test-Path (Join-Path $Raiz ".git"))
if ($PodeGit -and $Beta) {
    $branch = (git -C $Raiz rev-parse --abbrev-ref HEAD 2>$null)
    Write-Host "BETA: compilando o branch '$branch' como está (sem pegar o main)." -ForegroundColor Yellow
} elseif ($PodeGit) {
    $branch = (git -C $Raiz rev-parse --abbrev-ref HEAD 2>$null)
    if ($branch -ne "main") { Write-Host "Atenção: você está no branch '$branch', não no main." -ForegroundColor Yellow }
    else {
        Write-Host "Pegando o código mais novo do main..." -ForegroundColor Cyan
        git -C $Raiz pull -q --ff-only origin main
        if ($LASTEXITCODE -ne 0) { Falha "Não deu para atualizar o main (tem mudança local?). Rode git status e resolva antes." }
    }
}

# --- versão
if (-not $Versao -and $Beta) {
    # beta: a próxima depois da última beta; a primeira é a estável mais nova com o segundo número +1 (ex.: 3.0.50 -> 3.1.0)
    $tags = gh release list -R $Repo --limit 200 --json tagName -q ".[].tagName"
    $ultimaBeta = $tags | Where-Object { $_ -like "launcher-beta-v*" } |
        ForEach-Object { try { [version]($_ -replace "^launcher-beta-v", "") } catch { $null } } |
        Where-Object { $_ } | Sort-Object -Descending | Select-Object -First 1
    $ultimaEstavel = $tags | Where-Object { $_ -like "launcher-v*" } |
        ForEach-Object { try { [version]($_ -replace "^launcher-v", "") } catch { $null } } |
        Where-Object { $_ } | Sort-Object -Descending | Select-Object -First 1
    if ($ultimaBeta) { $Versao = "{0}.{1}.{2}" -f $ultimaBeta.Major, $ultimaBeta.Minor, ([math]::Max($ultimaBeta.Build, 0) + 1) }
    elseif ($ultimaEstavel) { $Versao = "{0}.{1}.0" -f $ultimaEstavel.Major, ($ultimaEstavel.Minor + 1) }
    else { $Versao = "3.1.0" }
}
if (-not $Versao) {
    $tags = gh release list -R $Repo --limit 200 --json tagName -q ".[].tagName"
    $ultima = $tags | Where-Object { $_ -like "launcher-v*" } |
        ForEach-Object { try { [version]($_ -replace "^launcher-v", "") } catch { $null } } |
        Where-Object { $_ } | Sort-Object -Descending | Select-Object -First 1
    # o terceiro número vai até 100: depois da 3.0.100 vem a 3.1.0 (e da 3.1.100, a 3.2.0)
    if ($ultima -and $ultima.Build -ge 100) { $Versao = "{0}.{1}.0" -f $ultima.Major, ($ultima.Minor + 1); $Anterior = "launcher-v$ultima" }
    elseif ($ultima) { $Versao = "{0}.{1}.{2}" -f $ultima.Major, $ultima.Minor, ([math]::Max($ultima.Build, 0) + 1); $Anterior = "launcher-v$ultima" }
    else { $Versao = "3.0.0" }
}
try { [version]$Versao | Out-Null } catch { Falha "Versão inválida: $Versao (use algo como 3.0.5)" }
$Tag = if ($Beta) { "launcher-beta-v$Versao" } else { "launcher-v$Versao" }

gh release view $Tag -R $Repo *> $null
if ($LASTEXITCODE -eq 0) { Falha "A release $Tag já existe. Escolha outra versão: .\publicar.ps1 X.Y.Z" }

# --- novidades (NOVIDADES.md, seção "Próxima versão"): vão nas notas da release e o launcher mostra ao atualizar
$NovidadesFile = Join-Path $Raiz "NOVIDADES.md"
$novidades = @()
if (Test-Path $NovidadesFile) {
    $dentro = $false
    foreach ($l in (Get-Content $NovidadesFile -Encoding UTF8)) {
        if ($l -match '^##\s+Próxima versão') { $dentro = $true; continue }
        if ($dentro -and $l -match '^##\s') { break }
        if ($dentro -and $l -match '^\s*-\s+') { $novidades += $l.Trim() }
    }
}

# --- extras
$arquivos = @()
if (Test-Path $Extras) { $arquivos = @(Get-ChildItem $Extras -Recurse -File) }
Write-Host ""
Write-Host "Versão:  $Tag" -ForegroundColor Cyan
if ($arquivos.Count -eq 0) {
    Write-Host "Extras:  NENHUM arquivo em LauncherDoRafa\Extras" -ForegroundColor Yellow
    $r = Read-Host "Publicar mesmo assim sem extras? (s/N)"
    if ($r -notmatch "^[sS]") { exit 1 }
} else {
    $total = ($arquivos | Measure-Object Length -Sum).Sum
    Write-Host ("Extras:  {0} arquivo(s), {1:N1} MB" -f $arquivos.Count, ($total / 1MB))
    $arquivos | ForEach-Object { Write-Host ("         - " + $_.FullName.Substring($Extras.Length + 1)) }
    if ($total -ge 1.9GB) { Falha "Os extras passam de ~1,9 GB (limite do .NET para arquivos embutidos)." }
}
Write-Host ""
if ($novidades.Count -eq 0) {
    Write-Host "Novidades: NENHUMA anotada em NOVIDADES.md (seção ""Próxima versão"")" -ForegroundColor Yellow
    Write-Host "           O launcher não vai mostrar o que mudou nesta versão." -ForegroundColor Yellow
} else {
    Write-Host "Novidades (aparecem no launcher de quem atualizar):"
    $novidades | ForEach-Object { Write-Host ("         " + $_) }
}
# --- o que mais vai junto: o servidor e o mod menu mudaram desde a última versão do launcher? (na beta, nada)
$MudouServidor = $SempreDeploy -and -not $Beta
$MudouMods = $false
if ($PodeGit -and $Anterior -and -not $Beta) {
    git -C $Raiz fetch -q --tags origin 2>$null
    git -C $Raiz rev-parse -q --verify "refs/tags/$Anterior" *> $null
    if ($LASTEXITCODE -eq 0) {
        git -C $Raiz diff --quiet $Anterior HEAD -- servidor-online
        if ($LASTEXITCODE -ne 0) { $MudouServidor = $true }
    } else { $MudouServidor = $true } # sem a tag para comparar: faz o deploy por garantia
}
# mod menu: compara com o commit do último pacote publicado (release "modmenu-...")
# (o filtro fica no PowerShell: o Windows PowerShell 5.1 tira as aspas de dentro de um jq passado ao gh)
$ultimoMods = (gh release list -R $Repo --limit 200 --json tagName,createdAt | ConvertFrom-Json |
    Where-Object { $_.tagName -like "modmenu-*" } | Sort-Object createdAt | Select-Object -Last 1).tagName
if ($PodeGit -and $ultimoMods -and -not $Beta) {
    $commitMods = gh api "repos/$Repo/git/ref/tags/$ultimoMods" -q .object.sha 2>$null
    if ($commitMods) {
        git -C $Raiz cat-file -e "$commitMods^{commit}" 2>$null
        if ($LASTEXITCODE -eq 0) { git -C $Raiz diff --quiet $commitMods HEAD -- mods .github/workflows/mod-menu.yml; if ($LASTEXITCODE -ne 0) { $MudouMods = $true } }
    }
}
Write-Host ""
Write-Host ("Servidor:  " + $(if ($MudouServidor) { "mudou -> faço o deploy no Easypanel depois de publicar" } else { "sem mudança (sem deploy)" }))
Write-Host ("Mod menu:  " + $(if ($MudouMods) { "mudou -> publico o pacote novo também" } else { "sem mudança" }))
Write-Host ""

$r = Read-Host "Compilar e publicar no GitHub? (s/N)"
if ($r -notmatch "^[sS]") { exit 1 }

# --- compilar
if (Test-Path $Out) { Remove-Item $Out -Recurse -Force }
Write-Host ""
Write-Host "Compilando..." -ForegroundColor Cyan
$Canal = if ($Beta) { "beta" } else { "" }
dotnet publish $Proj -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none -p:Version=$Versao -p:LauncherChannel=$Canal -o $Out
if ($LASTEXITCODE -ne 0) { Falha "O build falhou (veja as mensagens acima)." }

$Exe = Join-Path $Out "LauncherDoRafa.exe"
if (-not (Test-Path $Exe)) { Falha "LauncherDoRafa.exe não foi gerado." }
$tamanho = (Get-Item $Exe).Length
if ($tamanho -ge 2GB) { Falha "O .exe passou de 2 GB, limite de arquivo das releases do GitHub." }

# --- a versão de Linux (só o VIctory xmem roda nela): um arquivo só, LauncherDoRafa-linux-x64. Se falhar, só avisa:
# a release do Windows sai do mesmo jeito.
$Linux = Join-Path $Out "LauncherDoRafa-linux-x64"
$OutLinux = Join-Path $Out "linux"
Write-Host "Compilando a versão de Linux..." -ForegroundColor Cyan
dotnet publish $Proj -c Release -r linux-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none -p:Version=$Versao -p:LauncherChannel=$Canal -o $OutLinux
if ($LASTEXITCODE -eq 0 -and (Test-Path (Join-Path $OutLinux "LauncherDoRafa"))) {
    Move-Item (Join-Path $OutLinux "LauncherDoRafa") $Linux -Force
    $Extras = @($Linux)
} else {
    Write-Host "A versão de Linux não compilou: a release sai só com a do Windows." -ForegroundColor Yellow
    $Extras = @()
}

# --- publicar
$hash = (Get-FileHash $Exe -Algorithm SHA256).Hash.ToLower()
$ShaFile = Join-Path $Out "LauncherDoRafa.exe.sha256"
[IO.File]::WriteAllText($ShaFile, "$hash  LauncherDoRafa.exe`n")
$Notes = Join-Path $Out "notes.md"
$mudou = ""
if ($novidades.Count -gt 0) { $mudou = "### O que mudou`n`n" + ($novidades -join "`n") + "`n`n" }
$texto = @"
**Launcher do Rafa v$Versao$(if ($Beta) { " (BETA: visual novo)" })**

$($mudou)Baixe o ``LauncherDoRafa.exe``, coloque onde quiser e abra. Quem já tem o launcher recebe esta versão sozinho ao abrir.$(if ($Extras.Count -gt 0) { "`n`n**Linux (placa AMD, VIctory xmem):** baixe o ``LauncherDoRafa-linux-x64``, rode ``chmod +x LauncherDoRafa-linux-x64`` e abra." })

SHA-256: ``$hash``
"@
[IO.File]::WriteAllText($Notes, $texto, (New-Object Text.UTF8Encoding $false))

Write-Host ("Enviando para o GitHub ({0:N1} MB)..." -f ($tamanho / 1MB)) -ForegroundColor Cyan
if ($Beta) {
    # pré-lançamento: não vira a "latest" (a estável continua sendo a que todo mundo recebe)
    gh release create $Tag $Exe $ShaFile @Extras -R $Repo --title "Launcher do Rafa v$Versao (beta)" --notes-file $Notes --prerelease --latest=false
} else {
    gh release create $Tag $Exe $ShaFile @Extras -R $Repo --title "Launcher do Rafa v$Versao" --notes-file $Notes --latest
}
if ($LASTEXITCODE -ne 0) { Falha "Não foi possível criar a release." }

# --- NOVIDADES.md: a "Próxima versão" vira esta versão, e abre uma seção nova vazia para as próximas mudanças
if ($novidades.Count -gt 0 -and -not $Beta) {
    $data = Get-Date -Format "dd/MM/yyyy"
    $conteudo = [IO.File]::ReadAllText($NovidadesFile, [Text.Encoding]::UTF8)
    $novo = ([regex]'(?m)^## Próxima versão').Replace($conteudo, "## Próxima versão`n`n## v$Versao · $data", 1)
    [IO.File]::WriteAllText($NovidadesFile, $novo, (New-Object Text.UTF8Encoding $false))
    $branch = ""
    if (Get-Command git -ErrorAction SilentlyContinue) { $branch = (git -C $Raiz rev-parse --abbrev-ref HEAD 2>$null) }
    if ($branch -eq "main") {
        git -C $Raiz add NOVIDADES.md
        git -C $Raiz commit -m "Novidades: v$Versao publicada" -q
        git -C $Raiz push -q origin main
        if ($LASTEXITCODE -eq 0) { Write-Host "NOVIDADES.md atualizado no GitHub (v$Versao)." }
        else { Write-Host "Atualizei o NOVIDADES.md, mas não deu para enviar ao GitHub: rode git push." -ForegroundColor Yellow }
    } else {
        Write-Host "Atualizei o NOVIDADES.md (v$Versao). Faça commit e push dele no main." -ForegroundColor Yellow
    }
}

# --- Discord: o que mudou nesta versão no canal de novidades
if ($novidades.Count -gt 0 -and -not $Beta) { AvisarDiscord $Versao $novidades "https://github.com/$Repo/releases/tag/$Tag" }

# --- mod menu: o pacote novo (o workflow compila e publica; os launchers baixam sozinhos)
if ($MudouMods) {
    gh workflow run mod-menu.yml -R $Repo --ref main -f publicar=true
    if ($LASTEXITCODE -eq 0) { Write-Host "Mod menu: pacote novo sendo publicado (uns 10 minutos): https://github.com/$Repo/actions/workflows/mod-menu.yml" }
    else { Write-Host "Mod menu: não deu para disparar. Rode o workflow ""Mod menu"" com publicar no GitHub." -ForegroundColor Yellow }
}

# --- servidor
if ($MudouServidor) { Deploy }

# --- backup das versões no seu PC (se ligado pelo backup-versoes.cmd): já com a versão que acabou de sair
if (Test-Path (Join-Path $Raiz "backup.local.txt")) {
    Write-Host "Atualizando o backup das versões no seu PC..." -ForegroundColor Cyan
    & (Join-Path $Raiz "backup-versoes.ps1") -Silencioso
}

Write-Host ""
Write-Host "Pronto! Release $Tag publicada: https://github.com/$Repo/releases/tag/$Tag" -ForegroundColor Green
