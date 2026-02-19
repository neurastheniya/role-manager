using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RoleManagerBot.Config;
using RoleManagerBot.Services;

namespace RoleManagerBot;

public static class Program
{
    public static async Task Main(string[] args)
    {
        Console.WriteLine("=== ЗАПУСК БОТА ===");
        Console.WriteLine($"Время: {DateTime.Now}");
        
        var services = new ServiceCollection();
        await ConfigureServicesAsync(services);
        
        var serviceProvider = services.BuildServiceProvider();
        
        try
        {
            var bot = serviceProvider.GetRequiredService<Bot>();
            Console.WriteLine("Бот создан, запуск...");
            await bot.StartAsync();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"КРИТИЧЕСКАЯ ОШИБКА: {ex.Message}");
            Console.WriteLine(ex.StackTrace);
        }
    }

    private static async Task ConfigureServicesAsync(IServiceCollection services)
    {
        Console.WriteLine("Загрузка конфигурации...");
        
        var configuration = new ConfigurationBuilder()
            .AddEnvironmentVariables()
            .Build();

        var config = new BotConfig();
        
        var tokenFromEnv = Environment.GetEnvironmentVariable("DISCORD_TOKEN");
        if (!string.IsNullOrEmpty(tokenFromEnv))
        {
            config.Token = tokenFromEnv;
            Console.WriteLine("✓ Токен загружен из переменной окружения");
        }

        if (ulong.TryParse(Environment.GetEnvironmentVariable("GuildId"), out var guildId))
        {
            config.GuildId = guildId;
            Console.WriteLine($"✓ GuildId загружен: {guildId}");
        }

        if (ulong.TryParse(Environment.GetEnvironmentVariable("CommandsChannelId"), out var commandsChannelId))
        {
            config.CommandsChannelId = commandsChannelId;
            Console.WriteLine($"✓ CommandsChannelId загружен: {commandsChannelId}");
        }

        if (ulong.TryParse(Environment.GetEnvironmentVariable("ShmaBrothersRoleId"), out var shmaRoleId))
        {
            config.ShmaBrothersRoleId = shmaRoleId;
            Console.WriteLine($"✓ ShmaBrothersRoleId загружен: {shmaRoleId}");
        }

        // Загружаем роли модераторов
        var moderatorRolesEnv = Environment.GetEnvironmentVariable("ModeratorRoleIds");
        if (!string.IsNullOrEmpty(moderatorRolesEnv))
        {
            config.ModeratorRoleIds.Clear();
            foreach (var id in moderatorRolesEnv.Split(','))
            {
                if (ulong.TryParse(id.Trim(), out var roleId))
                {
                    config.ModeratorRoleIds.Add(roleId);
                }
            }
            Console.WriteLine($"✓ Загружено {config.ModeratorRoleIds.Count} ролей модераторов");
        }

        // Загружаем привилегированных пользователей
        var privilegedUsersEnv = Environment.GetEnvironmentVariable("PrivilegedUserIds");
        if (!string.IsNullOrEmpty(privilegedUsersEnv))
        {
            config.PrivilegedUserIds.Clear();
            foreach (var id in privilegedUsersEnv.Split(','))
            {
                if (ulong.TryParse(id.Trim(), out var userId))
                {
                    config.PrivilegedUserIds.Add(userId);
                }
            }
            Console.WriteLine($"✓ Загружено {config.PrivilegedUserIds.Count} привилегированных пользователей");
        }

        services.AddSingleton(config);
        
        Console.WriteLine("Настройка Discord клиента...");
        
        var discordConfig = new DiscordSocketConfig
        {
            GatewayIntents = GatewayIntents.AllUnprivileged | 
                            GatewayIntents.MessageContent |
                            GatewayIntents.GuildMembers |
                            GatewayIntents.Guilds,
            LogLevel = LogSeverity.Debug,
            AlwaysDownloadUsers = true
        };
        
        var client = new DiscordSocketClient(discordConfig);
        services.AddSingleton(client);

        var interactionService = new InteractionService(client);
        services.AddSingleton(interactionService);

        services.AddLogging(builder =>
        {
            builder.AddConsole();
            builder.SetMinimumLevel(config.MinimumLogLevel);
        });

        services.AddSingleton<RoleService>();
        services.AddSingleton<Bot>();

        Console.WriteLine("Регистрация модулей...");
        
        var serviceProvider = services.BuildServiceProvider();
        await interactionService.AddModulesAsync(typeof(Program).Assembly, serviceProvider);
        
        Console.WriteLine("✓ Конфигурация завершена");
    }
}