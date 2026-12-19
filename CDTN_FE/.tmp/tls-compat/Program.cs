using System.Text.Json;
using System.Security.Cryptography;
using MySqlConnector;

const string expectedDatabase = "cdtn_5m6_fresh_test";
const string expectedCa = @"C:\Users\thain\Documents\CDTN-TLS\ca.pem";
if (!File.Exists(expectedCa)) throw new FileNotFoundException("CA file not found", expectedCa);
var caHash = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(expectedCa)));
var secretPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft", "UserSecrets", "8b756c61-4684-475d-9cf8-bb38ff5c1d74", "secrets.json");
using var json = JsonDocument.Parse(await File.ReadAllTextAsync(secretPath));
var raw = json.RootElement.GetProperty("ConnectionStrings:FacultyIntegrationTest").GetString()!;
var baseBuilder = new MySqlConnectionStringBuilder(raw) { Server = "127.0.0.1", Port = 3306, Database = expectedDatabase, SslMode = MySqlSslMode.VerifyCA, SslCa = expectedCa };
if (!string.Equals(baseBuilder.Database, expectedDatabase, StringComparison.Ordinal)) throw new InvalidOperationException("Refusing unexpected database");
if (baseBuilder.SslMode != MySqlSslMode.VerifyCA) throw new InvalidOperationException("Refusing non-VerifyCA mode");
Console.WriteLine($"TARGET_DATABASE={baseBuilder.Database};SERVER={baseBuilder.Server};PORT={baseBuilder.Port};SSL={baseBuilder.SslMode};CA_EXISTS=true;CA_SHA256={caHash}");
Console.WriteLine($"SSL_CERT_SET={!string.IsNullOrWhiteSpace(baseBuilder.SslCert)};SSL_KEY_SET={!string.IsNullOrWhiteSpace(baseBuilder.SslKey)}");
Console.WriteLine($"CONNECTOR_ASSEMBLY={typeof(MySqlConnection).Assembly.GetName().Version};INFO={typeof(MySqlConnection).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false).OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion};PATH={typeof(MySqlConnection).Assembly.Location};ARCH={System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture}");
static void PrintException(Exception ex)
{
    var depth = 0;
    for (var current = ex; current is not null; current = current.InnerException, depth++)
    {
        Console.WriteLine($"EXCEPTION_DEPTH={depth};TYPE={current.GetType().FullName};HResult={current.HResult};MESSAGE={current.Message}");
        if (current is MySqlException mysql)
            Console.WriteLine($"MYSQL_ERROR_CODE={mysql.ErrorCode};MYSQL_NUMBER={mysql.Number};MYSQL_SQLSTATE={mysql.SqlState}");
        if (!string.IsNullOrWhiteSpace(current.StackTrace))
            Console.WriteLine($"STACK_DEPTH={depth};{current.StackTrace.Replace(Environment.NewLine, " | ")}");
    }
}
foreach (var tls in new string?[] { null, "TLS 1.2", "TLS 1.3" })
{
    var b = new MySqlConnectionStringBuilder(baseBuilder.ConnectionString);
    if (tls is not null) b.TlsVersion = tls;
    try
    {
        await using var c = new MySqlConnection(b.ConnectionString); await c.OpenAsync();
        async Task<string> Q(string sql){ await using var cmd=c.CreateCommand();cmd.CommandText=sql;return Convert.ToString(await cmd.ExecuteScalarAsync())??""; }
        Console.WriteLine($"TLS={(tls??"DEFAULT")};OPEN=true;DATABASE={await Q("SELECT DATABASE()")};USER={await Q("SELECT USER()")};CURRENT_USER={await Q("SELECT CURRENT_USER()")};CONNECTION_ID={await Q("SELECT CONNECTION_ID()")};VERSION={await Q("SELECT VERSION()")}");
        await using var status=c.CreateCommand();status.CommandText="SHOW SESSION STATUS WHERE Variable_name IN ('Ssl_version','Ssl_cipher')";await using var reader=await status.ExecuteReaderAsync();while(await reader.ReadAsync())Console.WriteLine($"STATUS={reader.GetString(0)}:{reader.GetString(1)}");
    }
    catch(Exception ex)
    {
        Console.WriteLine($"TLS={(tls??"DEFAULT")};OPEN=false");
        PrintException(ex);
    }
}
