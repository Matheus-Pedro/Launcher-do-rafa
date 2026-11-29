# Compila o LauncherDoRafa.exe NO SEU PC (com a pasta LauncherDoRafa\Extras embutida)
# e publica como release "launcher-vX.Y.Z" no GitHub. Os launchers instalados se atualizam sozinhos.
#
# Uso:  .\publicar.ps1            -> próxima versão automática (ex.: 3.0.4 -> 3.0.5)
#       .\publicar.ps1 3.1.0      -> versão escolhida
# Ou dê dois cliques no publicar.cmd.
#
# Precisa (uma vez só): .NET 8 SDK  e  GitHub CLI logado ("gh auth login").

param([string]$Versao = "")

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

# --- ferramentas
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { Falha "Instale o .NET 8 SDK: https://dotnet.microsoft.com/download/dotnet/8.0" }
if (-not (Get-Command gh -ErrorAction SilentlyContinue)) { Falha "Instale o GitHub CLI: https://cli.github.com  e depois rode: gh auth login" }
gh auth status *> $null
if ($LASTEXITCODE -ne 0) { Falha "GitHub CLI não está logado. Rode: gh auth login" }

# --- versão
if (-not $Versao) {
    $tags = gh release list -R $Repo --limit 200 --json tagName -q ".[].tagName"
    $ultima = $tags | Where-Object { $_ -like "launcher-v*" } |
        ForEach-Object { try { [version]($_ -replace "^launcher-v", "") } catch { $null } } |
        Where-Object { $_ } | Sort-Object -Descending | Select-Object -First 1
    if ($ultima) { $Versao = "{0}.{1}.{2}" -f $ultima.Major, $ultima.Minor, ([math]::Max($ultima.Build, 0) + 1) }
    else { $Versao = "3.0.0" }
}
try { [version]$Versao | Out-Null } catch { Falha "Versão inválida: $Versao (use algo como 3.0.5)" }
$Tag = "launcher-v$Versao"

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
$r = Read-Host "Compilar e publicar no GitHub? (s/N)"
if ($r -notmatch "^[sS]") { exit 1 }

# --- compilar
if (Test-Path $Out) { Remove-Item $Out -Recurse -Force }
Write-Host ""
Write-Host "Compilando..." -ForegroundColor Cyan
dotnet publish $Proj -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none -p:Version=$Versao -o $Out
if ($LASTEXITCODE -ne 0) { Falha "O build falhou (veja as mensagens acima)." }

$Exe = Join-Path $Out "LauncherDoRafa.exe"
if (-not (Test-Path $Exe)) { Falha "LauncherDoRafa.exe não foi gerado." }
$tamanho = (Get-Item $Exe).Length
if ($tamanho -ge 2GB) { Falha "O .exe passou de 2 GB, limite de arquivo das releases do GitHub." }

# --- publicar
$hash = (Get-FileHash $Exe -Algorithm SHA256).Hash.ToLower()
$ShaFile = Join-Path $Out "LauncherDoRafa.exe.sha256"
[IO.File]::WriteAllText($ShaFile, "$hash  LauncherDoRafa.exe`n")
$Notes = Join-Path $Out "notes.md"
$mudou = ""
if ($novidades.Count -gt 0) { $mudou = "### O que mudou`n`n" + ($novidades -join "`n") + "`n`n" }
$texto = @"
**Launcher do Rafa v$Versao**

$($mudou)Baixe o ``LauncherDoRafa.exe``, coloque onde quiser e abra. Quem já tem o launcher recebe esta versão sozinho ao abrir.

SHA-256: ``$hash``
"@
[IO.File]::WriteAllText($Notes, $texto, (New-Object Text.UTF8Encoding $false))

Write-Host ("Enviando para o GitHub ({0:N1} MB)..." -f ($tamanho / 1MB)) -ForegroundColor Cyan
gh release create $Tag $Exe $ShaFile -R $Repo --title "Launcher do Rafa v$Versao" --notes-file $Notes --latest
if ($LASTEXITCODE -ne 0) { Falha "Não foi possível criar a release." }

# --- NOVIDADES.md: a "Próxima versão" vira esta versão, e abre uma seção nova vazia para as próximas mudanças
if ($novidades.Count -gt 0) {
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

Write-Host ""
Write-Host "Pronto! Release $Tag publicada: https://github.com/$Repo/releases/tag/$Tag" -ForegroundColor Green
