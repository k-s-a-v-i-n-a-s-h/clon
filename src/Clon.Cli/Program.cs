using Clon.Cli.Commands;
using Clon.Daemon.Options;
using Microsoft.Extensions.DependencyInjection;
using System.CommandLine;

var services = new ServiceCollection()
    .AddSingleton<DaemonOptions>()
    .AddCommands()
    .BuildServiceProvider();

var root = new RootCommand("Clon job scheduler")
    .AddCommands(services);

return await root.Parse(args).InvokeAsync();
