using System;
using System.Linq;
using System.Threading.Tasks;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;
using Microsoft.Extensions.Logging;
using RoleManagerBot.Config;

namespace RoleManagerBot;

public class Bot
{
    private readonly ILogger<Bot> _logger;
    private readonly DiscordSocketClient _client;
    private readonly InteractionService _interactions;
    private readonly IServiceProvider _services;
    private readonly BotConfig _config;

    public Bot(ILogger<Bot> logger, DiscordSocketClient client, InteractionService interactions, 
               IServiceProvider services, BotConfig config)
    {
        _logger = logger;
        _client = client;
        _interactions = interactions;
        _services = services;
        _config = config;
    }

    public async Task StartAsync()
    {
        Console.WriteLine("========================================");
        Console.WriteLine("Бот инициализируется...");
        Console.WriteLine($"Токен загружен: {!string.IsNullOrEmpty(_config.Token)}");
        Console.WriteLine($"GuildId: {_config.GuildId}");
        Console.WriteLine($"ShmaBrothers Role ID: {_config.ShmaBrothersRoleId}");
        Console.WriteLine($"Moderator Roles: {string.Join(", ", _config.ModeratorRoleIds)}");
        Console.WriteLine($"Privileged Users: {string.Join(", ", _config.PrivilegedUserIds)}");
        Console.WriteLine("========================================");

        _client.Ready += OnReadyAsync;
        _client.InteractionCreated += HandleInteractionAsync;
        _client.Log += LogAsync;
        
        // Добавляем обработку отключения и переподключения
        _client.Disconnected += async (ex) =>
        {
            Console.WriteLine($"⚠️ Бот отключен от Discord: {ex?.Message}");
            Console.WriteLine("Попытка переподключения...");
            await Task.Delay(5000); // Ждем 5 секунд перед переподключением
        };

        Console.WriteLine("Подключение к Discord...");
        
        try
        {
            await _client.LoginAsync(TokenType.Bot, _config.Token);
            Console.WriteLine("Логин выполнен успешно");
            
            await _client.StartAsync();
            Console.WriteLine("Клиент запущен, ожидание подключения...");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Ошибка при подключении: {ex.Message}");
        }

        await Task.Delay(-1);
    }

    private Task LogAsync(LogMessage msg)
    {
        Console.WriteLine($"[Discord] {msg}");
        return Task.CompletedTask;
    }

    private async Task OnReadyAsync()
    {
        Console.WriteLine("========================================");
        Console.WriteLine("БОТ ПОДКЛЮЧЕН К DISCORD!");
        Console.WriteLine($"Имя бота: {_client.CurrentUser.Username}");
        Console.WriteLine($"ID бота: {_client.CurrentUser.Id}");
        Console.WriteLine("========================================");
        
        Console.WriteLine($"Бот находится на {_client.Guilds.Count} серверах:");
        foreach (var g in _client.Guilds)
        {
            Console.WriteLine($"- {g.Name} (ID: {g.Id})");
        }
        Console.WriteLine("========================================");

        try
        {
            // Диагностика зарегистрированных модулей
            var modules = _interactions.Modules;
            Console.WriteLine($"Зарегистрировано модулей: {modules.Count}");
            foreach (var module in modules)
            {
                Console.WriteLine($"- Модуль: {module.Name}");
                foreach (var cmd in module.SlashCommands)
                {
                    Console.WriteLine($"  * Слеш-команда: {cmd.Name}");
                }
                foreach (var comp in module.ComponentCommands)
                {
                    Console.WriteLine($"  * Компонент: {comp.Name}");
                }
            }

            // Регистрируем слеш-команды
            var guild = _client.GetGuild(_config.GuildId);
            if (guild != null)
            {
                await _interactions.RegisterCommandsToGuildAsync(_config.GuildId);
                Console.WriteLine($"Слеш-команды зарегистрированы для сервера {guild.Name}");
            }
            else
            {
                Console.WriteLine($"Сервер с ID {_config.GuildId} не найден!");
                await _interactions.RegisterCommandsGloballyAsync();
                Console.WriteLine("Слеш-команды зарегистрированы глобально");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Ошибка при регистрации команд: {ex.Message}");
        }

        await _client.SetGameAsync("управление ролями", type: ActivityType.Playing);
        await _client.SetStatusAsync(UserStatus.Online);
        
        Console.WriteLine("========================================");
        Console.WriteLine("БОТ ГОТОВ К РАБОТЕ!");
        Console.WriteLine("Введите команду /role-manage в Discord");
        Console.WriteLine("========================================");
    }

    private async Task HandleInteractionAsync(SocketInteraction interaction)
    {
        try
        {
            var context = new SocketInteractionContext(_client, interaction);
            
            // Диагностика типа взаимодействия
            Console.WriteLine($"Получено взаимодействие: {interaction.Type}");
            if (interaction is SocketSlashCommand slashCmd)
            {
                Console.WriteLine($"- Слеш-команда: {slashCmd.Data.Name}");
            }
            else if (interaction is SocketMessageComponent compCmd)
            {
                Console.WriteLine($"- Компонент: {compCmd.Data.CustomId}");
            }
            else if (interaction is SocketModal modalCmd)
            {
                Console.WriteLine($"- Модальное окно: {modalCmd.Data.CustomId}");
            }

            var result = await _interactions.ExecuteCommandAsync(context, _services);

            if (!result.IsSuccess)
            {
                _logger.LogError($"Ошибка выполнения команды: {result.ErrorReason}");
                
                // Пытаемся отправить сообщение об ошибке
                if (!interaction.HasResponded)
                {
                    await interaction.RespondAsync($"Ошибка: {result.ErrorReason}", ephemeral: true);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при обработке взаимодействия");
            
            try
            {
                if (!interaction.HasResponded)
                {
                    await interaction.RespondAsync("Произошла внутренняя ошибка.", ephemeral: true);
                }
            }
            catch
            {
                // Игнорируем
            }
        }
    }
}