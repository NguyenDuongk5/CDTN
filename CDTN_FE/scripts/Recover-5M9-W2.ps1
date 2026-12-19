[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$releaseDir = Join-Path $repoRoot '.tmp\CDTN_5M9_T3\CDTN_BE\CDTN.API\bin\Release\net8.0'
$dotnet = 'C:\Program Files\dotnet\dotnet.exe'
$caPath = 'C:\Users\thain\Documents\CDTN-TLS\ca.pem'
$database = 'cdtn_5m6_fresh_test'; $dbUser = 'cdtn_app'; $apiBase = 'http://127.0.0.1:5150'
$helperRoot = Join-Path $env:TEMP ("CDTN_5M9_W2_" + $PID)
$reportPath = Join-Path (Split-Path $repoRoot -Parent) 'docs\5M9_W2_BACKEND_RECOVERY_AI_MOCK_REPORT.md'
$dbPassword=$null;$newStudentPassword=$null;$secureDb=$null;$secureStudent=$null;$fixture=$null;$status='BLOCKED';$failure=$null

function New-RecoveryHelper {
    New-Item -ItemType Directory -Path $helperRoot -Force | Out-Null
    Get-ChildItem -LiteralPath $releaseDir -File | Copy-Item -Destination $helperRoot -Force
    $source=@'
using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using BCrypt.Net;
using CDTN.BLL.Auth;
using CDTN.DAL;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;

internal static class Program
{
    const string Db="cdtn_5m6_fresh_test", User="cdtn_app";
    static async Task<string> S(MySqlConnection c,string sql){await using var q=c.CreateCommand();q.CommandText=sql;return Convert.ToString(await q.ExecuteScalarAsync())??"";}
    public static async Task<int> Main(){
      try{
        var pass=Environment.GetEnvironmentVariable("CDTN_W2_DB_PASSWORD")??throw new InvalidOperationException("Missing DB password.");
        var newPass=Environment.GetEnvironmentVariable("CDTN_W2_STUDENT_PASSWORD")??throw new InvalidOperationException("Missing Student password.");
        var ca=Environment.GetEnvironmentVariable("CDTN_W2_CA")??throw new InvalidOperationException("Missing CA path.");
        var b=new MySqlConnectionStringBuilder{Server="127.0.0.1",Port=3306,UserID=User,Password=pass,Database=Db,SslMode=MySqlSslMode.VerifyCA,SslCa=ca};
        await using var c=new MySqlConnection(b.ConnectionString);await c.OpenAsync();
        if(await S(c,"SELECT DATABASE()")!=Db)throw new InvalidOperationException("Unexpected database.");
        if(await S(c,"SELECT CURRENT_USER()")!=User+"@localhost")throw new InvalidOperationException("Unexpected MySQL account.");
        var o=new DbContextOptionsBuilder<AppDbContext>();DbSetup.Configure(o,b.ConnectionString);await using var db=new AppDbContext(o.Options);
        if((await db.Database.GetPendingMigrationsAsync()).Any())throw new InvalidOperationException("Pending migrations detected.");
        var u=await db.Users.SingleOrDefaultAsync(x=>x.Id==2&&x.Role==UserRole.Student&&x.IsActive&&x.Username.StartsWith("5M9_TEST_"));
        if(u is null)throw new InvalidOperationException("Fixture Student id=2 with 5M9_TEST_ prefix was not found.");
        var profile=await db.Students.SingleOrDefaultAsync(x=>x.UserId==u.Id)??throw new InvalidOperationException("Fixture Student profile missing.");
        var rel=await db.ClassStudents.SingleOrDefaultAsync(x=>x.StudentId==u.Id&&x.ClassId==1&&x.RemovedAt==null)??throw new InvalidOperationException("Fixture ClassStudent (class 1) missing or removed.");
        var cls=await db.TopicClasses.SingleOrDefaultAsync(x=>x.Id==1)??throw new InvalidOperationException("Fixture class id=1 missing.");
        if(!((cls.Code?.StartsWith("5M9_TEST_",StringComparison.OrdinalIgnoreCase)??false)||(cls.Name?.StartsWith("5M9_TEST_",StringComparison.OrdinalIgnoreCase)??false)))throw new InvalidOperationException("Class id=1 is not a 5M9_TEST_ fixture; refusing to update it.");
        var lg=await db.LecturerGroups.SingleOrDefaultAsync(x=>x.Id==1&&x.ClassId==1&&x.IsActive)??throw new InvalidOperationException("Fixture lecturer group id=1 missing/inactive/wrong class.");
        if(await db.StudentGroupMembers.AnyAsync(x=>x.StudentId==u.Id&&x.ClassId==1&&x.LeftAt==null&&x.Group.Status==StudentGroupStatus.Active))throw new InvalidOperationException("Fixture Student already has an active student group.");
        await using var tx=await db.Database.BeginTransactionAsync();
        var now=DateTime.UtcNow;
        cls.Status=ClassStatus.Open;cls.AllowProposal=true;cls.RegistrationStart=now.AddDays(-1);cls.RegistrationEnd=now.AddDays(7);
        u.PasswordHash=new BCryptPasswordHasher(4).Hash(newPass);u.MustChangePassword=false;u.PasswordChangedAt=now;await db.SaveChangesAsync();await tx.CommitAsync();
        var result=new{StudentId=u.Id,Username=u.Username,StudentCode=profile.StudentCode,ClassId=cls.Id,LecturerGroupId=lg.Id,FacultyId=u.FacultyId};Console.WriteLine("FIXTURE_JSON="+JsonSerializer.Serialize(result));return 0;
      }catch(Exception ex){Console.Error.WriteLine("RECOVERY_ERROR_TYPE="+ex.GetType().FullName);Console.Error.WriteLine("RECOVERY_ERROR="+ex.Message);return 90;}
    }
}
'@
    $src=Join-Path $helperRoot 'Recovery.cs';[IO.File]::WriteAllText($src,$source,[Text.Encoding]::UTF8)
    $dotnetRoot=Split-Path -Parent $dotnet;$packRoot=Join-Path $dotnetRoot 'packs\Microsoft.NETCore.App.Ref';$pack=Get-ChildItem $packRoot -Directory|Where-Object{Test-Path(Join-Path $_.FullName 'ref\net8.0')}|Sort-Object Name -Descending|Select-Object -First 1;if(-not$pack){throw 'Missing .NET 8 reference pack.'}
    $refs=Get-ChildItem (Join-Path $pack.FullName 'ref\net8.0') -Filter '*.dll' -File;$locals=Get-ChildItem $helperRoot -Filter '*.dll' -File;$compiler=Join-Path $dotnetRoot 'sdk\8.0.403\Roslyn\bincore\csc.dll';$dll=Join-Path $helperRoot 'Recovery.dll';$args=@($compiler,'/noconfig','/nostdlib+','/target:exe','/langversion:latest','/nullable:enable',('/out:'+$dll));foreach($x in $refs){$args+=('/r:'+$x.FullName)};foreach($x in $locals){$args+=('/r:'+$x.FullName)};$args+=$src;$compile=@(& $dotnet @args 2>&1|ForEach-Object{[string]$_});if($LASTEXITCODE-ne 0){throw('Recovery helper compile failed: '+($compile-join' '))}
    $rt=@(& $dotnet --list-runtimes|Select-String '^Microsoft.NETCore.App 8\.')|Select-Object -Last 1;$asp=@(& $dotnet --list-runtimes|Select-String '^Microsoft.AspNetCore.App 8\.')|Select-Object -Last 1;$rc=@{runtimeOptions=@{tfm='net8.0';frameworks=@(@{name='Microsoft.NETCore.App';version=$rt.ToString().Split(' ')[1]},@{name='Microsoft.AspNetCore.App';version=$asp.ToString().Split(' ')[1]})}}|ConvertTo-Json -Depth 4;[IO.File]::WriteAllText((Join-Path $helperRoot 'Recovery.runtimeconfig.json'),$rc,[Text.Encoding]::UTF8);return $dll
}
function Invoke-RecoveryHelper([string]$dll){$s=[Diagnostics.ProcessStartInfo]::new();$s.FileName=$dotnet;$s.Arguments='"'+$dll+'"';$s.WorkingDirectory=$helperRoot;$s.UseShellExecute=$false;$s.CreateNoWindow=$true;$s.RedirectStandardOutput=$true;$s.RedirectStandardError=$true;$s.EnvironmentVariables['CDTN_W2_DB_PASSWORD']=$dbPassword;$s.EnvironmentVariables['CDTN_W2_STUDENT_PASSWORD']=$newStudentPassword;$s.EnvironmentVariables['CDTN_W2_CA']=$caPath;$p=[Diagnostics.Process]::new();$p.StartInfo=$s;[void]$p.Start();$o=$p.StandardOutput.ReadToEnd();$e=$p.StandardError.ReadToEnd();$p.WaitForExit();[pscustomobject]@{ExitCode=$p.ExitCode;StdOut=$o;StdErr=$e}}

try{
  $listen=Get-NetTCPConnection -LocalPort 5150 -State Listen -ErrorAction SilentlyContinue;if(-not$listen){Write-Host 'Backend is not listening; starting safe backend script.';& (Join-Path $PSScriptRoot 'Start-CDTN-AI-Mock.ps1');Start-Sleep 2}
  $sw=Invoke-WebRequest ($apiBase+'/swagger/v1/swagger.json') -UseBasicParsing -TimeoutSec 5;if($sw.StatusCode-ne 200){throw 'Swagger did not return HTTP 200.'}
  if(-not(Test-Path $releaseDir)){throw 'Release artifact missing.'};if(-not(Test-Path $caPath)){throw 'CA certificate missing.'};$v=(Get-Item(Join-Path $releaseDir 'MySqlConnector.dll')).VersionInfo.ProductVersion;if($v-notlike'2.3.5*'){throw "Expected MySqlConnector 2.3.5; detected $v"}
  $secureDb=Read-Host "Current password for $dbUser@localhost (SecureString)" -AsSecureString;$ptr=[Runtime.InteropServices.Marshal]::SecureStringToBSTR($secureDb);try{$dbPassword=[Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptr)}finally{[Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptr)}
  $secureStudent=Read-Host 'New password for existing 5M9_TEST_ Student fixture (SecureString)' -AsSecureString;$ptr=[Runtime.InteropServices.Marshal]::SecureStringToBSTR($secureStudent);try{$newStudentPassword=[Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptr)}finally{[Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptr)}
  $helper=New-RecoveryHelper;$r=Invoke-RecoveryHelper $helper;if($r.ExitCode-ne 0){throw(($r.StdErr -split "`r?`n"|Where-Object{$_})-join' ')};$line=$r.StdOut -split "`r?`n"|Where-Object{$_-like'FIXTURE_JSON=*'}|Select-Object -First 1;if(-not$line){throw'Recovery returned no fixture identity.'};$fixture=$line.Substring(13)|ConvertFrom-Json;Write-Host "Fixture verified: StudentId=$($fixture.StudentId), ClassId=$($fixture.ClassId), LecturerGroupId=$($fixture.LecturerGroupId)"
  $login=Invoke-RestMethod -Method Post -Uri($apiBase+'/api/auth/login') -ContentType 'application/json' -Body(@{username=$fixture.Username;password=$newStudentPassword}|ConvertTo-Json);$token=$login.data.accessToken;if([string]::IsNullOrWhiteSpace($token)){throw'Login response did not contain accessToken.'}
  $payload=@{field='software engineering';technologies='ASP.NET Core, Vue.js';difficulty='MEDIUM';initialIdea='AI-assisted topic discovery';problemStatement='Students need structured topic ideas';additionalRequirements='Return concise testable suggestions'}|ConvertTo-Json;$ai=Invoke-RestMethod -Method Post -Uri($apiBase+"/api/student/classes/$($fixture.ClassId)/lecturer-groups/$($fixture.LecturerGroupId)/ai/topic-suggestions") -Headers @{Authorization='Bearer '+$token} -ContentType 'application/json' -Body $payload;$suggestions=@($ai.data.suggestions);if($suggestions.Count-ne 3){throw "Expected 3 suggestions; received $($suggestions.Count)."};if(-not($suggestions[0].title-like'*software engineering*')){throw'Unexpected AI response; MOCK signature not found.'};$status='PASS';Write-Host 'LOGIN=PASS';Write-Host 'AI_MOCK=PASS (HTTP 200; 3 suggestions)'
}catch{$failure=$_.Exception.Message;Write-Error $failure}
finally{$lines=@('# 5M9-W2 — Backend Recovery & AI MOCK Report','',('- Generated: '+(Get-Date -Format 'yyyy-MM-dd HH:mm:ss zzz')),('- Status: **'+$status+'**'),'- API: `http://127.0.0.1:5150`','- Database: `cdtn_5m6_fresh_test` only','- No new fixture was created; existing Student fixture was verified and its password was reset only when explicitly supplied.','- No Proposal was submitted and no OpenAI call was made.');if($fixture){$lines+=@('','## Fixture','',('- Student ID: '+$fixture.StudentId),('- Username: `'+$fixture.Username+'`'),('- Class ID: '+$fixture.ClassId),('- Lecturer Group ID: '+$fixture.LecturerGroupId),('- Faculty ID: '+$fixture.FacultyId))};if($failure){$lines+=@('','## Failure','',('`'+$failure.Replace('`','')+'`'))};$lines+=@('','No password, hash, JWT or connection string is included.');[IO.File]::WriteAllLines($reportPath,$lines,[Text.Encoding]::UTF8);$dbPassword=$null;$newStudentPassword=$null;if($secureDb){$secureDb.Dispose()};if($secureStudent){$secureStudent.Dispose()};if(Test-Path $helperRoot){Remove-Item $helperRoot -Recurse -Force -ErrorAction SilentlyContinue}}
Write-Host "Report: $reportPath";if($status-ne'PASS'){exit 1}
