using System;
using System.Linq;
using System.Net.Http;
using Kardashev.Server;
using Microsoft.AspNetCore.Builder;

// --healthcheck: the Docker image has no shell nor curl, so its HEALTHCHECK asks the running server through this binary.
if (args.Contains("--healthcheck"))
{
    string port = (Environment.GetEnvironmentVariable("ASPNETCORE_HTTP_PORTS") ?? "8080").Split(';', ',')[0];
    try
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        using var response = await http.GetAsync($"http://127.0.0.1:{port}/health");
        return response.IsSuccessStatusCode ? 0 : 1;
    }
    catch (Exception e) when (e is HttpRequestException or System.Threading.Tasks.TaskCanceledException) { return 1; }
}

await RelayApp.Build(args).RunAsync();
return 0;
