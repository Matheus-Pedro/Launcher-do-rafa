# Publica num repositório (o novo, se o daqui mudar de lugar ou sair do ar) as versões guardadas pelo
# backup-versoes.ps1: cada pasta <tag> vira a release <tag>, com os mesmos arquivos, título e notas. A que já existe lá
# fica como está. Nenhuma vira a "latest", menos a versão mais nova do launcher (a que os launchers baixam).
#
# Uso:  .\restaurar-versoes.ps1 -Repo dono/repositorio
#       .\restaurar-versoes.ps1 -Repo dono/repositorio -Pasta D:\Backup   (outra pasta que a do backup.local.txt)
#       .\restaurar-versoes.ps1 -Repo dono/repositorio -Simular            (só mostra o que faria, sem publicar)
#
# Antes: o repositório novo precisa ter o código (git push do main): as tags das releases ficam no commit dele.
#
# Depois, para os launchers acharem o repositório novo, troque o "RParagon/Launcher-do-rafa" em:
#   LauncherDoRafa\Config.cs (LauncherOwner e LauncherRepo), publicar.ps1, backup-versoes.ps1 ($Repo),
#   a variável GITHUB_REPO do servidor no Easypanel, e os links do README.
# E publique uma versão nova do launcher pelo repositório antigo enquanto ele ainda existir: é ela que leva os
# launchers instalados para o novo.

param([Parameter(Mandatory = $true)][string]$Repo, [string]$Pasta = "", [switch]$Simular)

$ErrorActionPreference = "Continue"
$Raiz = $PSScriptRoot
$Conf = Join-Path $Raiz "backup.local.txt"

function Falha($msg) { Write-Host ""; Write-Host "ERRO: $msg" -ForegroundColor Red; exit 1 }

if ($Repo -notmatch '^[\w.-]+/[\w.-]+$') { Falha "O repositório é dono/nome (ex.: RParagon/Launcher-do-rafa)." }
if (-not $Pasta -and (Test-Path $Conf)) {
    $Pasta = (Get-Content $Conf -Encoding UTF8 | ForEach-Object { $_.Trim() } | Where-Object { $_ } | Select-Object -First 1)
}
if (-not $Pasta -or -not (Test-Path $Pasta)) { Falha "Não achei a pasta do backup. Rode o backup-versoes.cmd antes, ou passe -Pasta." }
if (-not (Get-Command gh -ErrorAction SilentlyContinue)) { Falha "Precisa do GitHub CLI (gh). Instale e rode: gh auth login" }

$versoes = @(Get-ChildItem $Pasta -Directory | Where-Object { Test-Path (Join-Path $_.FullName "release.json") } | ForEach-Object {
    $m = Get-Content (Join-Path $_.FullName "release.json") -Raw -Encoding UTF8 | ConvertFrom-Json
    [pscustomobject]@{ Dir = $_.FullName; Meta = $m; Data = [datetime]$m.publicada }
} | Sort-Object Data)
if (-not $versoes.Count) { Falha "A pasta $Pasta não tem nenhuma versão guardada." }

$latest = $versoes | Where-Object { $_.Meta.tag -like "launcher-v*" } | Select-Object -Last 1
Write-Host ("{0} versões guardadas. Publicar as que faltam em {1}?" -f $versoes.Count, $Repo) -ForegroundColor Cyan
if (-not $Simular -and (Read-Host "Continuar? (s/N)") -notmatch '^[sS]') { exit 1 }

$feitas = 0; $erros = @()
foreach ($v in $versoes) {
    $tag = $v.Meta.tag
    gh api "repos/$Repo/releases/tags/$tag" 2>$null | Out-Null
    if ($LASTEXITCODE -eq 0) { continue } # já existe lá
    $arquivos = @($v.Meta.arquivos | ForEach-Object { Join-Path $v.Dir $_.nome } | Where-Object { Test-Path $_ })
    $falta = @($v.Meta.arquivos | Where-Object { -not (Test-Path (Join-Path $v.Dir $_.nome)) })
    if ($falta.Count) { $erros += "$tag (faltam arquivos no backup)"; continue }
    Write-Host "  $(if ($Simular) { 'publicaria' } else { 'publicando' }) $tag ($($arquivos.Count) arquivo(s))$(if ($latest -and $v.Dir -eq $latest.Dir) { ' como a mais nova' })"
    $ghArgs = @("release", "create", $tag) + $arquivos + @("-R", $Repo, "--title", [string]$v.Meta.titulo, "--notes-file", (Join-Path $v.Dir "notas.md"))
    if ($v.Meta.preLancamento) { $ghArgs += "--prerelease" }
    $ghArgs += $(if ($latest -and $v.Dir -eq $latest.Dir) { "--latest" } else { "--latest=false" })
    if ($Simular) { $feitas++; continue }
    gh @ghArgs
    if ($LASTEXITCODE -ne 0) { $erros += $tag } else { $feitas++ }
}

Write-Host ""
Write-Host "$feitas versão(ões) $(if ($Simular) { 'seriam publicadas' } else { 'publicada(s)' }) em $Repo." -ForegroundColor Green
if ($erros.Count) { Write-Host ("Não deu: " + ($erros -join " · ") + ". Rode de novo (as que já foram ficam).") -ForegroundColor Yellow }
Write-Host "Agora troque o repositório no Config.cs, no publicar.ps1, no backup-versoes.ps1, no GITHUB_REPO do servidor e no README." -ForegroundColor Cyan
