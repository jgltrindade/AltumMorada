# Funções comuns de backup.ps1 e restore.ps1 (carregado com ". ", não executar diretamente).
# Compatível com Windows PowerShell 5.1 e PowerShell 7. Nenhum argumento passado ao docker contém aspas duplas
# (o PowerShell 5.1 as corrompe): SQL e scripts vão pela entrada padrão ou sem aspas.

$ErrorActionPreference = 'Stop'
$OutputEncoding = New-Object System.Text.UTF8Encoding $false

$RepoDir = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$HelperUid = 1654 # usuário "app" da imagem da API (aspnet)
$CountTables = @('Users', 'Properties', 'Owners', 'Clients', 'Leads', 'Negotiations', 'RentalContracts', 'RentalCharges',
    'RentalPayments', 'RentalAdjustments', 'OwnerTransfers', 'Documents', 'PropertyImages', 'AuditLogs')

function Initialize-Altum([string]$ComposeFile, [string]$EnvFile, [string]$Project) {
    if (-not $ComposeFile) { $ComposeFile = Join-Path $RepoDir 'infrastructure\docker-compose.yml' }
    if (-not $EnvFile) { $EnvFile = Join-Path $RepoDir '.env' }
    if (-not (Test-Path $ComposeFile)) { throw "Arquivo do Compose não encontrado: $ComposeFile" }
    if (-not (Test-Path $EnvFile)) { throw "Arquivo .env não encontrado: $EnvFile" }
    $script:ComposeArgs = @('compose', '-f', (Resolve-Path $ComposeFile).Path, '--env-file', (Resolve-Path $EnvFile).Path)
    if ($Project) { $script:ComposeArgs += @('-p', $Project) }
    $script:EnvFilePath = (Resolve-Path $EnvFile).Path
    $script:ProjectName = if ($Project) { $Project } else {
        ((Get-Content $ComposeFile | Where-Object { $_ -match '^name:' } | Select-Object -First 1) -replace '^name:\s*', '').Trim()
    }
}

function Write-Step([string]$Message) { Write-Host ("[{0:HH:mm:ss}] {1}" -f (Get-Date), $Message) }

# Executa o docker; com -InputText, envia o texto pela entrada padrão. Falha (exceção) se o código de saída não for 0.
function Invoke-Docker([string[]]$Arguments, [string]$InputText) {
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue' # no PS 5.1, stderr de comando nativo viraria erro terminante
    try {
        if ($PSBoundParameters.ContainsKey('InputText')) { $out = $InputText | & docker @Arguments 2>&1 }
        else { $out = & docker @Arguments 2>&1 }
        $code = $LASTEXITCODE
    } finally { $ErrorActionPreference = $previous }
    $text = @($out | ForEach-Object { "$_" })
    if ($code -ne 0) { throw ("docker {0} falhou (código {1}):`n{2}" -f ($Arguments[0..([Math]::Min(6, $Arguments.Count - 1))] -join ' '), $code, ($text -join "`n")) }
    return $text
}

function Invoke-Compose([string[]]$Arguments, [string]$InputText) {
    if ($PSBoundParameters.ContainsKey('InputText')) { return Invoke-Docker ($script:ComposeArgs + $Arguments) -InputText $InputText }
    return Invoke-Docker ($script:ComposeArgs + $Arguments)
}

function Get-ContainerId([string]$Service) {
    $id = Invoke-Compose @('ps', '-q', $Service) | Where-Object { $_ -match '^[0-9a-f]{12,}$' } | Select-Object -First 1
    return $id
}

function Wait-Healthy([string]$Service, [int]$TimeoutSeconds = 180) {
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ($true) {
        $id = Get-ContainerId $Service
        $status = 'missing'
        if ($id) { $status = (Invoke-Docker @('inspect', '-f', '{{if .State.Health}}{{.State.Health.Status}}{{else}}{{.State.Status}}{{end}}', $id) | Select-Object -First 1) }
        if ($status -eq 'healthy') { return }
        if ((Get-Date) -gt $deadline) { throw "O serviço $Service não ficou saudável em ${TimeoutSeconds}s (status: $status)." }
        Start-Sleep -Seconds 3
    }
}

# SQL pela entrada padrão, executado como root no banco da aplicação (senha lida do ambiente do container).
function Invoke-MySql([string]$Sql) {
    return Invoke-Compose @('exec', '-T', 'mysql', 'sh', '-c', 'MYSQL_PWD=$MYSQL_ROOT_PASSWORD exec mysql -uroot -N -B --default-character-set=utf8mb4 $MYSQL_DATABASE') -InputText $Sql
}

function Get-TableCounts {
    $sql = ($CountTables | ForEach-Object { "SELECT '$_', COUNT(*) FROM ``$_``" }) -join ' UNION ALL '
    $counts = [ordered]@{}
    foreach ($line in (Invoke-MySql "$sql;")) {
        $parts = $line -split "`t"
        if ($parts.Count -eq 2) { $counts[$parts[0]] = [long]$parts[1] }
    }
    return $counts
}

# Container auxiliar com o volume de arquivos montado (funciona com a API parada).
function Start-Helper {
    $script:Helper = "altum-helper-$PID"
    Invoke-Compose @('run', '-d', '--no-deps', '--name', $script:Helper, '--user', 'root', '--entrypoint', 'sleep', 'api', 'infinity') | Out-Null
    return $script:Helper
}

function Stop-Helper {
    if ($script:Helper) {
        try { Invoke-Docker @('rm', '-f', $script:Helper) | Out-Null } catch { }
        $script:Helper = $null
    }
}

function Get-Sha256([string]$Path) { return (Get-FileHash -Algorithm SHA256 -Path $Path).Hash.ToLowerInvariant() }
