using System.Net.WebSockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Core;
using SpaceBattle.Server.Application;
using SpaceBattle.Server.Application.Serialization;
using SpaceBattle.Server.Infrastructure.Persistence;

namespace SpaceBattle.Server.Infrastructure;

public static class WebSocketEndpoint
{
    public const string Path = "/ws";

    public static void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.Map(Path, HandleAsync);
    }

    public static async Task HandleAsync(HttpContext context)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        var clientId = context.Request.Query["clientId"].FirstOrDefault();
        var registry = context.RequestServices.GetService<ConnectionRegistry>();
        if (registry != null && !registry.TryRegister(clientId))
        {
            context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            return;
        }

        WebSocket? socket = null;
        try
        {
            socket = await context.WebSockets.AcceptWebSocketAsync();
            var interpreter = context.RequestServices.GetRequiredService<CommandMessageInterpreter>();
            var handler = new WebSocketHandler(socket, interpreter);
            await handler.RunAsync(context.RequestAborted);
        }
        finally
        {
            registry?.Release(clientId);
            socket?.Dispose();
        }
    }
}

public static class WebSocketServerHost
{
    public const string DefaultStatePath = "game-state.json";

    public static WebApplication CreateApplication(string[]? args = null, string? statePath = null)
    {
        var builder = WebApplication.CreateBuilder(args ?? System.Array.Empty<string>());

        var rootScope = Ioc.Resolve<IocScope>("Scopes.Current");
        var manager = new GameManager(rootScope);
        var interpreter = new CommandMessageInterpreter(manager, new IocCommandResolver());
        var persistence = new GameStatePersistence(manager, new GameStateStore(), statePath ?? DefaultStatePath, interpreter);

        builder.Services.AddSingleton(interpreter);
        builder.Services.AddSingleton(new ConnectionRegistry());

        var app = builder.Build();
        persistence.Attach(app.Lifetime);

        app.UseWebSockets();
        WebSocketEndpoint.Map(app);

        return app;
    }
}
