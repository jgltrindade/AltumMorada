<#
.SYNOPSIS
  Backup completo do Altum Morada: banco (mysqldump consistente) + arquivos (volume de storage) + manifesto com hashes.
.EXAMPLE
  powershell -ExecutionPolicy Bypass -File infrastructure\scripts\backup.ps1 -Destination D:\Backups\Altum -Keep 14
.NOTES
  Equivalente a backup.sh (mesmo formato de pasta e manifesto). Detalhes: docs/deployment.md §6.
#>
param(
    [string]$Destination,          # padrão: <repositório>\backups (não versionada)
    [int]$Keep = 0,                # > 0: mantém só os N backups mais recentes no destino
    [string]$ComposeFile,
    [string]$EnvFile,
    [string]$Project               # padrão: o "name" do docker-compose.yml
)
. (Join-Path $PSScriptRoot '_common.ps1')
Initialize-Altum $ComposeFile $EnvFile $Project
if (-not $Destination) { $Destination = Join-Path $RepoDir 'backups' }
if ($Keep -lt 0) { throw '-Keep deve ser maior ou igual a zero.' }

$stamp = (Get-Date).ToUniversalTime().ToString('yyyyMMdd-HHmmss')
$out = Join-Path $Destination "altum-backup-$stamp"
New-Item -ItemType Directory -Path $out -Force | Out-Null

try {
    if (-not (Get-ContainerId 'mysql')) { throw 'O serviço mysql não está em execução (docker compose up -d mysql).' }
    Wait-Healthy 'mysql' 60

    Write-Step 'Lendo versão do schema e contagens…'
    $schema = (Invoke-MySql 'SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId DESC LIMIT 1;' | Select-Object -Last 1)
    $counts = Get-TableCounts

    # 1) Banco primeiro (snapshot transacional); depois os arquivos: todo arquivo citado no dump já existe no storage.
    Write-Step 'Exportando o banco…'
    $dump = 'set -euo pipefail; export MYSQL_PWD=$MYSQL_ROOT_PASSWORD; mysqldump -uroot --single-transaction --quick --routines --triggers --events --set-gtid-purged=OFF --no-tablespaces --hex-blob --default-character-set=utf8mb4 $MYSQL_DATABASE | gzip -6 > /tmp/altum-db.sql.gz'
    Invoke-Compose @('exec', '-T', 'mysql', 'bash', '-c', $dump) | Out-Null
    $mysqlId = Get-ContainerId 'mysql'
    Invoke-Docker @('cp', "${mysqlId}:/tmp/altum-db.sql.gz", (Join-Path $out 'db.sql.gz')) | Out-Null
    Invoke-Compose @('exec', '-T', 'mysql', 'rm', '-f', '/tmp/altum-db.sql.gz') | Out-Null

    Write-Step 'Compactando os arquivos (storage)…'
    $helper = Start-Helper
    Invoke-Docker @('exec', $helper, 'tar', 'czf', '/tmp/storage.tar.gz', '-C', '/data/storage', '.') | Out-Null
    Invoke-Docker @('cp', "${helper}:/tmp/storage.tar.gz", (Join-Path $out 'storage.tar.gz')) | Out-Null
    Stop-Helper

    $appVersion = (Get-Content $EnvFilePath | Where-Object { $_ -match '^APP_VERSION=' } | Select-Object -Last 1) -replace '^APP_VERSION=', ''
    if (-not $appVersion) { $appVersion = 'local' }
    $files = [ordered]@{}
    foreach ($name in @('db.sql.gz', 'storage.tar.gz')) {
        $path = Join-Path $out $name
        $files[$name] = [ordered]@{ sha256 = (Get-Sha256 $path); bytes = (Get-Item $path).Length }
    }
    $manifest = [ordered]@{
        format        = 1
        createdAt     = (Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ssZ')
        appVersion    = $appVersion
        schemaVersion = $schema
        files         = $files
        counts        = $counts
    }
    [IO.File]::WriteAllText((Join-Path $out 'manifest.json'), ($manifest | ConvertTo-Json -Depth 5), (New-Object Text.UTF8Encoding $false))
} catch {
    Stop-Helper
    Write-Host "ERRO: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}

Write-Step "Backup concluído: $out"
Write-Step "Schema: $schema"
if ($Keep -gt 0) {
    # Nomes com data UTC ordenam cronologicamente; apaga só pastas no padrão altum-backup-*.
    Get-ChildItem -Path $Destination -Directory -Filter 'altum-backup-*' | Sort-Object Name -Descending | Select-Object -Skip $Keep |
        ForEach-Object { Write-Step "Removendo backup antigo: $($_.FullName)"; Remove-Item -Recurse -Force -LiteralPath $_.FullName -Confirm:$false }
}
Write-Step 'Lembrete: copie a pasta para fora do servidor (NAS, disco externo) e restrinja o acesso: contém dados pessoais.'
