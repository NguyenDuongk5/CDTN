[CmdletBinding()]
param(
    [string]$Model = 'gpt-5.4-mini'
)

$ErrorActionPreference = 'Stop'
$mockLauncher = Join-Path $PSScriptRoot 'Start-CDTN-AI-Mock.ps1'
if (-not (Test-Path -LiteralPath $mockLauncher)) {
    throw "Shared backend launcher was not found: $mockLauncher"
}

Write-Host "OpenAI test launcher: model=$Model"
Write-Host 'The shared preflight remains enabled: VerifyCA, cdtn_5m6_fresh_test, pending-migration check, Worker OFF and AdminSeeder OFF.'
Write-Host 'The API key is requested as SecureString and passed only to the child Backend process.'

& $mockLauncher -AiProvider OPENAI -AiModel $Model
exit $LASTEXITCODE
