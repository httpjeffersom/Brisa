# Monta e instala o Brisa para Windows.
#
#   .\montar.ps1                     monta, instala na Área de Trabalho\Brisa e abre
#   .\montar.ps1 -SemAbrir           monta e instala, sem abrir
#   .\montar.ps1 -Pacote             monta e gera dist\Brisa-<versao>-win-x64.zip
#   .\montar.ps1 -Arquitetura ambos  gera x64 e arm64 (instala a do processador atual)
#   .\montar.ps1 -Desinstalar        remove o app e o atalho do Menu Iniciar
#
# Precisa do SDK do .NET 8 (https://dotnet.microsoft.com/download/dotnet/8.0).
# O WebView2 Runtime já vem no Windows 11 e no Windows 10 atualizado.

[CmdletBinding()]
param(
    [string]$Arquitetura = "x64",
    [string]$Versao = "",
    [switch]$Pacote,
    [switch]$SemAbrir,
    [switch]$Desinstalar,
    [Parameter(ValueFromRemainingArguments = $true)]
    [string[]]$Resto
)

$ErrorActionPreference = "Stop"

# aceita também opções com prefixo duplo (--pacote, --sem-abrir, --desinstalar)
foreach ($argumento in @($Resto)) {
    if ([string]::IsNullOrWhiteSpace($argumento)) { continue }
    switch ($argumento.ToLowerInvariant()) {
        "--pacote"      { $Pacote = $true }
        "--sem-abrir"   { $SemAbrir = $true }
        "--desinstalar" { $Desinstalar = $true }
        "--ambos"       { $Arquitetura = "ambos" }
        "--arm64"       { $Arquitetura = "arm64" }
        "--x64"         { $Arquitetura = "x64" }
        default {
            if ($argumento -match '^--?arquitetura=(x64|arm64|ambos)$') {
                $Arquitetura = $Matches[1]
            } else {
                throw "Argumento desconhecido: $argumento"
            }
        }
    }
}

$AQUI = Split-Path -Parent $MyInvocation.MyCommand.Path
$PROJ = Join-Path $AQUI "windows\Brisa\Brisa.csproj"
$DIST = Join-Path $AQUI "dist"
$INSTALAR = Join-Path ([Environment]::GetFolderPath("Desktop")) "Brisa"
$ATALHO = Join-Path ([Environment]::GetFolderPath("Programs")) "Brisa.lnk"

function PararBrisa {
    Get-Process Brisa -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Milliseconds 600
}

if ($Desinstalar) {
    PararBrisa
    if (Test-Path -LiteralPath $INSTALAR) {
        Remove-Item -LiteralPath $INSTALAR -Recurse -Force
        Write-Host "Removido: $INSTALAR" -ForegroundColor Green
    }
    if (Test-Path -LiteralPath $ATALHO) {
        Remove-Item -LiteralPath $ATALHO -Force
        Write-Host "Atalho removido do Menu Iniciar." -ForegroundColor Green
    }
    Write-Host "Seus dados (conta, cookies e preferências) continuam em $env:LOCALAPPDATA\Brisa."
    Write-Host "Apague essa pasta se quiser recomeçar do zero."
    exit 0
}

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw "O SDK do .NET não foi encontrado. Instale o .NET 8 SDK e abra o terminal de novo."
}

$sdks = & dotnet --list-sdks
if (-not ($sdks -match '(^|\s)8\.')) {
    Write-Warning "Não encontrei o SDK do .NET 8. O projeto pode não compilar com outra versão."
}

if (-not (Test-Path -LiteralPath $PROJ)) {
    throw "Projeto não encontrado: $PROJ"
}

