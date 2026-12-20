# Testar PR: baixa o .exe de teste da Prévia de um PR e abre (FLUXO-01 PR 2).
# Só mexe na pasta %LOCALAPPDATA%\CasillasTeste. Nunca toca no repositório.
$ErrorActionPreference = 'Continue'  # os códigos de saída do gh são conferidos à mão, sem erro vermelho do PowerShell
$Repo = 'martinsdesiqueiraigor-art/CNCSTUDIO'  # repositório fixo: o atalho roda de qualquer pasta

# Nome do artefato e do executável: vêm de .github/workflows/previa.yml (job "windows") e do AssemblyName do App.
$PrefixoArtefato = 'CasillasCode-teste-'
$Executavel = 'CasillasCode.exe'
$Raiz = Join-Path $env:LOCALAPPDATA 'CasillasTeste'

function Falha([string]$msg) {
    Write-Host ''
    Write-Host "  $msg" -ForegroundColor Yellow
    Write-Host ''
    exit 1
}

# 1. gh instalado e com login
if (-not (Get-Command gh -ErrorAction SilentlyContinue)) {
    Falha 'O "gh" (GitHub CLI) não está instalado. Instale em https://cli.github.com e rode de novo.'
}
$null = & gh auth status 2>&1
if ($LASTEXITCODE -ne 0) {
    Falha 'O "gh" não está com login. Rode "gh auth login" no terminal e tente de novo.'
}

# 2. Número do PR, ou "dev" para o .exe do dev (o que já entrou)
$entrada = Read-Host 'Número do PR (ou dev)'
if ($entrada -match '^\s*dev\s*$') {
    $ehDev = $true
    $numero = 0
    $ramo = 'dev'
    $sha = (& gh api "repos/$Repo/commits/dev" --jq '.sha' 2>$null)
    if ($LASTEXITCODE -ne 0 -or -not $sha) { Falha 'Não consegui ler o último commit do dev.' }
    $sha = "$sha".Trim()
    $titulo = 'ramo dev (tudo o que já entrou)'
} else {
    $ehDev = $false
    if ($entrada -notmatch '^\s*#?(\d+)\s*$') { Falha 'Digite o número do PR (por exemplo 178) ou dev.' }
    $numero = [int]$Matches[1]

    # 3. Título e commit
    $json = & gh pr view $numero --repo $Repo --json 'title,headRefName,headRefOid,state' 2>$null
    if ($LASTEXITCODE -ne 0 -or -not $json) { Falha "O PR $numero não existe neste repositório." }
    $pr = $json | ConvertFrom-Json
    $ramo = $pr.headRefName
    $sha = $pr.headRefOid
    $titulo = $pr.title
}
$curto = $sha.Substring(0, 7)
$rotulo = if ($ehDev) { 'dev' } else { "PR $numero" }
Write-Host ''
Write-Host "  $rotulo : $titulo"
Write-Host "  Ramo      : $ramo"
Write-Host "  Commit    : $curto"
Write-Host ''

# 4. Última execução da Prévia deste ramo
$lista = & gh run list --repo $Repo --workflow previa.yml --branch $ramo --limit 20 --json 'databaseId,status,conclusion,headSha' | ConvertFrom-Json
if (-not $lista -or $lista.Count -eq 0) { Falha 'Este ramo ainda não tem execução da Prévia. Dê um push ou rode a Prévia no GitHub.' }
$doCommit = @($lista | Where-Object { $_.headSha -eq $sha })
if ($doCommit.Count -eq 0) { Falha "A Prévia ainda não começou para o commit $curto. Espere um pouco e tente de novo." }
if ($doCommit | Where-Object { $_.status -ne 'completed' }) {
    if (-not ($doCommit | Where-Object { $_.conclusion -eq 'success' })) {
        Falha 'A Prévia deste commit ainda está rodando. Tente de novo em alguns minutos.'
    }
}
$ok = $doCommit | Where-Object { $_.conclusion -eq 'success' } | Select-Object -First 1
if (-not $ok) { Falha "A Prévia do commit $curto falhou. Veja os testes no PR. Sem executável para baixar." }

# 5. Baixar para uma pasta fora do repositório (substitui a anterior deste PR)
$destino = Join-Path $Raiz $(if ($ehDev) { 'dev' } else { "pr-$numero" })
$raizCompleta = [IO.Path]::GetFullPath($Raiz).TrimEnd('\') + '\'
$destinoCompleto = [IO.Path]::GetFullPath($destino)
if (-not $destinoCompleto.StartsWith($raizCompleta, [StringComparison]::OrdinalIgnoreCase) -or $destinoCompleto -eq $raizCompleta) {
    Falha 'Caminho de destino inesperado. Nada foi apagado.'
}
if (Test-Path -LiteralPath $destinoCompleto) { Remove-Item -LiteralPath $destinoCompleto -Recurse -Force }
New-Item -ItemType Directory -Path $destinoCompleto -Force | Out-Null

$nomeArtefato = $PrefixoArtefato + $ramo
Write-Host '  Baixando o executável de teste...'
$null = & gh run download $ok.databaseId --repo $Repo --name $nomeArtefato --dir $destinoCompleto 2>&1
if ($LASTEXITCODE -ne 0) {
    Remove-Item -LiteralPath $destinoCompleto -Recurse -Force -ErrorAction SilentlyContinue
    Falha 'Não consegui baixar o artefato. Ele pode ter vencido (a Prévia guarda 3 dias). Um novo push no ramo gera outro.'
}

# 6. Abrir
$exe = Join-Path $destinoCompleto $Executavel
if (-not (Test-Path -LiteralPath $exe)) { Falha "Baixei, mas não achei $Executavel em $destinoCompleto." }
Write-Host "  Abrindo $Executavel ($rotulo, commit $curto)."
Start-Process -FilePath $exe -WorkingDirectory $destinoCompleto
