[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$releaseDir = Join-Path $repoRoot '.tmp\CDTN_5M9_T3\CDTN_BE\CDTN.API\bin\Release\net8.0'
$dotnet = 'C:\Program Files\dotnet\dotnet.exe'
$caPath = 'C:\Users\thain\Documents\CDTN-TLS\ca.pem'
$expectedDatabase = 'cdtn_5m6_fresh_test'
$databaseUser = 'cdtn_app'
$apiBase = 'http://127.0.0.1:5150'
$helperRoot = Join-Path $env:TEMP ("CDTN_5M9_W_" + $PID)
$reportPath = Join-Path (Split-Path $repoRoot -Parent) 'docs\5M9_W_AI_MOCK_END_TO_END_REPORT.md'
$dbPassword = $null; $secureDbPassword = $null; $fixturePassword = $null
$fixture = $null; $status = 'BLOCKED'; $failure = $null

function New-Helper {
    New-Item -ItemType Directory -Path $helperRoot -Force | Out-Null
    Get-ChildItem -LiteralPath $releaseDir -File | Copy-Item -Destination $helperRoot -Force
    $source = @'
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using BCrypt.Net;
using CDTN.BLL.Auth;
using CDTN.DAL;
using CDTN.DAL.Entities;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;

internal static class Program
{
    private const string Database = "cdtn_5m6_fresh_test";
    private const string DbUser = "cdtn_app";

    private static async Task<string> Scalar(MySqlConnection c, string sql)
    { await using var q = c.CreateCommand(); q.CommandText = sql; return Convert.ToString(await q.ExecuteScalarAsync()) ?? ""; }

    public static async Task<int> Main()
    {
        try
        {
            var dbPassword = Environment.GetEnvironmentVariable("CDTN_W_DB_PASSWORD") ?? throw new InvalidOperationException("Missing DB password.");
            var fixturePassword = Environment.GetEnvironmentVariable("CDTN_W_FIXTURE_PASSWORD") ?? throw new InvalidOperationException("Missing fixture password.");
            var ca = Environment.GetEnvironmentVariable("CDTN_W_CA") ?? throw new InvalidOperationException("Missing CA path.");
            var builder = new MySqlConnectionStringBuilder { Server="127.0.0.1", Port=3306, UserID=DbUser, Password=dbPassword, Database=Database, SslMode=MySqlSslMode.VerifyCA, SslCa=ca };
            if (builder.Database != Database || builder.UserID != DbUser || builder.Port != 3306 || builder.SslMode != MySqlSslMode.VerifyCA) throw new InvalidOperationException("Unsafe connection target.");
            await using var checkConnection = new MySqlConnection(builder.ConnectionString); await checkConnection.OpenAsync();
            var actualDb = await Scalar(checkConnection, "SELECT DATABASE()");
            var actualUser = await Scalar(checkConnection, "SELECT USER()");
            var currentUser = await Scalar(checkConnection, "SELECT CURRENT_USER()");
            if (actualDb != Database || !actualUser.StartsWith(DbUser + "@", StringComparison.OrdinalIgnoreCase) || currentUser != DbUser + "@localhost") throw new InvalidOperationException("Database/account identity check failed.");
            Console.WriteLine("DATABASE=" + actualDb);
            Console.WriteLine("USER=" + actualUser);
            Console.WriteLine("CURRENT_USER=" + currentUser);
            Console.WriteLine("VERSION=" + await Scalar(checkConnection, "SELECT VERSION()"));
            await using (var grants = checkConnection.CreateCommand())
            {
                grants.CommandText = "SHOW GRANTS FOR CURRENT_USER()";
                await using var reader = await grants.ExecuteReaderAsync();
                var canWrite = false;
                while (await reader.ReadAsync())
                {
                    var value = reader.GetString(0);
                    canWrite |= value.Contains("ALL PRIVILEGES", StringComparison.OrdinalIgnoreCase)
                        || (value.Contains("INSERT", StringComparison.OrdinalIgnoreCase) && value.Contains("UPDATE", StringComparison.OrdinalIgnoreCase));
                }
                if (!canWrite) throw new InvalidOperationException("cdtn_app does not expose INSERT/UPDATE privileges required for the approved fixture.");
            }
            var options = new DbContextOptionsBuilder<AppDbContext>();
            DbSetup.Configure(options, builder.ConnectionString);
            await using var db = new AppDbContext(options.Options);
            var pending = (await db.Database.GetPendingMigrationsAsync()).ToArray();
            if (pending.Length != 0) throw new InvalidOperationException("Pending migrations detected: " + string.Join(',', pending));
            var now = DateTime.UtcNow;
            var prefix = "5M9_TEST_" + now.ToString("yyyyMMddHHmmssfff");
            await using var tx = await db.Database.BeginTransactionAsync();
            var faculty = await db.Faculties.OrderBy(x => x.Id).FirstOrDefaultAsync();
            var createdFaculty = false;
            if (faculty is null)
            {
                faculty = new Faculty { Code = (prefix + "FAC")[..Math.Min(30, (prefix + "FAC").Length)], Name = prefix + " test faculty", CreatedAt = now, UpdatedAt = now };
                db.Faculties.Add(faculty);
                await db.SaveChangesAsync();
                createdFaculty = true;
            }
            var hash = new BCryptPasswordHasher(4);
            var lecturer = new User { Username = prefix + "LECTURER", PasswordHash = hash.Hash(fixturePassword), FullName = prefix + " lecturer", Role = UserRole.Lecturer, FacultyId = faculty.Id, IsActive = true, MustChangePassword = false, PasswordChangedAt = now };
            var student = new User { Username = prefix + "STUDENT", PasswordHash = hash.Hash(fixturePassword), FullName = prefix + " student", Role = UserRole.Student, FacultyId = faculty.Id, IsActive = true, MustChangePassword = false, PasswordChangedAt = now };
            db.Users.AddRange(lecturer, student); await db.SaveChangesAsync();
            var lecturerProfile = new Lecturer { UserId = lecturer.Id, LecturerCode = (prefix + "L")[..Math.Min(30, (prefix + "L").Length)] };
            var studentProfile = new Student { UserId = student.Id, StudentCode = (prefix + "S")[..Math.Min(30, (prefix + "S").Length)] };
            db.Lecturers.Add(lecturerProfile); db.Students.Add(studentProfile); await db.SaveChangesAsync();
            var cls = new TopicClass { Code = (prefix + "C")[..Math.Min(30, (prefix + "C").Length)], Name = prefix + " AI MOCK class", Semester = "1", AcademicYear = "2026", FacultyId = faculty.Id, MainLecturerId = lecturer.Id, Status = ClassStatus.Open, RegistrationStart = now.AddMinutes(-10), RegistrationEnd = now.AddHours(2), MinGroupSize = 1, MaxGroupSize = 3, AllowProposal = true, ApprovalPolicy = ApprovalPolicy.GroupLeader, CreatedById = lecturer.Id };
            db.TopicClasses.Add(cls); await db.SaveChangesAsync();
            var lecturerGroup = new LecturerGroup { ClassId = cls.Id, Name = prefix + " AI MOCK lecturer group", IsActive = true, CreatedById = lecturer.Id };
            db.LecturerGroups.Add(lecturerGroup); await db.SaveChangesAsync();
            db.LecturerGroupMembers.Add(new LecturerGroupMember { GroupId = lecturerGroup.Id, LecturerId = lecturer.Id, Role = LecturerGroupRole.Leader, AssignedById = lecturer.Id, AssignedAt = now });
            db.ClassStudents.Add(new ClassStudent { ClassId = cls.Id, StudentId = student.Id, AddedById = lecturer.Id, AddedAt = now });
            await db.SaveChangesAsync(); await tx.CommitAsync();
            var result = new { Prefix = prefix, FacultyId = faculty.Id, StudentId = student.Id, StudentUsername = student.Username, ClassId = cls.Id, LecturerGroupId = lecturerGroup.Id, FacultyCreated = createdFaculty, RecordsCreated = 8 + (createdFaculty ? 1 : 0) };
            Console.WriteLine("FIXTURE_JSON=" + JsonSerializer.Serialize(result));
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine("FIXTURE_ERROR_TYPE=" + ex.GetType().FullName); Console.Error.WriteLine("FIXTURE_ERROR=" + ex.Message); return 90; }
    }
}
'@
    $sourcePath = Join-Path $helperRoot 'Fixture.cs'
    [IO.File]::WriteAllText($sourcePath, $source, [Text.Encoding]::UTF8)
    $dotnetRoot = Split-Path -Parent $dotnet
    $packRoot = Join-Path $dotnetRoot 'packs\Microsoft.NETCore.App.Ref'
    $refPack = Get-ChildItem -LiteralPath $packRoot -Directory | Where-Object { Test-Path (Join-Path $_.FullName 'ref\net8.0') } | Sort-Object Name -Descending | Select-Object -First 1
    if (-not $refPack) { throw 'Missing .NET 8 reference pack.' }
    $refs = Get-ChildItem (Join-Path $refPack.FullName 'ref\net8.0') -Filter '*.dll' -File
    $locals = Get-ChildItem $helperRoot -Filter '*.dll' -File
    $compiler = Join-Path $dotnetRoot 'sdk\8.0.403\Roslyn\bincore\csc.dll'
    $helperDll = Join-Path $helperRoot 'Fixture.dll'
    $args = @($compiler,'/noconfig','/nostdlib+','/target:exe','/langversion:latest','/nullable:enable',('/out:' + $helperDll)); foreach($r in $refs){$args+=('/r:'+$r.FullName)}; foreach($r in $locals){$args+=('/r:'+$r.FullName)}; $args+=$sourcePath
    $compile = @(& $dotnet @args 2>&1 | ForEach-Object { [string]$_ }); if($LASTEXITCODE -ne 0){throw ('Fixture helper compile failed: '+($compile -join ' '))}
    $runtime = @(& $dotnet --list-runtimes | Select-String '^Microsoft.NETCore.App 8\.') | Select-Object -Last 1
    $aspnet = @(& $dotnet --list-runtimes | Select-String '^Microsoft.AspNetCore.App 8\.') | Select-Object -Last 1
    $config = @{runtimeOptions=@{tfm='net8.0';frameworks=@(@{name='Microsoft.NETCore.App';version=$runtime.ToString().Split(' ')[1]},@{name='Microsoft.AspNetCore.App';version=$aspnet.ToString().Split(' ')[1]})}}|ConvertTo-Json -Depth 4
    [IO.File]::WriteAllText((Join-Path $helperRoot 'Fixture.runtimeconfig.json'),$config,[Text.Encoding]::UTF8)
    return $helperDll
}

function Invoke-Helper([string]$dll) {
    $start=[Diagnostics.ProcessStartInfo]::new();$start.FileName=$dotnet;$start.Arguments='"'+$dll+'"';$start.WorkingDirectory=$helperRoot;$start.UseShellExecute=$false;$start.CreateNoWindow=$true;$start.RedirectStandardOutput=$true;$start.RedirectStandardError=$true
    $start.EnvironmentVariables['CDTN_W_DB_PASSWORD']=$dbPassword;$start.EnvironmentVariables['CDTN_W_FIXTURE_PASSWORD']=$fixturePassword;$start.EnvironmentVariables['CDTN_W_CA']=$caPath
    $p=[Diagnostics.Process]::new();$p.StartInfo=$start;[void]$p.Start();$o=$p.StandardOutput.ReadToEnd();$e=$p.StandardError.ReadToEnd();$p.WaitForExit();[pscustomobject]@{ExitCode=$p.ExitCode;StdOut=$o;StdErr=$e}
}

try {
    if(-not(Test-Path $dotnet)){throw 'x64 dotnet not found.'}; if(-not(Test-Path $releaseDir)){throw 'Release artifact directory missing.'}; if(-not(Test-Path $caPath)){throw 'CA certificate missing.'}
    $connector=(Get-Item (Join-Path $releaseDir 'MySqlConnector.dll')).VersionInfo.ProductVersion; if($connector -notlike '2.3.5*'){throw "Expected MySqlConnector 2.3.5; detected $connector"}
    $secureDbPassword=Read-Host "Current password for $databaseUser@localhost (SecureString)" -AsSecureString; $ptr=[Runtime.InteropServices.Marshal]::SecureStringToBSTR($secureDbPassword);try{$dbPassword=[Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptr)}finally{[Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptr)}
    $fixturePassword='5M9!'+[Guid]::NewGuid().ToString('N')+'aA1'; $helper=New-Helper; $r=Invoke-Helper $helper; if($r.ExitCode -ne 0){throw (($r.StdErr -split "`r?`n"|Where-Object{$_})-join ' ')}
    $line=$r.StdOut -split "`r?`n"|Where-Object{$_ -like 'FIXTURE_JSON=*'}|Select-Object -First 1; if(-not$line){throw 'Fixture helper returned no fixture identity.'}; $fixture=$line.Substring(13)|ConvertFrom-Json; Write-Host "Fixture created: StudentId=$($fixture.StudentId), ClassId=$($fixture.ClassId), LecturerGroupId=$($fixture.LecturerGroupId)"
    $login=Invoke-RestMethod -Method Post -Uri ($apiBase+'/api/auth/login') -ContentType 'application/json' -Body (@{username=$fixture.StudentUsername;password=$fixturePassword}|ConvertTo-Json)
    $token=$login.data.accessToken; if([string]::IsNullOrWhiteSpace($token)){throw 'Login response did not contain accessToken.'}
    $payload=@{field='software engineering';technologies='ASP.NET Core, Vue.js';difficulty='MEDIUM';initialIdea='AI-assisted topic discovery';problemStatement='Students need structured topic ideas';additionalRequirements='Return concise testable suggestions'}|ConvertTo-Json
    $headers=@{Authorization='Bearer '+$token};$ai=Invoke-RestMethod -Method Post -Uri ($apiBase+"/api/student/classes/$($fixture.ClassId)/lecturer-groups/$($fixture.LecturerGroupId)/ai/topic-suggestions") -Headers $headers -ContentType 'application/json' -Body $payload
    $suggestions=@($ai.data.suggestions); if($suggestions.Count -ne 3){throw "Expected 3 MOCK suggestions; received $($suggestions.Count)."}; if(-not($suggestions[0].title -like '*software engineering*')){throw 'Unexpected provider response.'}
    $status='PASS';Write-Host 'LOGIN=PASS';Write-Host 'AI_MOCK=PASS (3 suggestions; no Proposal submitted)'
}
catch{$failure=$_.Exception.Message;Write-Error $failure}
finally{
    $lines=@('# 5M9-W — AI MOCK End-to-End Report','',('- Generated: '+(Get-Date -Format 'yyyy-MM-dd HH:mm:ss zzz')),('- Status: **'+$status+'**'),'- Database: `cdtn_5m6_fresh_test` only','- Provider: MOCK expected; no OpenAI call was made by this script.','- Proposal submission: not performed.','')
    if($fixture){$lines+=@('## Fixture','',('- Prefix: `'+$fixture.Prefix+'`'),('- Student ID: '+$fixture.StudentId),('- Student username: `'+$fixture.StudentUsername+'`'),('- Class ID: '+$fixture.ClassId),('- Lecturer Group ID: '+$fixture.LecturerGroupId),('- Records created: '+$fixture.RecordsCreated))}
    if($failure){$lines+=@('','## Failure','',('`'+$failure.Replace('`','')+'`'))};$lines+=@('','No password, hash, JWT or connection string is included. Fixture data is retained in the approved test database; no Topic, TopicRequest, Assignment or Notification was created.')
    [IO.File]::WriteAllLines($reportPath,$lines,[Text.Encoding]::UTF8);$dbPassword=$null;$fixturePassword=$null;if($secureDbPassword){$secureDbPassword.Dispose()};Remove-Item Env:CDTN_W_DB_PASSWORD,Env:CDTN_W_FIXTURE_PASSWORD,Env:CDTN_W_CA -ErrorAction SilentlyContinue;if(Test-Path $helperRoot){Remove-Item $helperRoot -Recurse -Force -ErrorAction SilentlyContinue}
}
Write-Host "Report: $reportPath";if($status -ne 'PASS'){exit 1}
