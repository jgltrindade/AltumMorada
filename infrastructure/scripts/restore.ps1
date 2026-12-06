<#
.SYNOPSIS
  Restaura um backup gerado por backup.ps1/backup.sh: SUBSTITUI o banco e os arquivos do ambiente de destino.
.EXAMPLE
  powershell -ExecutionPolicy Bypass -File infrastructure\scripts\restore.ps1 -Source D:\Backups\Altum\altum-backup-20261206-030000
.NOTES
  Equivalente a restore.sh. Pede a digitação do nome do projeto como confirmação (-Yes dispensa). Detalhes: docs/deployment.md §7.
#>
param(
    [Parameter(Mandatory = $true)][string]$Source,
    [switch]$Yes,
    [string]$ComposeFile,
    [string]$EnvFile,
    [string]$Project
)
. (Join-Path $PSScriptRoot '_common.ps1')
Initialize-Altum $ComposeFile $EnvFile $Project

try {
    $Source = (Resolve-Path $Source).Path
    $manifestPath = Join-Path $Source 'manifest.json'
    foreach ($f in @($manifestPath, (Join-Path $Source 'db.sql.gz'), (Join-Path $Source 'storage.tar.gz'))) {
        if (-not (Test-Path $f)) { throw "Pasta incompleta: falta $f" }
    }
    $manifest = Get-Content -Raw -Encoding UTF8 $manifestPath | ConvertFrom-Json

    # 1) Integridade antes de tocar em qualquer coisa.
    Write-Step 'Conferindo hashes…'
    foreach ($name in @('db.sql.gz', 'storage.tar.gz')) {
        $expected = $manifest.files.$name.sha256
        if (-not $expected -or $expected -ne (Get-Sha256 (Join-Path $Source $name))) { throw "Hash divergente em $name (arquivo corrompido ou alterado)." }
    }

    Write-Host ''
    Write-Host "Backup:   $Source"
    Write-Host "Criado:   $($manifest.createdAt)   versão: $($manifest.appVersion)   schema: $($manifest.schemaVersion)"
    Write-Host "Destino:  projeto Docker `"$ProjectName`" (env: $EnvFilePath)"
    Write-Host 'ATENÇÃO: o banco e os arquivos atuais deste ambiente serão APAGADOS e substituídos pelo backup.' -ForegroundColor Yellow
    if (-not $Yes) {
        $answer = Read-Host "Digite o nome do projeto ($ProjectName) para confirmar"
        if ($answer -ne $ProjectName) { throw 'Confirmação não confere; nada foi alterado.' }
    }

    # 2) Para quem escreve; sobe só o banco.
    Write-Step 'Parando web e api…'
    try { Invoke-Compose @('stop', 'web', 'api') | Out-Null } catch { }
    Invoke-Compose @('up', '-d', 'mysql') | Out-Null
    Wait-Healthy 'mysql' 240

    # 3) Banco: recria vazio e importa. As permissões do usuário da aplicação são por nome do banco e continuam válidas.
    Write-Step 'Restaurando o banco…'
    $mysqlId = Get-ContainerId 'mysql'
    Invoke-Docker @('cp', (Join-Path $Source 'db.sql.gz'), "${mysqlId}:/tmp/altum-restore.sql.gz") | Out-Null
    $import = 'set -euo pipefail; export MYSQL_PWD=$MYSQL_ROOT_PASSWORD; gzip -t /tmp/altum-restore.sql.gz; ' +
        'echo DROP DATABASE IF EXISTS \`$MYSQL_DATABASE\`\; CREATE DATABASE \`$MYSQL_DATABASE\` CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci\; | mysql -uroot; ' +
        'gunzip -c /tmp/altum-restore.sql.gz | mysql -uroot --default-character-set=utf8mb4 $MYSQL_DATABASE; rm -f /tmp/altum-restore.sql.gz'
    Invoke-Compose @('exec', '-T', 'mysql', 'bash', '-c', $import) | Out-Null

    # 4) Arquivos: esvazia o volume e extrai (dono = usuário da API).
    Write-Step 'Restaurando os arquivos…'
    $helper = Start-Helper
    Invoke-Docker @('cp', (Join-Path $Source 'storage.tar.gz'), "${helper}:/tmp/storage.tar.gz") | Out-Null
    Invoke-Docker @('exec', $helper, 'sh', '-c', "set -e; find /data/storage -mindepth 1 -delete; tar xzf /tmp/storage.tar.gz -C /data/storage; chown -R ${HelperUid}:${HelperUid} /data/storage") | Out-Null
    Stop-Helper

    # 5) Migrations mais novas (quando a aplicação é posterior ao backup) e subida.
    Write-Step 'Aplicando migrations pendentes…'
    Invoke-Compose @('run', '--rm', '--no-deps', 'api', '--migrate') | Out-Null
    Write-Step 'Subindo api e web…'
    Invoke-Compose @('up', '-d') | Out-Null
    Wait-Healthy 'api' 240
    Wait-Healthy 'web' 120

    # 6) Conferência: contagens atuais x manifesto.
    Write-Step 'Conferindo contagens…'
    $diverged = $false
    $current = Get-TableCounts
    foreach ($table in $current.Keys) {
        $expected = $manifest.counts.$table
        $ok = ($null -ne $expected) -and ([long]$expected -eq $current[$table])
        if (-not $ok) { $diverged = $true }
        Write-Host ('  {0,-20} {1,8}  {2}' -f $table, $current[$table], $(if ($ok) { 'ok' } else { "esperado $expected" }))
    }
    if ($diverged) { throw 'Contagens divergentes após a restauração; verifique antes de liberar o uso.' }
} catch {
    Stop-Helper
    Write-Host "ERRO: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
Write-Step 'Restauração concluída. Verifique o login e abra alguns documentos (docs/deployment.md §7).'
