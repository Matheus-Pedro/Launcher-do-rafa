# Guarda NO SEU PC uma cópia das releases deste repositório: os backups dos ports (victory-, xen-, sixmoon-, coolfox-,
# foxhound-, vamd-, scarlett-, mandy-, revictory-), o mod menu e as últimas versões do launcher. Se um dia o repositório
# precisar mudar de lugar (ou sair do ar, como aconteceu com os do Victory NVIDIA, do ScarlettPort e do XEN), está tudo
# aqui, com as notas de cada versão, e o restaurar-versoes.ps1 publica de novo no repositório novo.
#
# Cada versão vira uma pasta <tag> com os arquivos da release, o release.json (título, pré-lançamento, tamanhos) e o
# notas.md. Só baixa o que falta: da segunda vez em diante é rápido. Uma versão que sumiu do GitHub continua aqui.
#
# Uso:  dois cliques no backup-versoes.cmd   (na primeira vez pergunta a pasta e liga o backup automático)
#       .\backup-versoes.ps1 -Pasta D:\Backup  -> outra pasta (fica guardada)
#       .\backup-versoes.ps1 -Launcher 10      -> guarda as 10 últimas versões do launcher (padrão: 3)
#       .\backup-versoes.ps1 -Conferir         -> confere a SHA-256 de tudo o que já está guardado
#
# Depois de ligado, roda sozinho a cada "git pull" (o gancho .githooks\post-merge) e no fim do publicar.cmd.
# A pasta escolhida fica no backup.local.txt (só neste PC, fora do git). Precisa do GitHub CLI logado (gh auth login).

param([string]$Pasta = "", [int]$Launcher = 3, [switch]$Conferir, [switch]$Silencioso)

$ErrorActionPreference = "Continue"
$Repo = "RParagon/Launcher-do-rafa"
$Raiz = $PSScriptRoot
$Conf = Join-Path $Raiz "backup.local.txt"
$Utf8 = New-Object Text.UTF8Encoding $false

function Falha($msg) { Write-Host ""; Write-Host "ERRO: $msg" -ForegroundColor Red; exit 1 }
function Diz($msg, $cor = "Gray") { if (-not $Silencioso) { Write-Host $msg -ForegroundColor $cor } }

# --- a pasta: a escolhida antes (backup.local.txt), a passada agora, ou pergunta (na primeira vez)
if (-not $Pasta -and (Test-Path $Conf)) {
    $Pasta = (Get-Content $Conf -Encoding UTF8 | ForEach-Object { $_.Trim() } | Where-Object { $_ } | Select-Object -First 1)
}
$primeira = $false
if (-not $Pasta) {
    if ($Silencioso) { exit 0 } # o gancho do git pull: backup ainda não ligado, não faz nada
    $casa = if ($env:USERPROFILE) { $env:USERPROFILE } else { $HOME }
    $padrao = Join-Path $casa "Backup do Launcher do Rafa"
    Write-Host "Backup das versões no seu PC (uns 3,5 GB hoje, e cresce com cada versão nova)." -ForegroundColor Cyan
    $r = (Read-Host "Pasta do backup (Enter = $padrao)").Trim().Trim('"')
    $Pasta = if ($r) { $r } else { $padrao }
    $primeira = $true
}
New-Item -ItemType Directory -Force $Pasta | Out-Null
if (-not (Test-Path $Pasta)) { Falha "Não deu para criar a pasta $Pasta." }
[IO.File]::WriteAllText($Conf, "$Pasta`n", $Utf8)

# a cada "git pull" (o gancho .githooks\post-merge) o backup se atualiza sozinho
if ((git -C $Raiz config --get core.hooksPath) -ne ".githooks") {
    git -C $Raiz config core.hooksPath .githooks
    Diz "Backup automático ligado: a cada git pull (e no fim do publicar.cmd) ele baixa o que for novo." "Cyan"
}

if (-not (Get-Command gh -ErrorAction SilentlyContinue)) { Falha "Precisa do GitHub CLI (gh). Instale e rode: gh auth login" }

# --- as versões no GitHub (a API REST, página por página: cada release já vem com os arquivos, tamanhos e somas)
$ProgressPreference = "SilentlyContinue" # a barra de progresso do Invoke-WebRequest deixa o download muito lento no 5.1
$todas = @()
for ($pag = 1; $pag -le 20; $pag++) {
    $json = gh api "repos/$Repo/releases?per_page=100&page=$pag"
    if ($LASTEXITCODE -ne 0 -or -not $json) { if ($Silencioso) { exit 0 } else { Falha "Não deu para ler as releases do GitHub (sem internet, ou gh sem login)." } }
    $lote = @(($json -join "`n") | ConvertFrom-Json)
    $todas += $lote
    if ($lote.Count -lt 100) { break }
}
$todas = @($todas | Where-Object { -not $_.draft })
$ports = @($todas | Where-Object { $_.tag_name -notlike "launcher-*" })
$launchers = @($todas | Where-Object { $_.tag_name -like "launcher-v*" } | Sort-Object { [datetime]$_.published_at } -Descending | Select-Object -First ([Math]::Max(0, $Launcher)))
$escolhidas = @($ports) + @($launchers)
Diz ("{0} versões para guardar em {1}" -f $escolhidas.Count, $Pasta) "Cyan"

