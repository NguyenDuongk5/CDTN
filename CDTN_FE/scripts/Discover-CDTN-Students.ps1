[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'

# Read-only discovery for the AI MOCK integration account.  The password is
# accepted only as a SecureString and is passed to a short-lived child process;
# it is never written to a file, output, report, or User Secrets.
$repoRoot = Split-Path -Parent $PSScriptRoot
$releaseDir = Join-Path $repoRoot '.tmp\CDTN_5M9_T3\CDTN_BE\CDTN.API\bin\Release\net8.0'
$dotnet = 'C:\Program Files\dotnet\dotnet.exe'
$caPath = 'C:\Users\thain\Documents\CDTN-TLS\ca.pem'
$expectedDatabase = 'cdtn_5m6_fresh_test'
$databaseUser = 'cdtn_app'
$helperRoot = Join-Path $env:TEMP ("CDTN_StudentDiscovery_" + $PID)
$password = $null
$securePassword = $null
$connectionString = $null
$reportPath = Join-Path (Split-Path $repoRoot -Parent) 'docs\5M9_V2A_STUDENT_DISCOVERY_REPORT.md'
$rows = @()
$status = 'BLOCKED'
$failure = $null

function Invoke-DiscoveryHelper {
    param([Parameter(Mandatory = $true)][string]$HelperDll)

    $start = [Diagnostics.ProcessStartInfo]::new()
    $start.FileName = $dotnet
    $start.Arguments = '"' + $HelperDll + '"'
    $start.WorkingDirectory = $helperRoot
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    $start.EnvironmentVariables['CDTN_DISCOVERY_PASSWORD'] = $password

    $process = [Diagnostics.Process]::new()
    $process.StartInfo = $start
    [void]$process.Start()
    $stdout = $process.StandardOutput.ReadToEnd()
    $stderr = $process.StandardError.ReadToEnd()
    $process.WaitForExit()
    [pscustomobject]@{ ExitCode = $process.ExitCode; StdOut = $stdout; StdErr = $stderr }
}

function New-DiscoveryHelper {
    New-Item -ItemType Directory -Path $helperRoot -Force | Out-Null
    Get-ChildItem -LiteralPath $releaseDir -File | Copy-Item -Destination $helperRoot -Force

    $source = @'
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using MySqlConnector;

internal static class Program
{
    private const string Database = "cdtn_5m6_fresh_test";
    private const string User = "cdtn_app";

    private static string Text(MySqlDataReader reader, string name) =>
        reader[name] is DBNull ? "" : Convert.ToString(reader[name]) ?? "";

    private static async Task<string> Scalar(MySqlConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToString(await command.ExecuteScalarAsync()) ?? "";
    }

    public static async Task<int> Main()
    {
        try
        {
            var password = Environment.GetEnvironmentVariable("CDTN_DISCOVERY_PASSWORD")
                ?? throw new InvalidOperationException("Password was not supplied.");
            var ca = Environment.GetEnvironmentVariable("CDTN_DISCOVERY_CA")
                ?? throw new InvalidOperationException("CA path was not supplied.");

            var builder = new MySqlConnectionStringBuilder
            {
                Server = "127.0.0.1",
                Port = 3306,
                UserID = User,
                Password = password,
                Database = Database,
                SslMode = MySqlSslMode.VerifyCA,
                SslCa = ca,
                AllowUserVariables = false
            };

            if (!string.Equals(builder.Database, Database, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(builder.UserID, User, StringComparison.OrdinalIgnoreCase) ||
                builder.SslMode != MySqlSslMode.VerifyCA || builder.Port != 3306 ||
                !string.Equals(builder.Server, "127.0.0.1", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Connection target validation failed.");

            await using var connection = new MySqlConnection(builder.ConnectionString);
            await connection.OpenAsync();
            var actualDatabase = await Scalar(connection, "SELECT DATABASE()");
            if (!string.Equals(actualDatabase, Database, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Unexpected database returned by SELECT DATABASE().");

            var actualUser = await Scalar(connection, "SELECT USER()");
            var currentUser = await Scalar(connection, "SELECT CURRENT_USER()");
            if (!actualUser.StartsWith(User + "@", StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(currentUser, User + "@localhost", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Unexpected MySQL account identity.");

            Console.WriteLine("DATABASE=" + actualDatabase);
            Console.WriteLine("USER=" + actualUser);
            Console.WriteLine("CURRENT_USER=" + currentUser);
            Console.WriteLine("VERSION=" + await Scalar(connection, "SELECT VERSION()"));

            await using (var status = connection.CreateCommand())
            {
                status.CommandText = "SHOW SESSION STATUS WHERE Variable_name IN ('Ssl_version','Ssl_cipher')";
                await using var reader = await status.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                    Console.WriteLine(reader.GetString(0) + "=" + reader.GetString(1));
            }

            // All predicates mirror the read-side facts used by the AI endpoint.
            // The API remains the final authorization decision after login.
            const string sql = @"
SELECT u.id AS student_id,
       u.username,
       u.email,
       u.is_active AS user_active,
       s.student_code,
       cs.class_id,
       tc.status AS class_status,
       tc.allow_proposal,
       cs.removed_at,
       lg.id AS lecturer_group_id,
       lg.is_active AS lecturer_group_active,
       EXISTS (
           SELECT 1 FROM student_group_members sgm
           JOIN student_groups sg ON sg.id = sgm.group_id
           WHERE sgm.class_id = cs.class_id
             AND sgm.student_id = u.id
             AND sgm.left_at IS NULL
             AND sg.status = 'ACTIVE'
       ) AS has_active_student_group,
       (
           u.is_active = 1
           AND cs.removed_at IS NULL
           AND lg.is_active = 1
           AND tc.status = 'OPEN'
           AND tc.allow_proposal = 1
           AND tc.registration_start IS NOT NULL
           AND tc.registration_end IS NOT NULL
           AND UTC_TIMESTAMP() >= tc.registration_start
           AND UTC_TIMESTAMP() < tc.registration_end
           AND NOT EXISTS (
               SELECT 1 FROM student_group_members sgm2
               JOIN student_groups sg2 ON sg2.id = sgm2.group_id
               WHERE sgm2.class_id = cs.class_id
                 AND sgm2.student_id = u.id
                 AND sgm2.left_at IS NULL
                 AND sg2.status = 'ACTIVE'
           )
       ) AS eligible_by_data
FROM users u
JOIN students s ON s.user_id = u.id
JOIN class_students cs ON cs.student_id = u.id
JOIN topic_classes tc ON tc.id = cs.class_id
JOIN lecturer_groups lg ON lg.class_id = cs.class_id
WHERE u.role = 'STUDENT'
  AND u.is_active = 1
ORDER BY u.id, cs.class_id, lg.id";

            var result = new List<Dictionary<string, object?>>();
            await using (var command = connection.CreateCommand())
            {
                command.CommandText = sql;
                await using var reader = await command.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    result.Add(new Dictionary<string, object?>
                    {
                        ["studentId"] = Text(reader, "student_id"),
                        ["username"] = Text(reader, "username"),
                        ["email"] = Text(reader, "email"),
                        ["userActive"] = Text(reader, "user_active"),
                        ["studentCode"] = Text(reader, "student_code"),
                        ["classId"] = Text(reader, "class_id"),
                        ["classStatus"] = Text(reader, "class_status"),
                        ["allowProposal"] = Text(reader, "allow_proposal"),
                        ["classStudentRemovedAt"] = Text(reader, "removed_at"),
                        ["lecturerGroupId"] = Text(reader, "lecturer_group_id"),
                        ["lecturerGroupActive"] = Text(reader, "lecturer_group_active"),
                        ["hasActiveStudentGroup"] = Text(reader, "has_active_student_group"),
                        ["eligibleByData"] = Text(reader, "eligible_by_data")
                    });
                }
            }

            Console.WriteLine("RESULT_JSON=" + JsonSerializer.Serialize(result));

            var stats = new Dictionary<string, object?>();
            await using (var countCommand = connection.CreateCommand())
            {
                countCommand.CommandText = "SELECT role, is_active, COUNT(*) AS total FROM users GROUP BY role, is_active ORDER BY role, is_active";
                var userCounts = new List<Dictionary<string, object?>>();
                await using var countReader = await countCommand.ExecuteReaderAsync();
                while (await countReader.ReadAsync())
                    userCounts.Add(new Dictionary<string, object?> { ["role"] = Text(countReader, "role"), ["isActive"] = Text(countReader, "is_active"), ["total"] = Text(countReader, "total") });
                stats["usersByRoleAndActive"] = userCounts;
            }
            async Task<string> Count(string sql)
            {
                await using var command = connection.CreateCommand();
                command.CommandText = sql;
                return Convert.ToString(await command.ExecuteScalarAsync()) ?? "0";
            }
            stats["activeStudentUsers"] = await Count("SELECT COUNT(*) FROM users WHERE role = 'STUDENT' AND is_active = 1");
            stats["studentProfiles"] = await Count("SELECT COUNT(*) FROM students");
            stats["studentsWithClassStudent"] = await Count("SELECT COUNT(DISTINCT s.user_id) FROM students s JOIN class_students cs ON cs.student_id = s.user_id");
            stats["openAllowProposalClasses"] = await Count("SELECT COUNT(*) FROM topic_classes WHERE status = 'OPEN' AND allow_proposal = 1");
            stats["activeLecturerGroups"] = await Count("SELECT COUNT(*) FROM lecturer_groups WHERE is_active = 1");
            stats["studentsWithActiveMembership"] = await Count("SELECT COUNT(DISTINCT sgm.student_id) FROM student_group_members sgm JOIN student_groups sg ON sg.id = sgm.group_id WHERE sgm.left_at IS NULL AND sg.status = 'ACTIVE'");
            Console.WriteLine("STATS_JSON=" + JsonSerializer.Serialize(stats));
            Console.WriteLine("SELECT_ONLY=true");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("DISCOVERY_ERROR_TYPE=" + ex.GetType().FullName);
            Console.Error.WriteLine("DISCOVERY_ERROR=" + ex.Message);
            return 90;
        }
    }
}
'@
    $sourcePath = Join-Path $helperRoot 'StudentDiscovery.cs'
    [IO.File]::WriteAllText($sourcePath, $source, [Text.Encoding]::UTF8)

    $dotnetRoot = Split-Path -Parent $dotnet
    $packRoot = Join-Path $dotnetRoot 'packs\Microsoft.NETCore.App.Ref'
    $refPack = Get-ChildItem -LiteralPath $packRoot -Directory -ErrorAction SilentlyContinue |
        Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName 'ref\net8.0') } |
        Sort-Object { try { [version]$_.Name } catch { [version]'0.0' } } -Descending |
        Select-Object -First 1
    if (-not $refPack) { throw "Missing .NET 8 reference pack under $packRoot." }
    $refAssemblies = Get-ChildItem -LiteralPath (Join-Path $refPack.FullName 'ref\net8.0') -Filter '*.dll' -File
    $localAssemblies = Get-ChildItem -LiteralPath $helperRoot -Filter '*.dll' -File
    $compiler = Join-Path $dotnetRoot 'sdk\8.0.403\Roslyn\bincore\csc.dll'
    if (-not (Test-Path -LiteralPath $compiler)) { throw "Roslyn compiler not found: $compiler" }
    $helperDll = Join-Path $helperRoot 'StudentDiscovery.dll'
    $args = @($compiler, '/noconfig', '/nostdlib+', '/target:exe', '/langversion:latest', '/nullable:enable', ('/out:' + $helperDll))
    foreach ($assembly in $refAssemblies) { $args += ('/r:' + $assembly.FullName) }
    foreach ($assembly in $localAssemblies) { $args += ('/r:' + $assembly.FullName) }
    $args += $sourcePath
    $compile = @(& $dotnet @args 2>&1 | ForEach-Object { [string]$_ })
    if ($LASTEXITCODE -ne 0) { throw ('Discovery helper compilation failed: ' + ($compile -join ' ')) }

    $runtime = @(& $dotnet --list-runtimes | Select-String '^Microsoft.NETCore.App 8\.') | Select-Object -Last 1
    $aspnet = @(& $dotnet --list-runtimes | Select-String '^Microsoft.AspNetCore.App 8\.') | Select-Object -Last 1
    if (-not $runtime -or -not $aspnet) { throw 'Both .NET 8 and ASP.NET Core 8 runtimes are required.' }
    $runtimeConfig = @{ runtimeOptions = @{ tfm = 'net8.0'; frameworks = @(
        @{ name = 'Microsoft.NETCore.App'; version = $runtime.ToString().Split(' ')[1] },
        @{ name = 'Microsoft.AspNetCore.App'; version = $aspnet.ToString().Split(' ')[1] }
    ) } } | ConvertTo-Json -Depth 4
    [IO.File]::WriteAllText((Join-Path $helperRoot 'StudentDiscovery.runtimeconfig.json'), $runtimeConfig, [Text.Encoding]::UTF8)
    return $helperDll
}

try {
    if (-not (Test-Path -LiteralPath $dotnet)) { throw 'x64 dotnet.exe not found.' }
    if (-not [Environment]::Is64BitProcess) { throw 'Use x64 PowerShell.' }
    if (-not (Test-Path -LiteralPath $releaseDir)) { throw "Release directory not found: $releaseDir" }
    if (-not (Test-Path -LiteralPath $caPath)) { throw "CA file not found: $caPath" }
    $connector = Get-Item (Join-Path $releaseDir 'MySqlConnector.dll')
    $version = $connector.VersionInfo.ProductVersion
    if ($version -notlike '2.3.5*') { throw "Release MySqlConnector 2.3.5 required; detected $version" }
    Write-Host "Using MySqlConnector $version and database $expectedDatabase."
    Write-Host "Enter the current password for $databaseUser@localhost (SecureString; not saved or logged)."
    $securePassword = Read-Host 'MySQL password' -AsSecureString
    $ptr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($securePassword)
    try { $password = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptr) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptr) }

    $helperDll = New-DiscoveryHelper
    $env:CDTN_DISCOVERY_CA = $caPath
    $result = Invoke-DiscoveryHelper -HelperDll $helperDll
    $output = @($result.StdOut -split "`r?`n" | Where-Object { $_ })
    if ($result.ExitCode -ne 0) { throw (($result.StdErr -split "`r?`n" | Where-Object { $_ }) -join ' ') }
    if (($output | Where-Object { $_ -eq "DATABASE=$expectedDatabase" }).Count -ne 1) { throw 'Database identity check failed.' }
    $jsonLine = $output | Where-Object { $_ -like 'RESULT_JSON=*' } | Select-Object -First 1
    if ($jsonLine) {
        $parsedRows = $jsonLine.Substring(12) | ConvertFrom-Json
        # PowerShell represents JSON [] as a one-element array containing $null.
        # Normalize it so an empty result cannot become a blank candidate row.
        if ($null -eq $parsedRows) { $rows = @() }
        else { $rows = @($parsedRows | Where-Object { $null -ne $_ }) }
    }
    $statsLine = $output | Where-Object { $_ -like 'STATS_JSON=*' } | Select-Object -First 1
    $statsObject = $null
    if ($statsLine) { $statsObject = $statsLine.Substring(11) | ConvertFrom-Json }
    $status = 'PASS'
    Write-Host ($output | Where-Object { $_ -notlike 'RESULT_JSON=*' } | Out-String)
    if ($rows.Count -eq 0) { Write-Host 'No active Student candidates matched the read-only query.' }
    else {
        $rows | Format-Table studentId,username,email,userActive,studentCode,classId,lecturerGroupId,classStatus,lecturerGroupActive,hasActiveStudentGroup,eligibleByData -AutoSize
    }
}
catch {
    $failure = $_.Exception.Message
    Write-Error $failure
}
finally {
    $reportLines = @(
        '# 5M9-V2A — Student Discovery Report',
        '',
        ('- Generated: ' + (Get-Date -Format 'yyyy-MM-dd HH:mm:ss zzz')),
        ('- Status: **' + $status + '**'),
        '- Database target: `cdtn_5m6_fresh_test` only',
        '- Account: `cdtn_app@localhost` (password omitted)',
        '- TLS: `VerifyCA` with the configured CA path (secret material omitted)',
        '- Access mode: SELECT only; no fixture, migration, seed, or write operation.',
        '',
        '## Authorization basis',
        '',
        'The AI endpoint requires an authenticated active Student, an active Student profile, effective ClassStudent access, an active lecturer group belonging to the class, an OPEN class with AllowProposal and an active registration window, and no active student-group membership in that class. The API remains the final authorization check after login.',
        '',
        '## Candidates',
        ''
    )
    if ($rows.Count -gt 0) {
        $reportLines += '| Student ID | Username | Email | Student code | Class | Lecturer group | Class status | Active group membership | Eligible by read-only data |'
        $reportLines += '|---:|---|---|---|---:|---:|---|---|---|'
        foreach ($row in $rows) {
            $reportLines += ('| {0} | {1} | {2} | {3} | {4} | {5} | {6} | {7} | {8} |' -f $row.studentId,$row.username,$row.email,$row.studentCode,$row.classId,$row.lecturerGroupId,$row.classStatus,$row.hasActiveStudentGroup,$row.eligibleByData)
        }
    } else { $reportLines += 'No candidate rows were returned, or discovery was blocked before the SELECT completed.' }
    if ($failure) { $reportLines += @('', '## Error', '', ('`' + $failure.Replace('`','') + '`')) }
    if ($statsObject) {
        $reportLines += @('', '## Read-only diagnostic counts', '', '```json', ($statsObject | ConvertTo-Json -Depth 8), '```')
    }
    $reportLines += @('', 'No password, password hash, token, or connection string was written to this report.')
    [IO.File]::WriteAllLines($reportPath, $reportLines, [Text.Encoding]::UTF8)
    $connectionString = $null
    $password = $null
    if ($securePassword) { $securePassword.Dispose(); $securePassword = $null }
    Remove-Item Env:CDTN_DISCOVERY_CA -ErrorAction SilentlyContinue
    Remove-Item Env:CDTN_DISCOVERY_PASSWORD -ErrorAction SilentlyContinue
    if ($helperRoot -and (Test-Path -LiteralPath $helperRoot)) { Remove-Item -LiteralPath $helperRoot -Recurse -Force -ErrorAction SilentlyContinue }
}

Write-Host "Report: $reportPath"
if ($status -eq 'BLOCKED') { exit 1 }
