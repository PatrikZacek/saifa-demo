using Saifa.Api;

var path = args.Length > 0 ? args[0] : Path.Combine(AppContext.BaseDirectory, "saifa.json");
if (!File.Exists(path))
{
    Console.Error.WriteLine($"Configuration {path} not found. Pass the path to saifa.json.");
    return 2;
}

var options = SaifaOptions.Load(path);
var time = TimeProvider.System;
var journal = new Journal(time);
var runtime = new SaifaRuntime(options, time, journal);
var host = new HttpHost(options.ApiPrefix, new ApiRouter(new SaifaApi(runtime)), journal);

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
journal.Write("saifa", $"Starting with {options.Robots.Count} robot(s) and {options.Devices.Count} device(s)");

var printer = Task.Run(async () =>
{
    var shown = DateTimeOffset.MinValue;
    while (!stop.IsCancellationRequested)
    {
        foreach (var entry in journal.Recent(100).Where(e => e.At > shown).Reverse())
        {
            Console.WriteLine($"{entry.At.ToLocalTime():HH:mm:ss} {entry.Source,-14} {entry.Message}");
            shown = entry.At;
        }
        try { await Task.Delay(250, stop.Token); } catch (OperationCanceledException) { }
    }
});

await Task.WhenAll(runtime.RunAsync(stop.Token), host.RunAsync(stop.Token));
await printer;
return 0;
