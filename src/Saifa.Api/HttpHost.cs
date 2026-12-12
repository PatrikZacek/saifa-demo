using System.Net;
using System.Text;

namespace Saifa.Api;

/// <summary>Serves <see cref="ApiRouter"/> with HttpListener from the base library.</summary>
internal sealed class HttpHost(string prefix, ApiRouter router, Journal journal)
{
    public async Task RunAsync(CancellationToken cancellation)
    {
        using var listener = new HttpListener();
        listener.Prefixes.Add(prefix);
        listener.Start();
        journal.Write("api", $"Listening on {prefix}");
        using var stop = cancellation.Register(listener.Stop);
        while (!cancellation.IsCancellationRequested)
        {
            HttpListenerContext context;
            try { context = await listener.GetContextAsync(); }
            catch (Exception) when (cancellation.IsCancellationRequested) { break; }
            catch (HttpListenerException) when (cancellation.IsCancellationRequested) { break; }
            _ = ServeAsync(context, cancellation);
        }
    }

    private async Task ServeAsync(HttpListenerContext context, CancellationToken cancellation)
    {
        try
        {
            using var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8);
            var body = await reader.ReadToEndAsync(cancellation);
            var head = context.Request.HttpMethod == "HEAD";
            var method = head ? "GET" : context.Request.HttpMethod;
            var response = await router.HandleAsync(method, context.Request.Url?.AbsolutePath ?? "/", body, cancellation);
            var bytes = Encoding.UTF8.GetBytes(response.Body);
            context.Response.StatusCode = response.Status;
            context.Response.ContentType = "application/json; charset=utf-8";
            context.Response.Headers["Access-Control-Allow-Origin"] = "*";
            context.Response.ContentLength64 = bytes.Length;
            if (!head) await context.Response.OutputStream.WriteAsync(bytes, cancellation);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            journal.Write("api", $"Request failed: {error.Message}");
            context.Response.StatusCode = 500;
        }
        finally { context.Response.Close(); }
    }
}
