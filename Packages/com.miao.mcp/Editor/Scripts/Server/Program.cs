#if !UNITY_5_3_OR_NEWER
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using com.MiAO.MCP.Common;
using NLog.Extensions.Logging;
using NLog;
using System;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Http;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using LogLevel = Microsoft.Extensions.Logging.LogLevel;
using com.IvanMurzak.ReflectorNet.Utils;
using com.IvanMurzak.ReflectorNet;
using com.MiAO.MCP.Server.Handlers;

namespace com.MiAO.MCP.Server
{
    using Consts = com.MiAO.MCP.Common.Consts;

    public class Program
    {
        public static async Task Main(string[] args)
        {
            Console.Error.WriteLine("Location: " + Environment.CurrentDirectory);
            // Configure NLog
            var logger = LogManager.Setup().LoadConfigurationFromFile("NLog.config").GetCurrentClassLogger();
            try
            {
                var builder = WebApplication.CreateBuilder(args);

                // Configure all logs to go to stderr. This is needed for MCP STDIO server to work properly.
                builder.Logging.AddConsole(consoleLogOptions => consoleLogOptions.LogToStandardErrorThreshold = LogLevel.Trace);

                // Replace default logging with NLog
                // builder.Logging.ClearProviders();
                builder.Logging.AddNLog();

                // Register WorkflowHandler in DI container
                builder.Services.AddSingleton<WorkflowHandler>();

                builder.Services.AddSignalR(configure =>
                {
                    configure.EnableDetailedErrors = true;
                    configure.MaximumReceiveMessageSize = 1024 * 1024 * 256; // 256 MB
                    configure.ClientTimeoutInterval = TimeSpan.FromSeconds(120);  // Increased to 120 seconds
                    configure.KeepAliveInterval = TimeSpan.FromSeconds(15);      // Increased to 15 seconds
                    configure.HandshakeTimeout = TimeSpan.FromSeconds(30);       // Increased to 30 seconds
                    configure.JsonSerialize(JsonUtils.JsonSerializerOptions);
                });

                // Setup MCP server ---------------------------------------------------------------
                builder.Services
                    .AddMcpServer(options =>
                    {
                        options.Capabilities ??= new();
                        options.Capabilities.Tools ??= new();
                        options.Capabilities.Tools.ListChanged = true;
                    })
                    .WithStdioServerTransport()
                    //.WithPromptsFromAssembly()
                    .WithToolsFromAssembly()
                    // Use enhanced ToolRouter, supports workflow middleware
                    .WithCallToolHandler(ToolRouter.CallEnhanced)
                    .WithListToolsHandler(ToolRouter.ListAllEnhanced);
                //.WithReadResourceHandler(ResourceRouter.ReadResource)
                //.WithListResourcesHandler(ResourceRouter.ListResources)
                //.WithListResourceTemplatesHandler(ResourceRouter.ListResourceTemplates);

                // Setup McpApp ----------------------------------------------------------------
                builder.Services.AddMcpPlugin(logger: null, configure =>
                {
                    configure
                        .WithServerFeatures()
                        .AddLogging(logging =>
                        {
                            logging.AddNLog();
                            logging.SetMinimumLevel(LogLevel.Debug);
                        });
                }).Build(new Reflector());

                // builder.WebHost.UseUrls(Consts.Hub.DefaultEndpoint);
                builder.WebHost.UseKestrel(options =>
                {
                    options.ListenLocalhost(GetPort(args));
                });

                var app = builder.Build();

                // Initialize Workflow Middleware -----------------------------------------------
                // Get WorkflowHandler from DI container and initialize it
                var workflowHandler = app.Services.GetRequiredService<WorkflowHandler>();
                await workflowHandler.InitializeAsync();

                // Initialize enhanced ToolRouter with workflow support
                ToolRouter.InitializeEnhanced(workflowHandler);

                logger.Info("Workflow middleware initialized successfully");

                // Middleware ----------------------------------------------------------------
                // ---------------------------------------------------------------------------

                app.UseRouting();
                app.MapHub<RemoteApp>(Consts.Hub.RemoteApp, options =>
                {
                    options.Transports = HttpTransports.All;
                    options.ApplicationMaxBufferSize = 1024 * 1024 * 10; // 10 MB
                    options.TransportMaxBufferSize = 1024 * 1024 * 10; // 10 MB
                });

                app.MapMethods("/mcp", new[] { "GET", "POST", "OPTIONS" }, HandleHttpMcp);

                if (logger.IsEnabled(NLog.LogLevel.Debug))
                {
                    var endpointDataSource = app.Services.GetRequiredService<Microsoft.AspNetCore.Routing.EndpointDataSource>();
                    foreach (var endpoint in endpointDataSource.Endpoints)
                        logger.Debug($"Configured endpoint: {endpoint.DisplayName}");

                    app.Use(async (context, next) =>
                    {
                        logger.Debug($"Request: {context.Request.Method} {context.Request.Path}");
                        await next.Invoke();
                        logger.Debug($"Response: {context.Response.StatusCode}");
                    });
                }

                // Clean up resources when application stops
                var lifetime = app.Services.GetRequiredService<Microsoft.Extensions.Hosting.IHostApplicationLifetime>();
                lifetime.ApplicationStopping.Register(async () =>
                {
                    logger.Info("Application stopping, cleaning up workflow resources...");
                    await workflowHandler.DisposeAsync();
                    await ToolRouter.DisposeAsync();
                });

                logger.Info("Unity MCP Server with Workflow Middleware starting...");
                await app.RunAsync();
            }
            catch (Exception ex)
            {
                logger.Error(ex, "Application stopped due to an exception.");
                throw;
            }
            finally
            {
                LogManager.Shutdown();
            }
        }
        static async Task HandleHttpMcp(HttpContext ctx)
        {
            var requestHost = ctx.Request.Host.Host;
            var origin = ctx.Request.Headers.Origin;
            if ((!string.Equals(requestHost, "localhost", StringComparison.OrdinalIgnoreCase) &&
                 requestHost != "127.0.0.1" && requestHost != "[::1]") ||
                (origin.Count > 0 && !string.Equals(origin.ToString(), $"{ctx.Request.Scheme}://{ctx.Request.Host}", StringComparison.OrdinalIgnoreCase)))
            {
                ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }
            if (HttpMethods.IsOptions(ctx.Request.Method))
            {
                ctx.Response.StatusCode = 204;
                return;
            }
            if (HttpMethods.IsGet(ctx.Request.Method))
            {
                ctx.Response.StatusCode = 405;
                return;
            }
            ctx.Response.ContentType = "application/json";
            string body;
            using (var reader = new StreamReader(ctx.Request.Body, Encoding.UTF8))
                body = await reader.ReadToEndAsync();
            if (string.IsNullOrWhiteSpace(body))
            {
                ctx.Response.StatusCode = 400;
                await ctx.Response.WriteAsync("{\"jsonrpc\":\"2.0\",\"error\":{\"code\":-32700,\"message\":\"empty body\"}}");
                return;
            }
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            var methodName = root.TryGetProperty("method", out var methodEl) ? methodEl.GetString() : "";
            object idObj = 0;
            if (root.TryGetProperty("id", out var idEl))
            {
                if (idEl.ValueKind == JsonValueKind.Number) idObj = idEl.GetInt32();
                else if (idEl.ValueKind == JsonValueKind.String) idObj = idEl.GetString() ?? "0";
            }
            object payload;
            try
            {
                if (methodName == "initialize")
                {
                    payload = new
                    {
                        jsonrpc = "2.0",
                        id = idObj,
                        result = new
                        {
                            protocolVersion = "2024-11-05",
                            capabilities = new { tools = new { listChanged = true } },
                            serverInfo = new { name = "com.miao.mcp.server", version = "1.0.0.0" }
                        }
                    };
                }
                else if (methodName == "notifications/initialized" || methodName == "notifications/cancelled")
                {
                    ctx.Response.StatusCode = 202;
                    return;
                }
                else if (methodName == "tools/list")
                {
                    var listed = await ToolRouter.ListAll(default);
                    payload = new { jsonrpc = "2.0", id = idObj, result = listed };
                }
                else if (methodName == "tools/call")
                {
                    var p = root.GetProperty("params");
                    var name = p.GetProperty("name").GetString();
                    var callResult = await ToolRouter.CallWithJson(name, args =>
                    {
                        if (p.TryGetProperty("arguments", out var a) && a.ValueKind == JsonValueKind.Object)
                        {
                            foreach (var prop in a.EnumerateObject())
                                args[prop.Name] = prop.Value.Clone();
                        }
                    });
                    payload = new { jsonrpc = "2.0", id = idObj, result = callResult };
                }
                else
                {
                    payload = new { jsonrpc = "2.0", id = idObj, error = new { code = -32601, message = "Method not found: " + methodName } };
                }
            }
            catch (Exception ex)
            {
                payload = new { jsonrpc = "2.0", id = idObj, error = new { code = -32000, message = ex.Message } };
            }
            var opts = new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
            };
            await ctx.Response.WriteAsync(JsonSerializer.Serialize(payload, opts));
        }

        static int GetPort(string[] args)
        {
            if (args.Length > 0 && int.TryParse(args[0], out var parsedPort))
                return parsedPort;

            var envPort = Environment.GetEnvironmentVariable(Consts.Env.Port);
            if (envPort != null && int.TryParse(envPort, out var parsedEnvPort))
                return parsedEnvPort;

            return Consts.Hub.DefaultPort;
        }
    }
}
#endif