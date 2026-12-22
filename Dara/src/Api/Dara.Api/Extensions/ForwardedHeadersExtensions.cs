using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace Dara.Api.Extensions;

// the host behind a reverse proxy: the address and the scheme of the caller come from X-Forwarded-For and
// X-Forwarded-Proto, but only from the proxies of the section ForwardedHeaders of the configuration (KnownProxies:
// addresses, KnownNetworks: networks like 10.0.0.0/8). Without any the headers change nothing, because every caller
// can send them. The proxy keeps the header Host: X-Forwarded-Host is not read
public static class ForwardedHeadersExtensions
{
    private const string Section = "ForwardedHeaders";

    public static WebApplicationBuilder AddDaraForwardedHeaders(this WebApplicationBuilder builder)
    {
        var section = builder.Configuration.GetSection(Section);
        var proxies = Read(section, "KnownProxies", IPAddress.Parse);
        var networks = Read(section, "KnownNetworks", System.Net.IPNetwork.Parse);

        builder.Services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = proxies.Count + networks.Count > 0
                ? ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
                : ForwardedHeaders.None;
            // several proxies in a row: the walk ends at the first address that is not a known one
            options.ForwardLimit = null;

            // without the loopback addresses asp.net core trusts by default
            options.KnownProxies.Clear();
            options.KnownIPNetworks.Clear();
            foreach (var proxy in proxies)
                options.KnownProxies.Add(proxy);
            foreach (var network in networks)
                options.KnownIPNetworks.Add(network);
        });

        return builder;
    }

    // a typo stops the host: a proxy that is not known would put all its callers under one address
    private static List<T> Read<T>(IConfiguration section, string key, Func<string, T> parse)
    {
        var values = new List<T>();
        foreach (var text in section.GetSection(key).Get<string[]>() ?? [])
        {
            try
            {
                values.Add(parse(text));
            }
            catch (FormatException e)
            {
                throw new InvalidOperationException($"{Section}:{key} has a wrong value '{text}'", e);
            }
        }

        return values;
    }
}