$novos = 0; $bytes = 0L; $erros = @()
foreach ($rel in $escolhidas) {
    $tag = $rel.tag_name
    $dir = Join-Path $Pasta $tag
    New-Item -ItemType Directory -Force $dir | Out-Null
    $baixouAqui = $false
    foreach ($a in $rel.assets) {
        $f = Join-Path $dir $a.name
        $sha = if ([string]$a.digest -like "sha256:*") { ([string]$a.digest).Substring(7).ToUpper() } else { "" }
        if ((Test-Path $f) -and (Get-Item $f).Length -eq [long]$a.size) {
            if (-not $Conferir -or -not $sha -or (Get-FileHash $f -Algorithm SHA256).Hash -eq $sha) { continue }
        }
        Diz ("  baixando {0}/{1} ({2:N1} MB)" -f $tag, $a.name, ($a.size / 1MB))
        $part = "$f.part"
        try { Invoke-WebRequest -Uri $a.browser_download_url -OutFile $part -UseBasicParsing -TimeoutSec 1800 }
        catch { }
        $ok = (Test-Path $part) -and (Get-Item $part).Length -eq [long]$a.size
        if ($ok -and $sha) { $ok = (Get-FileHash $part -Algorithm SHA256).Hash -eq $sha }
        if (-not $ok) {
            $erros += "$tag/$($a.name)"
            if (Test-Path $part) { Remove-Item $part -Force }
            continue
        }
        Move-Item $part $f -Force
        $baixouAqui = $true
        $novos++; $bytes += [long]$a.size
    }
    # as releases antigas não têm a soma de cada arquivo: confere pelo SHA256SUMS.txt da própria release
    $somas = Join-Path $dir "SHA256SUMS.txt"
    if (($Conferir -or $baixouAqui) -and (Test-Path $somas)) {
        foreach ($linha in Get-Content $somas -Encoding UTF8) {
            if ($linha -match '^([0-9a-fA-F]{64})\s+\*?(.+)$') {
                $f = Join-Path $dir $Matches[2].Trim()
                if ((Test-Path $f) -and (Get-FileHash $f -Algorithm SHA256).Hash -ne $Matches[1].ToUpper()) {
                    $erros += "$tag/$($Matches[2].Trim()) (SHA-256 não confere: apagado, baixa de novo na próxima)"
                    Remove-Item $f -Force
                }
            }
        }
    }
    [IO.File]::WriteAllText((Join-Path $dir "notas.md"), [string]$rel.body, $Utf8)
    $meta = [ordered]@{
        tag = $rel.tag_name; titulo = $rel.name; preLancamento = [bool]$rel.prerelease; publicada = $rel.published_at
        arquivos = @($rel.assets | ForEach-Object { [ordered]@{ nome = $_.name; tamanho = $_.size; sha256 = ([string]$_.digest -replace '^sha256:', '') } })
    }
    [IO.File]::WriteAllText((Join-Path $dir "release.json"), ($meta | ConvertTo-Json -Depth 5), $Utf8)
}

# as que saíram do GitHub ficam aqui (é para isso que o backup serve)
$noGitHub = @{}; foreach ($t in $todas) { $noGitHub[$t.tag_name] = $true }
$sumiram = @(Get-ChildItem $Pasta -Directory | Where-Object { (Test-Path (Join-Path $_.FullName "release.json")) -and -not $noGitHub[$_.Name] })

Diz ""
Diz ("Backup em dia: {0} arquivo(s) novo(s), {1:N1} MB." -f $novos, ($bytes / 1MB)) "Green"
if ($sumiram.Count) { Diz ("{0} versão(ões) que não estão mais no GitHub continuam guardadas aqui." -f $sumiram.Count) "Cyan" }
if ($erros.Count) {
    Write-Host ("Não deu para guardar: " + ($erros -join " · ")) -ForegroundColor Yellow
    Write-Host "Rode de novo depois (só o que faltou é baixado)." -ForegroundColor Yellow
}
if ($primeira) { Diz "Para publicar tudo num repositório novo: .\restaurar-versoes.ps1 -Repo dono/repositorio" "Cyan" }
exit 0