$propsVersao = @()
if (-not [string]::IsNullOrWhiteSpace($Versao)) {
    $VERSAO = $Versao.Trim().TrimStart('v', 'V')
    if ($VERSAO -notmatch '^\d+\.\d+\.\d+$') {
        throw "Versão inválida: $Versao (use o formato X.Y.Z, ex.: 1.2.1)."
    }
    $propsVersao = @(
        "-p:Version=$VERSAO"
        "-p:FileVersion=$VERSAO.0"
        "-p:AssemblyVersion=$VERSAO.0"
    )
} else {
    $VERSAO = "1.2.1"
    try {
        $xml = [xml](Get-Content -LiteralPath $PROJ -Raw)
        $valor = @($xml.Project.PropertyGroup | ForEach-Object { $_.Version } | Where-Object { $_ })[0]
        if ($valor) { $VERSAO = [string]$valor }
    } catch {
        # mantém a versão de reserva
    }
}

switch ($Arquitetura.ToLowerInvariant()) {
    "x64" { $alvos = @("x64") }
    "arm64" { $alvos = @("arm64") }
    "ambos" { $alvos = @("x64", "arm64") }
    default { throw "Arquitetura inválida: $Arquitetura (use x64, arm64 ou ambos)." }
}

New-Item -ItemType Directory -Path $DIST -Force | Out-Null
$publicados = @()

foreach ($alvo in $alvos) {
    $rid = "win-$alvo"
    $pasta = Join-Path $DIST "Brisa-$VERSAO-$rid"
    if (Test-Path -LiteralPath $pasta) {
        Remove-Item -LiteralPath $pasta -Recurse -Force
    }

    Write-Host ""
    Write-Host "Montando o Brisa $VERSAO para $rid..." -ForegroundColor Cyan
    & dotnet publish $PROJ -c Release -r $rid --self-contained true `
        -p:DebugType=None -p:DebugSymbols=false @propsVersao -o $pasta
    if ($LASTEXITCODE -ne 0) {
        throw "A compilação falhou para $rid."
    }

    $publicados += [pscustomobject]@{
        Arquitetura = $alvo
        Rid = $rid
        Pasta = $pasta
    }
}

if ($Pacote) {
    foreach ($item in $publicados) {
        $zip = Join-Path $DIST "Brisa-$VERSAO-$($item.Rid).zip"
        if (Test-Path -LiteralPath $zip) {
            Remove-Item -LiteralPath $zip -Force
        }
        Write-Host "Compactando $($item.Rid)..." -ForegroundColor Cyan
        Compress-Archive -Path $item.Pasta -DestinationPath $zip -CompressionLevel Optimal
        Write-Host "Pacote: $zip" -ForegroundColor Green
    }
    exit 0
}

# instala a versão do processador atual (ou a única que foi montada)
$nativo = if ($env:PROCESSOR_ARCHITECTURE -eq "ARM64") { "arm64" } else { "x64" }
$escolhido = $publicados | Where-Object { $_.Arquitetura -eq $nativo } | Select-Object -First 1
if (-not $escolhido) {
    $escolhido = $publicados | Select-Object -First 1
}

PararBrisa
if (Test-Path -LiteralPath $INSTALAR) {
    Remove-Item -LiteralPath $INSTALAR -Recurse -Force
}
New-Item -ItemType Directory -Path $INSTALAR -Force | Out-Null
Copy-Item -Path (Join-Path $escolhido.Pasta "*") -Destination $INSTALAR -Recurse -Force

$exe = Join-Path $INSTALAR "Brisa.exe"
if (-not (Test-Path -LiteralPath $exe)) {
    throw "O executável não foi gerado como esperado: $exe"
}

# atalho no Menu Iniciar
try {
    $wsh = New-Object -ComObject WScript.Shell
    $lnk = $wsh.CreateShortcut($ATALHO)
    $lnk.TargetPath = $exe
    $lnk.WorkingDirectory = $INSTALAR
    $lnk.IconLocation = "$exe,0"
    $lnk.Description = "Brisa - um jeito calmo de assistir YouTube"
    $lnk.Save()
    Write-Host "Atalho criado no Menu Iniciar." -ForegroundColor Green
} catch {
    Write-Warning "Não foi possível criar o atalho no Menu Iniciar: $($_.Exception.Message)"
}

Write-Host "Instalado: $INSTALAR" -ForegroundColor Green

if (-not $SemAbrir) {
    Start-Process -FilePath $exe -WorkingDirectory $INSTALAR
}
