using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Runtime.InteropServices;

Console.WriteLine($"ARCH={RuntimeInformation.ProcessArchitecture};RUNTIME={Environment.Version}");
using var tcp = new TcpClient();
await tcp.ConnectAsync("127.0.0.1", 3306);
using var ssl = new SslStream(tcp.GetStream(), leaveInnerStreamOpen: false);
try
{
    await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
    {
        TargetHost = "localhost",
        EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
        CertificateRevocationCheckMode = X509RevocationMode.Online
    });
    Console.WriteLine($"AUTHENTICATED=true;PROTOCOL={ssl.SslProtocol};CIPHER={ssl.CipherAlgorithm}/{ssl.CipherStrength}");
}
catch (Exception ex)
{
    Console.WriteLine("AUTHENTICATED=false");
    var depth = 0;
    for (var current = ex; current is not null; current = current.InnerException, depth++)
        Console.WriteLine($"EXCEPTION_DEPTH={depth};TYPE={current.GetType().FullName};HResult={current.HResult};MESSAGE={current.Message}");
}
