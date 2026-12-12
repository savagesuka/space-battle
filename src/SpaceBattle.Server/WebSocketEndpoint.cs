using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Server.Persistence;
using SpaceBattle.Server.Serialization;

namespace SpaceBattle.Server;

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

        var socket = await context.WebSockets.AcceptWebSocketAsync();
        try
        {
            var receiver = Ioc.Resolve<ICommandReceiver>("Game.Queue");
            var games = Ioc.Resolve<GameManager>("Game.Manager");
            var handler = new WebSocketHandler(socket, new CommandMessageInterpreter(receiver, games));
            await handler.RunAsync(context.RequestAborted);
        }
        finally
        {
            socket.Dispose();
        }
    }
}

public static class WebSocketServerHost
{
    public const string DefaultStatePath = "game-state.json";

    public static WebApplication CreateApplication(string[]? args = null, string? statePath = null)
    {
        var builder = WebApplication.CreateBuilder(args ?? System.Array.Empty<string>());
        var app = builder.Build();

        var manager = new GameManager();
        var persistence = new GameStatePersistence(manager, new GameStateStore(), statePath ?? DefaultStatePath);

        new RegisterIoCDependencyGameManager(manager).Execute();
        persistence.Attach(app.Lifetime);

        app.UseWebSockets();
        WebSocketEndpoint.Map(app);

        return app;
    }
}
