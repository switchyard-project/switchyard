using System.Net;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Switchyard.Contracts;
using Switchyard.Robot;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Switchyard.Tests;

public sealed class TransportSecurityTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "switchyard-network", Guid.NewGuid().ToString("N"));

    [Theory]
    [InlineData("http://localhost", "127.0.0.1", "Development", true)]
    [InlineData("http://localhost", "::ffff:127.0.0.1", "Development", true)]
    [InlineData("http://192.168.1.20", "192.168.1.30", "Development", false)]
    [InlineData("http://attacker.example", "127.0.0.1", "Development", false)]
    [InlineData("http://localhost", "192.168.1.30", "Development", false)]
    [InlineData("http://localhost", "127.0.0.1", "Production", false)]
    [InlineData("https://192.168.1.20", "192.168.1.30", "Development", true)]
    public async Task PlainHttpIsOnlyAllowedOnLocalDevelopmentConnections(string address, string peer, string environment, bool allowed)
    {
        using var original = new TestApiFactory(Path.Combine(_directory, "test.db"));
        using var factory = original.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.ConfigureServices(services => services.AddSingleton<IStartupFilter>(new TestPeer(peer)));
        });
        using var client = factory.CreateClient(new() { BaseAddress = new Uri(address) });
        // Forwarded headers from an untrusted caller must not turn HTTP into HTTPS or forge its address.
        client.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "127.0.0.1");
        using var csrf = await client.GetAsync("/api/auth/csrf");
        Assert.Equal(allowed ? HttpStatusCode.OK : HttpStatusCode.BadRequest, csrf.StatusCode);
        using var page = await client.GetAsync("/login.html");
        Assert.Equal(allowed ? HttpStatusCode.OK : HttpStatusCode.BadRequest, page.StatusCode);
        if (allowed && address.StartsWith("https", StringComparison.Ordinal))
            Assert.Contains(csrf.Headers.GetValues("Set-Cookie"), cookie => cookie.Contains("secure", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task RealHttpsListenerAcceptsATrustedLanClientAndRejectsAnUntrustedCertificate()
    {
        var address = NetworkInterface.GetAllNetworkInterfaces().Where(network => network.OperationalStatus == OperationalStatus.Up)
            .SelectMany(network => network.GetIPProperties().UnicastAddresses)
            .Select(item => item.Address).FirstOrDefault(ip => ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip))
            ?? IPAddress.Loopback;
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=Switchyard test", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder(); names.AddIpAddress(address); names.AddDnsName("localhost");
        request.CertificateExtensions.Add(names.Build());
        using var generated = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddHours(1));
        // Schannel needs a key container accessible to Windows TLS, not just an in-memory RSA key.
        using var certificate = X509CertificateLoader.LoadPkcs12(generated.Export(X509ContentType.Pkcs12), null);
        using var factory = new TestApiFactory(Path.Combine(_directory, "https.db"));
        factory.UseKestrel(options => options.ListenAnyIP(0, listener => listener.UseHttps(certificate)));
        factory.StartServer();
        var listener = factory.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        var uri = new UriBuilder(listener) { Host = address.ToString() }.Uri;
        using var untrusted = new HttpClient(new HttpClientHandler { UseProxy = false });
        await Assert.ThrowsAsync<HttpRequestException>(() => untrusted.GetAsync(new Uri(uri, "/api/auth/csrf")));
        using var handler = new HttpClientHandler
        {
            UseProxy = false,
            ServerCertificateCustomValidationCallback = (_, received, _, errors) =>
            {
                if (received is null || (errors & ~SslPolicyErrors.RemoteCertificateChainErrors) != 0) return false;
                using var chain = new X509Chain();
                chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
                chain.ChainPolicy.CustomTrustStore.Add(certificate);
                chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck; // Ephemeral test certificate has no revocation service.
                return chain.Build(received);
            }
        };
        using var client = new HttpClient(handler) { BaseAddress = uri };
        await TestApiFactory.SignInAsync(client, "tests@switchyard.local", "Tests.Password-2026!");
        var robot = (await (await client.PostAsJsonAsync("/api/robots", new { name = "Cliente HTTPS" })).Content.ReadFromJsonAsync<RobotResponse>())!;
        var token = (await (await client.PostAsync($"/api/robots/{robot.Id}/credential", null)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        Assert.Null(await new RobotApiClient(client).ClaimTaskAsync(robot.Id));
    }

    private sealed class TestPeer(string address) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, continuation) => { context.Connection.RemoteIpAddress = IPAddress.Parse(address); return continuation(); });
            next(app);
        };
    }

    public void Dispose() { if (Directory.Exists(_directory)) Directory.Delete(_directory, true); }
}
