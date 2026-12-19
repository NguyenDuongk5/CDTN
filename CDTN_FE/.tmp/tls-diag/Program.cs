using System.Text.Json;
using MySqlConnector;

var secretPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft", "UserSecrets", "8b756c61-4684-475d-9cf8-bb38ff5c1d74", "secrets.json");
using var json = JsonDocument.Parse(await File.ReadAllTextAsync(secretPath));
var raw = json.RootElement.GetProperty("ConnectionStrings:FacultyIntegrationTest").GetString()!;
var baseBuilder = new MySqlConnectionStringBuilder(raw) { Server = "127.0.0.1", Database = "cdtn_5m6_fresh_test", SslMode = MySqlSslMode.VerifyCA, SslCa = @"C:\Program Files\MySQL\MySQL Server 8.0\certs\cdtn-ca.pem" };
Console.WriteLine("ARCH=" + System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture);
Console.WriteLine("BUILDER_TLS_PROPERTY=" + typeof(MySqlConnectionStringBuilder).GetProperty("TlsVersion")?.PropertyType.FullName);
foreach (var p in typeof(MySqlConnectionStringBuilder).GetProperties().Where(p => p.Name.Contains("Tls", StringComparison.OrdinalIgnoreCase) || p.Name.Contains("Ssl", StringComparison.OrdinalIgnoreCase))) Console.WriteLine($"PROPERTY={p.Name};TYPE={p.PropertyType.FullName}");
foreach (var tls in new string?[] { null, "TLS 1.2", "TLSv1.2", "TLS 1.3", "TLSv1.3" })
{
    var b = new MySqlConnectionStringBuilder(baseBuilder.ConnectionString);
    if (tls is not null) b.TlsVersion = tls;
    try
    {
        await using var c = new MySqlConnection(b.ConnectionString); await c.OpenAsync();
        async Task<string> Q(string sql){ await using var cmd=c.CreateCommand();cmd.CommandText=sql;return Convert.ToString(await cmd.ExecuteScalarAsync())??""; }
        Console.WriteLine($"TLS={(tls??"DEFAULT")};OPEN=true;DATABASE={await Q("SELECT DATABASE()")};SSL_VERSION={await Q("SHOW SESSION STATUS LIKE 'Ssl_version'")}");
    }
    catch(Exception ex)
    {
        var chain=new List<string>();for(var e=ex;e is not null;e=e.InnerException)chain.Add(e.GetType().Name+":"+e.Message);Console.WriteLine($"TLS={(tls??"DEFAULT")};OPEN=false;CHAIN={string.Join(" | ",chain)}");
    }
}
