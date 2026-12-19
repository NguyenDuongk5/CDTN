[CmdletBinding()]
param(
    [ValidateSet('MOCK', 'OPENAI')]
    [string]$AiProvider = 'MOCK',
    [string]$AiModel = 'gpt-5.4-mini'
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$backendRoot = Join-Path $repoRoot '.tmp\CDTN_5M9_T3\CDTN_BE'
$releaseDir = Join-Path $backendRoot 'CDTN.API\bin\Release\net8.0'
$apiDll = Join-Path $releaseDir 'CDTN.API.dll'
$dotnet = 'C:\Program Files\dotnet\dotnet.exe'
$caPath = 'C:\Users\thain\Documents\CDTN-TLS\ca.pem'
$expectedDatabase = 'cdtn_5m6_fresh_test'
$databaseUser = 'cdtn_app'
$helperRoot = Join-Path $env:TEMP ("CDTN_AI_Preflight_" + $PID)
$backendProcess = $null
$connectionString = $null
$password = $null
$securePassword = $null
$apiKey = $null
$secureApiKey = $null

function Invoke-Helper {
    param(
        [Parameter(Mandatory = $true)][string]$HelperDll,
        [Parameter(Mandatory = $true)][hashtable]$Environment
    )

    $start = New-Object System.Diagnostics.ProcessStartInfo
    $start.FileName = $dotnet
    $start.Arguments = '"' + $HelperDll + '"'
    $start.WorkingDirectory = $helperRoot
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    foreach ($key in $Environment.Keys) {
        $start.EnvironmentVariables[$key] = [string]$Environment[$key]
    }

    $process = New-Object System.Diagnostics.Process
    $process.StartInfo = $start
    [void]$process.Start()
    $stdout = $process.StandardOutput.ReadToEnd()
    $stderr = $process.StandardError.ReadToEnd()
    $process.WaitForExit()
    [pscustomobject]@{ ExitCode = $process.ExitCode; StdOut = $stdout; StdErr = $stderr }
}

function New-PreflightHelper {
    New-Item -ItemType Directory -Path $helperRoot -Force | Out-Null
    Get-ChildItem -LiteralPath $releaseDir -File | Copy-Item -Destination $helperRoot -Force

    $source = @'
using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CDTN.DAL;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;

internal static class Program
{
    private const string ExpectedDatabase = "cdtn_5m6_fresh_test";
    private const string ExpectedUser = "cdtn_app";

    private static async Task<string> Scalar(MySqlConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToString(await command.ExecuteScalarAsync()) ?? string.Empty;
    }

    public static async Task<int> Main()
    {
        try
        {
            var mode = Environment.GetEnvironmentVariable("CDTN_PREFLIGHT_MODE") ?? "CHECK";
            MySqlConnectionStringBuilder builder;
            if (string.Equals(mode, "BUILD", StringComparison.OrdinalIgnoreCase))
            {
                var baseConnection = Environment.GetEnvironmentVariable("CDTN_PREFLIGHT_BASE")
                    ?? throw new InvalidOperationException("Missing preflight base connection.");
                var password = Environment.GetEnvironmentVariable("CDTN_PREFLIGHT_PASSWORD")
                    ?? throw new InvalidOperationException("Missing preflight password.");
                builder = new MySqlConnectionStringBuilder(baseConnection) { Password = password };
                builder.Server = "127.0.0.1";
                builder.Port = 3306;
                builder.Database = ExpectedDatabase;
                builder.UserID = ExpectedUser;
                builder.SslMode = MySqlSslMode.VerifyCA;
                builder.SslCa = Environment.GetEnvironmentVariable("CDTN_PREFLIGHT_CA")
                    ?? throw new InvalidOperationException("Missing CA path.");
                var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(builder.ConnectionString));
                Console.WriteLine("CONNECTION_B64=" + encoded);
                return 0;
            }

            var connectionString = Environment.GetEnvironmentVariable("CDTN_PREFLIGHT_CONNECTION")
                ?? throw new InvalidOperationException("Missing preflight connection.");
            builder = new MySqlConnectionStringBuilder(connectionString);
            if (!string.Equals(builder.Database, ExpectedDatabase, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Unexpected database.");
            if (!string.Equals(builder.UserID, ExpectedUser, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Unexpected database user.");
            if (builder.SslMode != MySqlSslMode.VerifyCA)
                throw new InvalidOperationException("VerifyCA is required.");
            if (!string.Equals(builder.Server, "127.0.0.1", StringComparison.OrdinalIgnoreCase) || builder.Port != 3306)
                throw new InvalidOperationException("Unexpected server endpoint.");

            await using var connection = new MySqlConnection(builder.ConnectionString);
            await connection.OpenAsync();
            Console.WriteLine("DATABASE=" + await Scalar(connection, "SELECT DATABASE()"));
            Console.WriteLine("USER=" + await Scalar(connection, "SELECT USER()"));
            Console.WriteLine("CURRENT_USER=" + await Scalar(connection, "SELECT CURRENT_USER()"));
            Console.WriteLine("VERSION=" + await Scalar(connection, "SELECT VERSION()"));

            await using (var status = connection.CreateCommand())
            {
                status.CommandText = "SHOW SESSION STATUS WHERE Variable_name IN ('Ssl_version','Ssl_cipher')";
                await using var reader = await status.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                    Console.WriteLine(reader.GetString(0) + "=" + reader.GetString(1));
            }

            var options = new DbContextOptionsBuilder<AppDbContext>();
            DbSetup.Configure(options, builder.ConnectionString);
            await using var db = new AppDbContext(options.Options);
            var pending = (await db.Database.GetPendingMigrationsAsync()).ToArray();
            Console.WriteLine("PENDING_COUNT=" + pending.Length);
            if (pending.Length > 0)
            {
                Console.WriteLine("PENDING=" + string.Join(",", pending));
                return 30;
            }

            Console.WriteLine("PREFLIGHT_OK=true");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("PREFLIGHT_ERROR_TYPE=" + ex.GetType().FullName);
            Console.Error.WriteLine("PREFLIGHT_ERROR=" + ex.Message);
            return 90;
        }
    }
}
'@
    $sourcePath = Join-Path $helperRoot 'Preflight.cs'
    [IO.File]::WriteAllText($sourcePath, $source, [Text.Encoding]::UTF8)

    # Resolve the reference assemblies from the same dotnet installation that
    # owns the requested SDK.  Do not assume the newest installed pack targets
    # net8.0 (for example, 9.0.9 is not a valid net8.0 reference pack).
    $dotnetRoot = Split-Path -Parent $dotnet
    $packRoot = Join-Path $dotnetRoot 'packs\Microsoft.NETCore.App.Ref'
    $refPack = Get-ChildItem -LiteralPath $packRoot -Directory -ErrorAction SilentlyContinue |
        Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName 'ref\net8.0') } |
        Sort-Object { try { [version]$_.Name } catch { [version]'0.0' } } -Descending |
        Select-Object -First 1
    if (-not $refPack) {
        throw "The .NET 8 reference pack is missing. Expected a directory containing ref\net8.0 under $packRoot; install the .NET 8 SDK/reference pack through the approved environment setup, then rerun."
    }
    $refAssemblies = Get-ChildItem -LiteralPath (Join-Path $refPack.FullName 'ref\net8.0') -Filter '*.dll' -File
    if (-not $refAssemblies) { throw "Reference assemblies were not found in $($refPack.FullName)\ref\net8.0." }
    $localAssemblies = Get-ChildItem $helperRoot -Filter '*.dll' -File
    $compiler = Join-Path $dotnetRoot 'sdk\8.0.403\Roslyn\bincore\csc.dll'
    if (-not (Test-Path -LiteralPath $compiler)) { throw 'Roslyn compiler for SDK 8.0.403 not found.' }
    $helperDll = Join-Path $helperRoot 'Preflight.dll'
    # Parenthesize concatenated arguments. Without this, PowerShell expands
    # '/out:' + $helperDll into two arguments and csc reports CS2005.
    $args = @($compiler, '/noconfig', '/nostdlib+', '/target:exe', '/langversion:latest', '/nullable:enable', ('/out:' + $helperDll))
    foreach ($assembly in $refAssemblies) { $args += ('/r:' + $assembly.FullName) }
    foreach ($assembly in $localAssemblies) { $args += ('/r:' + $assembly.FullName) }
    $args += $sourcePath

    $compileLog = Join-Path $helperRoot 'Preflight.compile.log'
    $quotedArgs = $args | ForEach-Object { '"' + ([string]$_).Replace('"', '\"') + '"' }
    $commandDisplay = '"' + $dotnet + '" ' + ($quotedArgs -join ' ')
    $diagnosticHeader = @(
        'Preflight helper compilation diagnostics',
        ('Command: ' + $commandDisplay),
        'TargetFramework: net8.0',
        ('SDK: ' + ((& $dotnet --version).Trim())),
        ('ReferenceAssemblies: ' + (Join-Path $refPack.FullName 'ref\net8.0')),
        'Restore: not invoked; compiler references the existing Release output.'
    )
    $compileOutput = @(& $dotnet @args 2>&1 | ForEach-Object { [string]$_ })
    $compileExit = $LASTEXITCODE
    $diagnostic = ($diagnosticHeader + $compileOutput) -join [Environment]::NewLine
    [IO.File]::WriteAllText($compileLog, $diagnostic, [Text.Encoding]::UTF8)
    if ($compileExit -ne 0) {
        Write-Host $diagnostic
        throw "Preflight helper compilation failed (exit $compileExit). Full diagnostics: $compileLog"
    }

    $runtimeLine = @(& $dotnet --list-runtimes | Select-String '^Microsoft.NETCore.App 8\.') | Select-Object -Last 1
    $runtime = $runtimeLine.ToString().Split(' ')[1]
    if ([string]::IsNullOrWhiteSpace($runtime)) { throw '.NET 8 runtime not found.' }
    $aspnetRuntimeLine = @(& $dotnet --list-runtimes | Select-String '^Microsoft.AspNetCore.App 8\.') | Select-Object -Last 1
    $aspnetRuntime = $aspnetRuntimeLine.ToString().Split(' ')[1]
    if ([string]::IsNullOrWhiteSpace($aspnetRuntime)) { throw '.NET 8 ASP.NET Core runtime not found.' }
    # CDTN.DAL/EF transitively use Microsoft.Extensions.* assemblies that are
    # supplied by Microsoft.AspNetCore.App. A netcore-only runtimeconfig makes
    # the helper fail at startup with FileNotFoundException for Caching.Abstractions.
    $runtimeConfig = @{ runtimeOptions = @{ tfm = 'net8.0'; frameworks = @(
                @{ name = 'Microsoft.NETCore.App'; version = $runtime },
                @{ name = 'Microsoft.AspNetCore.App'; version = $aspnetRuntime }
            ) } } |
        ConvertTo-Json -Depth 4
    [IO.File]::WriteAllText((Join-Path $helperRoot 'Preflight.runtimeconfig.json'), $runtimeConfig, [Text.Encoding]::UTF8)
    return $helperDll
}

try {
    if (-not (Test-Path -LiteralPath $dotnet)) { throw 'x64 dotnet.exe was not found.' }
    if (-not [Environment]::Is64BitProcess) { throw 'PowerShell must be x64.' }
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = [Security.Principal.WindowsPrincipal]::new($identity)
    if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        throw 'This script must be run from an elevated Administrator PowerShell.'
    }
    if (-not (Test-Path -LiteralPath $apiDll)) { throw "Release artifact missing: $apiDll" }
    if (-not (Test-Path -LiteralPath $caPath)) { throw "CA file missing: $caPath" }
    if (Get-NetTCPConnection -LocalPort 5150 -State Listen -ErrorAction SilentlyContinue) {
        throw 'Port 5150 is already in use.'
    }

    Push-Location $backendRoot
    try {
        $sdkVersion = (& $dotnet --version).Trim()
    }
    finally { Pop-Location }
    if ($sdkVersion -ne '8.0.403') { throw "SDK 8.0.403 is required; detected $sdkVersion." }

    $connectorVersion = (Get-Item (Join-Path $releaseDir 'MySqlConnector.dll')).VersionInfo.ProductVersion
    Write-Host "Release MySqlConnector: $connectorVersion"
    Write-Host "Enter the current password for MySQL $databaseUser@localhost. It will be used only in memory and child-process environment."
    $securePassword = Read-Host 'MySQL password' -AsSecureString
    $ptr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($securePassword)
    try { $password = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptr) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptr) }

    if ($AiProvider -eq 'OPENAI') {
        if ([string]::IsNullOrWhiteSpace($AiModel)) { throw 'An approved OpenAI model is required.' }
        $secureApiKey = Read-Host 'OpenAI API key (SecureString; never logged)' -AsSecureString
        $ptr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secureApiKey)
        try { $apiKey = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptr) }
        finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptr) }
        if ([string]::IsNullOrWhiteSpace($apiKey)) { throw 'OpenAI API key cannot be empty.' }
    }

    $helperDll = New-PreflightHelper
    $base = 'Server=127.0.0.1;Port=3306;User ID=' + $databaseUser + ';Database=' + $expectedDatabase + ';SslMode=VerifyCA;SslCa=' + $caPath
    $built = Invoke-Helper -HelperDll $helperDll -Environment @{
        CDTN_PREFLIGHT_MODE = 'BUILD'; CDTN_PREFLIGHT_BASE = $base; CDTN_PREFLIGHT_PASSWORD = $password; CDTN_PREFLIGHT_CA = $caPath
    }
    if ($built.ExitCode -ne 0) { throw 'Failed to create in-memory connection string.' }
    $encoded = ($built.StdOut -split "`r?`n" | Where-Object { $_ -like 'CONNECTION_B64=*' } | Select-Object -First 1)
    if (-not $encoded) { throw 'Connection string builder did not return a result.' }
    $connectionString = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($encoded.Substring(15)))

    $checked = Invoke-Helper -HelperDll $helperDll -Environment @{
        CDTN_PREFLIGHT_MODE = 'CHECK'; CDTN_PREFLIGHT_CONNECTION = $connectionString
    }
    $lines = @($checked.StdOut -split "`r?`n" | Where-Object { $_ })
    if ($checked.ExitCode -ne 0) { throw ('Database preflight failed: ' + (($checked.StdErr -split "`r?`n" | Where-Object { $_ }) -join ' ')) }
    $databaseLine = $lines | Where-Object { $_ -like 'DATABASE=*' } | Select-Object -First 1
    $userLine = $lines | Where-Object { $_ -like 'USER=*' } | Select-Object -First 1
    $currentUserLine = $lines | Where-Object { $_ -like 'CURRENT_USER=*' } | Select-Object -First 1
    $pendingLine = $lines | Where-Object { $_ -like 'PENDING_COUNT=*' } | Select-Object -First 1
    if ($databaseLine -ne 'DATABASE=' + $expectedDatabase) { throw 'Database identity check failed.' }
    if ($userLine -notlike 'USER=' + $databaseUser + '@*') { throw 'Unexpected MySQL USER() identity.' }
    if ($currentUserLine -ne 'CURRENT_USER=' + $databaseUser + '@localhost') { throw 'Unexpected MySQL CURRENT_USER() identity.' }
    if ($pendingLine -ne 'PENDING_COUNT=0') { throw 'Pending migrations detected; backend launch refused.' }
    if (-not ($lines -contains 'PREFLIGHT_OK=true')) { throw 'Preflight did not report success.' }
    Write-Host 'Database preflight PASS: database identity, VerifyCA/TLS session and pending migrations are valid.'

    $start = New-Object System.Diagnostics.ProcessStartInfo
    $start.FileName = $dotnet
    $start.Arguments = '"' + $apiDll + '"'
    $start.WorkingDirectory = $releaseDir
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $false
    $start.EnvironmentVariables['ASPNETCORE_ENVIRONMENT'] = 'Development'
    $start.EnvironmentVariables['CDTN_CONNECTION_STRING_NAME'] = 'FreshAiTest'
    $start.EnvironmentVariables['ConnectionStrings__FreshAiTest'] = $connectionString
    $start.EnvironmentVariables['Ai__Enabled'] = 'true'
    $start.EnvironmentVariables['Ai__Provider'] = $AiProvider
    $start.EnvironmentVariables['Ai__Model'] = $AiModel
    if ($AiProvider -eq 'OPENAI') { $start.EnvironmentVariables['Ai__ApiKey'] = $apiKey }
    $start.EnvironmentVariables['Ai__AllowInMemoryQuotaStore'] = 'true'
    $start.EnvironmentVariables['Ai__RequireSharedQuotaStore'] = 'false'
    $start.EnvironmentVariables['Reservations__ExpirationWorker__Enabled'] = 'false'
    $start.EnvironmentVariables['Seed__AllowAdminCreation'] = 'false'
    $start.EnvironmentVariables['ASPNETCORE_URLS'] = 'http://127.0.0.1:5150'

    $backendProcess = New-Object System.Diagnostics.Process
    $backendProcess.StartInfo = $start
    [void]$backendProcess.Start()
    Start-Sleep -Seconds 2
    if ($backendProcess.HasExited) { throw "Backend exited during startup (exit $($backendProcess.ExitCode))." }

    $swagger = $false
    for ($i = 0; $i -lt 30; $i++) {
        try {
            $response = Invoke-WebRequest -Uri 'http://127.0.0.1:5150/swagger/index.html' -UseBasicParsing -TimeoutSec 2
            if ($response.StatusCode -ge 200 -and $response.StatusCode -lt 300) { $swagger = $true; break }
        } catch { Start-Sleep -Seconds 1 }
    }
    if (-not $swagger) { throw 'Backend process is alive but Swagger did not respond within 30 seconds.' }
    Write-Host "Backend PASS: http://127.0.0.1:5150 (PID $($backendProcess.Id))"
    Write-Host "AI provider=$AiProvider; expiration worker disabled; AdminSeeder disabled by process configuration."
    Write-Host 'The Backend process remains running. Parent secret variables will be cleared when this script exits.'
}
catch {
    Write-Error $_
    if ($backendProcess -and -not $backendProcess.HasExited) {
        try { $backendProcess.Kill() } catch { }
    }
    exit 1
}
finally {
    $connectionString = $null
    $password = $null
    $apiKey = $null
    if ($securePassword) { $securePassword.Dispose(); $securePassword = $null }
    if ($secureApiKey) { $secureApiKey.Dispose(); $secureApiKey = $null }
    if ($helperRoot -and (Test-Path -LiteralPath $helperRoot)) {
        Remove-Item -LiteralPath $helperRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
    Remove-Item Env:CDTN_PREFLIGHT_MODE -ErrorAction SilentlyContinue
    Remove-Item Env:CDTN_PREFLIGHT_BASE -ErrorAction SilentlyContinue
    Remove-Item Env:CDTN_PREFLIGHT_PASSWORD -ErrorAction SilentlyContinue
    Remove-Item Env:CDTN_PREFLIGHT_CONNECTION -ErrorAction SilentlyContinue
}
