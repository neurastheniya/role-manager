using System;
using System.Linq;
using System.Threading.Tasks;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;
using Microsoft.Extensions.Logging;
using RoleManagerBot.Services;
using RoleManagerBot.Config;

namespace RoleManagerBot.Modules;

public class RoleModule : InteractionModuleBase<SocketInteractionContext>
{
    private readonly ILogger<RoleModule> _logger;
    private readonly RoleService _roleService;
    private readonly BotConfig _config;
    
    // Статическое поле для хранения ID последнего сообщения
    private static ulong _lastMessageId = 0;

    public RoleModule(ILogger<RoleModule> logger, RoleService roleService, BotConfig config)
    {
        _logger = logger;
        _roleService = roleService;
        _config = config;
    }

    [SlashCommand("role-manage", "Управление ролями")]
    public async Task ShowRoleManagementInterfaceAsync()
    {
        try
        {
            // Проверка канала
            if (Context.Channel.Id != _config.CommandsChannelId)
            {
                await RespondAsync($"Команды можно использовать только в канале <#{_config.CommandsChannelId}>", ephemeral: true);
                return;
            }

            var user = Context.User as SocketGuildUser;
            if (user == null) return;

            // Удаляем предыдущее сообщение, если оно есть
            if (_lastMessageId != 0)
            {
                try
                {
                    var oldMessage = await Context.Channel.GetMessageAsync(_lastMessageId);
                    if (oldMessage != null)
                    {
                        await oldMessage.DeleteAsync();
                    }
                }
                catch { /* Игнорируем ошибки при удалении */ }
            }

            // Проверяем, есть ли у пользователя права модератора
            bool isModerator = _roleService.IsModerator(user);

            var embed = new EmbedBuilder()
                .WithTitle("Управление ролями")
                .WithDescription("Выберите действие:")
                .WithColor(isModerator ? Color.Blue : Color.Green)
                .Build();

            // Создаем компоненты в зависимости от прав пользователя
            var components = new ComponentBuilder();

            if (isModerator)
            {
                // Модераторы и вы видите все кнопки
                components
                    // Первый ряд
                    .WithButton("Создать роль", "role_create", ButtonStyle.Primary, row: 0)
                    .WithButton("Удалить роль", "role_delete", ButtonStyle.Danger, row: 0)
                    .WithButton("Переименовать", "role_rename", ButtonStyle.Secondary, row: 0)
                    .WithButton("Изменить цвет", "role_color", ButtonStyle.Secondary, row: 0)
                    
                    // Второй ряд
                    .WithButton("Выдать роль", "role_assign", ButtonStyle.Success, row: 1)
                    .WithButton("Забрать роль", "role_remove", ButtonStyle.Danger, row: 1)
                    .WithButton("Список ролей", "role_list", ButtonStyle.Secondary, row: 1);
            }
            else
            {
                // Обычные пользователи видят только кнопку списка ролей
                components
                    .WithButton("Список ролей", "role_list", ButtonStyle.Secondary, row: 0);
            }

            // Отправляем сообщение
            var message = await Context.Channel.SendMessageAsync(embed: embed, components: components.Build());
            _lastMessageId = message.Id;

            // Отвечаем на взаимодействие
            await RespondAsync("Интерфейс открыт в канале.", ephemeral: true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при открытии интерфейса");
            await RespondAsync("Произошла ошибка при открытии интерфейса.", ephemeral: true);
        }
    }

    [ComponentInteraction("role_create")]
    public async Task HandleRoleCreateAsync()
    {
        try
        {
            // Проверка канала
            if (Context.Channel.Id != _config.CommandsChannelId)
            {
                await RespondAsync($"Команды можно использовать только в канале <#{_config.CommandsChannelId}>", ephemeral: true);
                return;
            }

            var user = Context.User as SocketGuildUser;
            if (user == null || !_roleService.IsModerator(user))
            {
                await RespondAsync("У вас нет прав для создания ролей.", ephemeral: true);
                return;
            }

            // Безопасно удаляем сообщение с интерфейсом
            if (Context.Interaction is SocketMessageComponent messageComponent && messageComponent.Message != null)
            {
                try
                {
                    await messageComponent.Message.DeleteAsync();
                }
                catch { /* Игнорируем ошибки при удалении */ }
            }

            var modal = new ModalBuilder()
                .WithTitle("Создание роли")
                .WithCustomId("modal_role_create")
                .AddTextInput("Название роли", "role_name", placeholder: "Введите название роли", required: true, maxLength: 100)
                .Build();

            await Context.Interaction.RespondWithModalAsync(modal);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка в HandleRoleCreateAsync");
        }
    }

    [ComponentInteraction("role_delete")]
    public async Task HandleRoleDeleteAsync()
    {
        try
        {
            // Проверка канала
            if (Context.Channel.Id != _config.CommandsChannelId)
            {
                await RespondAsync($"Команды можно использовать только в канале <#{_config.CommandsChannelId}>", ephemeral: true);
                return;
            }

            var user = Context.User as SocketGuildUser;
            if (user == null || !_roleService.IsModerator(user))
            {
                await RespondAsync("У вас нет прав для удаления ролей.", ephemeral: true);
                return;
            }

            // Безопасно удаляем сообщение с интерфейсом
            if (Context.Interaction is SocketMessageComponent messageComponent && messageComponent.Message != null)
            {
                try
                {
                    await messageComponent.Message.DeleteAsync();
                }
                catch { /* Игнорируем ошибки при удалении */ }
            }

            var manageableRoles = _roleService.GetManageableRoles(user, Context.Guild);

            if (manageableRoles.Count == 0)
            {
                await RespondAsync("Нет ролей, которые вы можете удалить.", ephemeral: true);
                return;
            }

            var selectMenu = new SelectMenuBuilder()
                .WithPlaceholder("Выберите роль для удаления")
                .WithCustomId("select_role_delete")
                .WithMinValues(1)
                .WithMaxValues(1);

            foreach (var role in manageableRoles.Take(25))
            {
                selectMenu.AddOption(role.Name.Length > 25 ? role.Name.Substring(0, 25) : role.Name, 
                    role.Id.ToString(), role.Name);
            }

            var components = new ComponentBuilder()
                .WithSelectMenu(selectMenu)
                .Build();

            await RespondAsync("Выберите роль для удаления:", components: components, ephemeral: true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка в HandleRoleDeleteAsync");
        }
    }

    [ComponentInteraction("role_rename")]
    public async Task HandleRoleRenameAsync()
    {
        try
        {
            // Проверка канала
            if (Context.Channel.Id != _config.CommandsChannelId)
            {
                await RespondAsync($"Команды можно использовать только в канале <#{_config.CommandsChannelId}>", ephemeral: true);
                return;
            }

            var user = Context.User as SocketGuildUser;
            if (user == null || !_roleService.IsModerator(user))
            {
                await RespondAsync("У вас нет прав для переименования ролей.", ephemeral: true);
                return;
            }

            // Безопасно удаляем сообщение с интерфейсом
            if (Context.Interaction is SocketMessageComponent messageComponent && messageComponent.Message != null)
            {
                try
                {
                    await messageComponent.Message.DeleteAsync();
                }
                catch { /* Игнорируем ошибки при удалении */ }
            }

            var manageableRoles = _roleService.GetManageableRoles(user, Context.Guild);

            if (manageableRoles.Count == 0)
            {
                await RespondAsync("Нет ролей, которые вы можете переименовать.", ephemeral: true);
                return;
            }

            var selectMenu = new SelectMenuBuilder()
                .WithPlaceholder("Выберите роль для переименования")
                .WithCustomId("select_role_rename")
                .WithMinValues(1)
                .WithMaxValues(1);

            foreach (var role in manageableRoles.Take(25))
            {
                selectMenu.AddOption(role.Name.Length > 25 ? role.Name.Substring(0, 25) : role.Name, 
                    role.Id.ToString(), role.Name);
            }

            var components = new ComponentBuilder()
                .WithSelectMenu(selectMenu)
                .Build();

            await RespondAsync("Выберите роль для переименования:", components: components, ephemeral: true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка в HandleRoleRenameAsync");
        }
    }

    [ComponentInteraction("role_color")]
    public async Task HandleRoleColorAsync()
    {
        try
        {
            // Проверка канала
            if (Context.Channel.Id != _config.CommandsChannelId)
            {
                await RespondAsync($"Команды можно использовать только в канале <#{_config.CommandsChannelId}>", ephemeral: true);
                return;
            }

            var user = Context.User as SocketGuildUser;
            if (user == null || !_roleService.IsModerator(user))
            {
                await RespondAsync("У вас нет прав для изменения цвета ролей.", ephemeral: true);
                return;
            }

            // Безопасно удаляем сообщение с интерфейсом
            if (Context.Interaction is SocketMessageComponent messageComponent && messageComponent.Message != null)
            {
                try
                {
                    await messageComponent.Message.DeleteAsync();
                }
                catch { /* Игнорируем ошибки при удалении */ }
            }

            var manageableRoles = _roleService.GetManageableRoles(user, Context.Guild);

            if (manageableRoles.Count == 0)
            {
                await RespondAsync("Нет ролей, у которых вы можете изменить цвет.", ephemeral: true);
                return;
            }

            var selectMenu = new SelectMenuBuilder()
                .WithPlaceholder("Выберите роль для изменения цвета")
                .WithCustomId("select_role_color")
                .WithMinValues(1)
                .WithMaxValues(1);

            foreach (var role in manageableRoles.Take(25))
            {
                selectMenu.AddOption(role.Name.Length > 25 ? role.Name.Substring(0, 25) : role.Name, 
                    role.Id.ToString(), role.Name);
            }

            var components = new ComponentBuilder()
                .WithSelectMenu(selectMenu)
                .Build();

            await RespondAsync("Выберите роль для изменения цвета:", components: components, ephemeral: true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка в HandleRoleColorAsync");
        }
    }

    [ComponentInteraction("role_assign")]
    public async Task HandleRoleAssignAsync()
    {
        try
        {
            // Проверка канала
            if (Context.Channel.Id != _config.CommandsChannelId)
            {
                await RespondAsync($"Команды можно использовать только в канале <#{_config.CommandsChannelId}>", ephemeral: true);
                return;
            }

            var user = Context.User as SocketGuildUser;
            if (user == null || !_roleService.IsModerator(user))
            {
                await RespondAsync("У вас нет прав для выдачи ролей.", ephemeral: true);
                return;
            }

            // Безопасно удаляем сообщение с интерфейсом
            if (Context.Interaction is SocketMessageComponent messageComponent && messageComponent.Message != null)
            {
                try
                {
                    await messageComponent.Message.DeleteAsync();
                }
                catch { /* Игнорируем ошибки при удалении */ }
            }

            var manageableRoles = _roleService.GetManageableRoles(user, Context.Guild);

            if (manageableRoles.Count == 0)
            {
                await RespondAsync("Нет ролей, которые вы можете выдавать.", ephemeral: true);
                return;
            }

            var selectMenu = new SelectMenuBuilder()
                .WithPlaceholder("Выберите роль для выдачи")
                .WithCustomId("select_role_assign")
                .WithMinValues(1)
                .WithMaxValues(1);

            foreach (var role in manageableRoles.Take(25))
            {
                selectMenu.AddOption(role.Name.Length > 25 ? role.Name.Substring(0, 25) : role.Name, 
                    role.Id.ToString(), role.Name);
            }

            var components = new ComponentBuilder()
                .WithSelectMenu(selectMenu)
                .Build();

            await RespondAsync("Выберите роль для выдачи:", components: components, ephemeral: true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка в HandleRoleAssignAsync");
        }
    }

    [ComponentInteraction("role_remove")]
    public async Task HandleRoleRemoveAsync()
    {
        try
        {
            // Проверка канала
            if (Context.Channel.Id != _config.CommandsChannelId)
            {
                await RespondAsync($"Команды можно использовать только в канале <#{_config.CommandsChannelId}>", ephemeral: true);
                return;
            }

            var user = Context.User as SocketGuildUser;
            if (user == null || !_roleService.IsModerator(user))
            {
                await RespondAsync("У вас нет прав для забора ролей.", ephemeral: true);
                return;
            }

            // Безопасно удаляем сообщение с интерфейсом
            if (Context.Interaction is SocketMessageComponent messageComponent && messageComponent.Message != null)
            {
                try
                {
                    await messageComponent.Message.DeleteAsync();
                }
                catch { /* Игнорируем ошибки при удалении */ }
            }

            var manageableRoles = _roleService.GetManageableRoles(user, Context.Guild);

            if (manageableRoles.Count == 0)
            {
                await RespondAsync("Нет ролей, которые вы можете забирать.", ephemeral: true);
                return;
            }

            var selectMenu = new SelectMenuBuilder()
                .WithPlaceholder("Выберите роль для забора")
                .WithCustomId("select_role_remove")
                .WithMinValues(1)
                .WithMaxValues(1);

            foreach (var role in manageableRoles.Take(25))
            {
                selectMenu.AddOption(role.Name.Length > 25 ? role.Name.Substring(0, 25) : role.Name, 
                    role.Id.ToString(), role.Name);
            }

            var components = new ComponentBuilder()
                .WithSelectMenu(selectMenu)
                .Build();

            await RespondAsync("Выберите роль для забора:", components: components, ephemeral: true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка в HandleRoleRemoveAsync");
        }
    }

    [ComponentInteraction("role_list")]
    public async Task HandleRoleListAsync()
    {
        try
        {
            // Проверка канала
            if (Context.Channel.Id != _config.CommandsChannelId)
            {
                await RespondAsync($"Команды можно использовать только в канале <#{_config.CommandsChannelId}>", ephemeral: true);
                return;
            }

            // Безопасно удаляем сообщение с интерфейсом
            if (Context.Interaction is SocketMessageComponent messageComponent && messageComponent.Message != null)
            {
                try
                {
                    await messageComponent.Message.DeleteAsync();
                }
                catch { /* Игнорируем ошибки при удалении */ }
            }

            var roles = Context.Guild.Roles
                .Where(r => r.Name != "@everyone")
                .OrderByDescending(r => r.Position)
                .ToList();

            if (roles.Count == 0)
            {
                await RespondAsync("На сервере нет ролей.", ephemeral: true);
                return;
            }

            var description = string.Join("\n", roles.Select(r => 
                $"{r.Mention} - Участников: {r.Members.Count()}"));
            
            await RespondAsync($"Роли на сервере {Context.Guild.Name}:\n{description}", ephemeral: true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка в HandleRoleListAsync");
        }
    }

    [ComponentInteraction("select_role_delete")]
    public async Task HandleRoleDeleteSelectionAsync(string[] selectedRoles)
    {
        try
        {
            // Проверка канала
            if (Context.Channel.Id != _config.CommandsChannelId)
            {
                await RespondAsync($"Команды можно использовать только в канале <#{_config.CommandsChannelId}>", ephemeral: true);
                return;
            }

            var user = Context.User as SocketGuildUser;
            if (user == null || !_roleService.IsModerator(user))
            {
                await RespondAsync("У вас нет прав для удаления ролей.", ephemeral: true);
                return;
            }

            var roleId = ulong.Parse(selectedRoles[0]);
            var role = Context.Guild.GetRole(roleId);
            
            if (role == null)
            {
                await RespondAsync("Роль не найдена.", ephemeral: true);
                return;
            }

            if (!_roleService.CanUserManageRole(user, role))
            {
                await RespondAsync("У вас нет прав для удаления этой роли.", ephemeral: true);
                return;
            }

            var result = await _roleService.DeleteRoleAsync(role);
            
            await RespondAsync(result ? $"Роль {role.Name} удалена." : "Не удалось удалить роль.", ephemeral: true);
            
            // Восстанавливаем интерфейс
            await ShowNewInterfaceAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка в HandleRoleDeleteSelectionAsync");
        }
    }

    [ComponentInteraction("select_role_rename")]
    public async Task HandleRoleRenameSelectionAsync(string[] selectedRoles)
    {
        try
        {
            // Проверка канала
            if (Context.Channel.Id != _config.CommandsChannelId)
            {
                await RespondAsync($"Команды можно использовать только в канале <#{_config.CommandsChannelId}>", ephemeral: true);
                return;
            }

            var user = Context.User as SocketGuildUser;
            if (user == null || !_roleService.IsModerator(user))
            {
                await RespondAsync("У вас нет прав для переименования ролей.", ephemeral: true);
                return;
            }

            var roleId = ulong.Parse(selectedRoles[0]);
            var role = Context.Guild.GetRole(roleId);
            
            if (role == null)
            {
                await RespondAsync("Роль не найдена.", ephemeral: true);
                return;
            }

            if (!_roleService.CanUserManageRole(user, role))
            {
                await RespondAsync("У вас нет прав для переименования этой роли.", ephemeral: true);
                return;
            }

            // Безопасно удаляем сообщение с меню выбора
            if (Context.Interaction is SocketMessageComponent messageComponent && messageComponent.Message != null)
            {
                try
                {
                    await messageComponent.Message.DeleteAsync();
                }
                catch { /* Игнорируем ошибки при удалении */ }
            }

            var modal = new ModalBuilder()
                .WithTitle("Переименование роли")
                .WithCustomId($"rename_modal_{role.Id}")
                .AddTextInput("Новое название", "new_name", placeholder: "Введите новое название", required: true, maxLength: 100)
                .Build();

            await Context.Interaction.RespondWithModalAsync(modal);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка в HandleRoleRenameSelectionAsync");
        }
    }

    [ComponentInteraction("select_role_color")]
    public async Task HandleRoleColorSelectionAsync(string[] selectedRoles)
    {
        try
        {
            // Проверка канала
            if (Context.Channel.Id != _config.CommandsChannelId)
            {
                await RespondAsync($"Команды можно использовать только в канале <#{_config.CommandsChannelId}>", ephemeral: true);
                return;
            }

            var user = Context.User as SocketGuildUser;
            if (user == null || !_roleService.IsModerator(user))
            {
                await RespondAsync("У вас нет прав для изменения цвета ролей.", ephemeral: true);
                return;
            }

            var roleId = ulong.Parse(selectedRoles[0]);
            var role = Context.Guild.GetRole(roleId);
            
            if (role == null)
            {
                await RespondAsync("Роль не найдена.", ephemeral: true);
                return;
            }

            if (!_roleService.CanUserManageRole(user, role))
            {
                await RespondAsync("У вас нет прав для изменения цвета этой роли.", ephemeral: true);
                return;
            }

            // Безопасно удаляем сообщение с меню выбора
            if (Context.Interaction is SocketMessageComponent messageComponent && messageComponent.Message != null)
            {
                try
                {
                    await messageComponent.Message.DeleteAsync();
                }
                catch { /* Игнорируем ошибки при удалении */ }
            }

            var colorButtons = new ComponentBuilder()
                .WithButton("Красный", $"color_red_{role.Id}", ButtonStyle.Secondary, row: 0)
                .WithButton("Синий", $"color_blue_{role.Id}", ButtonStyle.Secondary, row: 0)
                .WithButton("Зеленый", $"color_green_{role.Id}", ButtonStyle.Secondary, row: 0)
                .WithButton("Желтый", $"color_yellow_{role.Id}", ButtonStyle.Secondary, row: 1)
                .WithButton("Фиолетовый", $"color_purple_{role.Id}", ButtonStyle.Secondary, row: 1)
                .Build();

            await RespondAsync($"Выберите цвет для роли {role.Name}:", components: colorButtons, ephemeral: true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка в HandleRoleColorSelectionAsync");
        }
    }

    [ComponentInteraction("select_role_assign")]
    public async Task HandleRoleAssignSelectionAsync(string[] selectedRoles)
    {
        try
        {
            // Проверка канала
            if (Context.Channel.Id != _config.CommandsChannelId)
            {
                await RespondAsync($"Команды можно использовать только в канале <#{_config.CommandsChannelId}>", ephemeral: true);
                return;
            }

            var user = Context.User as SocketGuildUser;
            if (user == null || !_roleService.IsModerator(user))
            {
                await RespondAsync("У вас нет прав для выдачи ролей.", ephemeral: true);
                return;
            }

            var roleId = ulong.Parse(selectedRoles[0]);
            var role = Context.Guild.GetRole(roleId);
            
            if (role == null)
            {
                await RespondAsync("Роль не найдена.", ephemeral: true);
                return;
            }

            if (!_roleService.CanUserManageRole(user, role))
            {
                await RespondAsync("У вас нет прав для выдачи этой роли.", ephemeral: true);
                return;
            }

            // Безопасно удаляем сообщение с меню выбора
            if (Context.Interaction is SocketMessageComponent messageComponent && messageComponent.Message != null)
            {
                try
                {
                    await messageComponent.Message.DeleteAsync();
                }
                catch { /* Игнорируем ошибки при удалении */ }
            }

            // Создаем модальное окно для ввода ID пользователя
            var modal = new ModalBuilder()
                .WithTitle("Выдача роли")
                .WithCustomId($"assign_modal_{role.Id}")
                .AddTextInput("ID пользователя", "user_id", placeholder: "Введите ID пользователя", required: true, maxLength: 20)
                .Build();

            await Context.Interaction.RespondWithModalAsync(modal);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка в HandleRoleAssignSelectionAsync");
        }
    }

    [ComponentInteraction("select_role_remove")]
    public async Task HandleRoleRemoveSelectionAsync(string[] selectedRoles)
    {
        try
        {
            // Проверка канала
            if (Context.Channel.Id != _config.CommandsChannelId)
            {
                await RespondAsync($"Команды можно использовать только в канале <#{_config.CommandsChannelId}>", ephemeral: true);
                return;
            }

            var user = Context.User as SocketGuildUser;
            if (user == null || !_roleService.IsModerator(user))
            {
                await RespondAsync("У вас нет прав для забора ролей.", ephemeral: true);
                return;
            }

            var roleId = ulong.Parse(selectedRoles[0]);
            var role = Context.Guild.GetRole(roleId);
            
            if (role == null)
            {
                await RespondAsync("Роль не найдена.", ephemeral: true);
                return;
            }

            if (!_roleService.CanUserManageRole(user, role))
            {
                await RespondAsync("У вас нет прав для забора этой роли.", ephemeral: true);
                return;
            }

            // Безопасно удаляем сообщение с меню выбора
            if (Context.Interaction is SocketMessageComponent messageComponent && messageComponent.Message != null)
            {
                try
                {
                    await messageComponent.Message.DeleteAsync();
                }
                catch { /* Игнорируем ошибки при удалении */ }
            }

            // Создаем модальное окно для ввода ID пользователя
            var modal = new ModalBuilder()
                .WithTitle("Забор роли")
                .WithCustomId($"remove_modal_{role.Id}")
                .AddTextInput("ID пользователя", "user_id", placeholder: "Введите ID пользователя", required: true, maxLength: 20)
                .Build();

            await Context.Interaction.RespondWithModalAsync(modal);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка в HandleRoleRemoveSelectionAsync");
        }
    }

    [ComponentInteraction("color_*_*")]
    public async Task HandleColorSelectionAsync(string colorName, string roleId)
    {
        try
        {
            // Проверка канала
            if (Context.Channel.Id != _config.CommandsChannelId)
            {
                await RespondAsync($"Команды можно использовать только в канале <#{_config.CommandsChannelId}>", ephemeral: true);
                return;
            }

            var user = Context.User as SocketGuildUser;
            if (user == null || !_roleService.IsModerator(user))
            {
                await RespondAsync("У вас нет прав для изменения цвета ролей.", ephemeral: true);
                return;
            }

            var role = Context.Guild.GetRole(ulong.Parse(roleId));
            if (role == null)
            {
                await RespondAsync("Роль не найдена.", ephemeral: true);
                return;
            }

            if (!_roleService.CanUserManageRole(user, role))
            {
                await RespondAsync("У вас нет прав для изменения цвета этой роли.", ephemeral: true);
                return;
            }

            Color color = colorName switch
            {
                "red" => Color.Red,
                "blue" => Color.Blue,
                "green" => Color.Green,
                "yellow" => Color.Gold,
                "purple" => Color.Purple,
                _ => Color.Blue
            };

            var result = await _roleService.ChangeRoleColorAsync(role, color);
            
            await RespondAsync(result ? $"Цвет роли {role.Name} изменен." : "Не удалось изменить цвет.", ephemeral: true);
            
            // Восстанавливаем интерфейс
            await ShowNewInterfaceAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка в HandleColorSelectionAsync");
        }
    }

    [ModalInteraction("modal_role_create")]
    public async Task HandleRoleCreateModalAsync(RoleCreateModal modal)
    {
        try
        {
            // Проверка канала
            if (Context.Channel.Id != _config.CommandsChannelId)
            {
                await RespondAsync($"Команды можно использовать только в канале <#{_config.CommandsChannelId}>", ephemeral: true);
                return;
            }

            var user = Context.User as SocketGuildUser;
            if (user == null || !_roleService.IsModerator(user))
            {
                await RespondAsync("У вас нет прав для создания ролей.", ephemeral: true);
                return;
            }

            var role = await _roleService.CreateRoleAsync(Context.Guild, modal.RoleName, Color.Blue);
            
            await RespondAsync(role != null ? $"Роль {role.Mention} создана." : "Не удалось создать роль.", ephemeral: true);
            
            // Восстанавливаем интерфейс
            await ShowNewInterfaceAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка в HandleRoleCreateModalAsync");
        }
    }

    [ModalInteraction("rename_modal_*")]
    public async Task HandleRenameModalAsync(string roleId, RenameModal modal)
    {
        try
        {
            // Проверка канала
            if (Context.Channel.Id != _config.CommandsChannelId)
            {
                await RespondAsync($"Команды можно использовать только в канале <#{_config.CommandsChannelId}>", ephemeral: true);
                return;
            }

            var user = Context.User as SocketGuildUser;
            if (user == null || !_roleService.IsModerator(user))
            {
                await RespondAsync("У вас нет прав для переименования ролей.", ephemeral: true);
                return;
            }

            var role = Context.Guild.GetRole(ulong.Parse(roleId));
            if (role == null)
            {
                await RespondAsync("Роль не найдена.", ephemeral: true);
                return;
            }

            if (!_roleService.CanUserManageRole(user, role))
            {
                await RespondAsync("У вас нет прав для переименования этой роли.", ephemeral: true);
                return;
            }

            var result = await _roleService.RenameRoleAsync(role, modal.NewName);
            
            await RespondAsync(result ? $"Роль переименована в {modal.NewName}." : "Не удалось переименовать роль.", ephemeral: true);
            
            // Восстанавливаем интерфейс
            await ShowNewInterfaceAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка в HandleRenameModalAsync");
        }
    }

    [ModalInteraction("assign_modal_*")]
    public async Task HandleAssignModalAsync(string roleId, AssignModal modal)
    {
        try
        {
            // Проверка канала
            if (Context.Channel.Id != _config.CommandsChannelId)
            {
                await RespondAsync($"Команды можно использовать только в канале <#{_config.CommandsChannelId}>", ephemeral: true);
                return;
            }

            var currentUser = Context.User as SocketGuildUser;
            if (currentUser == null || !_roleService.IsModerator(currentUser))
            {
                await RespondAsync("У вас нет прав для выдачи ролей.", ephemeral: true);
                return;
            }

            var role = Context.Guild.GetRole(ulong.Parse(roleId));
            if (role == null)
            {
                await RespondAsync("Роль не найдена.", ephemeral: true);
                return;
            }

            if (!_roleService.CanUserManageRole(currentUser, role))
            {
                await RespondAsync("У вас нет прав для выдачи этой роли.", ephemeral: true);
                return;
            }

            if (!ulong.TryParse(modal.UserId, out var targetUserId))
            {
                await RespondAsync("Неверный формат ID пользователя.", ephemeral: true);
                return;
            }

            var targetUser = Context.Guild.GetUser(targetUserId);
            if (targetUser == null)
            {
                await RespondAsync($"Пользователь с ID {targetUserId} не найден на сервере.", ephemeral: true);
                return;
            }

            // Проверяем, может ли текущий пользователь управлять целевым пользователем
            if (!_roleService.CanUserManageTargetUser(currentUser, targetUser))
            {
                await RespondAsync("У вас нет прав для управления этим пользователем.", ephemeral: true);
                return;
            }

            // Проверяем, есть ли уже эта роль у пользователя
            if (targetUser.Roles.Contains(role))
            {
                await RespondAsync($"У пользователя {targetUser.Mention} уже есть роль {role.Mention}.", ephemeral: true);
                
                // Восстанавливаем интерфейс
                await ShowNewInterfaceAsync();
                return;
            }

            _logger.LogInformation($"Попытка выдать роль {role.Name} пользователю {targetUser.Username}");
            
            var result = await _roleService.AssignRoleToUserAsync(targetUser, role);
            
            if (result)
            {
                await RespondAsync($"Роль {role.Mention} выдана пользователю {targetUser.Mention}.", ephemeral: true);
            }
            else
            {
                await RespondAsync("Не удалось выдать роль. Проверьте права бота.", ephemeral: true);
            }
            
            // Восстанавливаем интерфейс
            await ShowNewInterfaceAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка в HandleAssignModalAsync");
            await RespondAsync($"Произошла ошибка: {ex.Message}", ephemeral: true);
        }
    }

    [ModalInteraction("remove_modal_*")]
    public async Task HandleRemoveModalAsync(string roleId, RemoveModal modal)
    {
        try
        {
            // Проверка канала
            if (Context.Channel.Id != _config.CommandsChannelId)
            {
                await RespondAsync($"Команды можно использовать только в канале <#{_config.CommandsChannelId}>", ephemeral: true);
                return;
            }

            var currentUser = Context.User as SocketGuildUser;
            if (currentUser == null || !_roleService.IsModerator(currentUser))
            {
                await RespondAsync("У вас нет прав для забора ролей.", ephemeral: true);
                return;
            }

            var role = Context.Guild.GetRole(ulong.Parse(roleId));
            if (role == null)
            {
                await RespondAsync("Роль не найдена.", ephemeral: true);
                return;
            }

            if (!_roleService.CanUserManageRole(currentUser, role))
            {
                await RespondAsync("У вас нет прав для забора этой роли.", ephemeral: true);
                return;
            }

            if (!ulong.TryParse(modal.UserId, out var targetUserId))
            {
                await RespondAsync("Неверный формат ID пользователя.", ephemeral: true);
                return;
            }

            var targetUser = Context.Guild.GetUser(targetUserId);
            if (targetUser == null)
            {
                await RespondAsync($"Пользователь с ID {targetUserId} не найден на сервере.", ephemeral: true);
                return;
            }

            // Проверяем, может ли текущий пользователь управлять целевым пользователем
            if (!_roleService.CanUserManageTargetUser(currentUser, targetUser))
            {
                await RespondAsync("У вас нет прав для управления этим пользователем.", ephemeral: true);
                return;
            }

            // Проверяем, есть ли эта роль у пользователя
            if (!targetUser.Roles.Contains(role))
            {
                await RespondAsync($"У пользователя {targetUser.Mention} нет роли {role.Mention}.", ephemeral: true);
                
                // Восстанавливаем интерфейс
                await ShowNewInterfaceAsync();
                return;
            }

            var result = await _roleService.RemoveRoleFromUserAsync(targetUser, role);
            
            if (result)
            {
                await RespondAsync($"Роль {role.Mention} забрана у пользователя {targetUser.Mention}.", ephemeral: true);
            }
            else
            {
                await RespondAsync("Не удалось забрать роль. Проверьте права бота.", ephemeral: true);
            }
            
            // Восстанавливаем интерфейс
            await ShowNewInterfaceAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка в HandleRemoveModalAsync");
            await RespondAsync($"Произошла ошибка: {ex.Message}", ephemeral: true);
        }
    }

    // Новый метод для показа интерфейса без таймаута
    private async Task ShowNewInterfaceAsync()
    {
        try
        {
            var user = Context.User as SocketGuildUser;
            if (user == null) return;

            // Удаляем предыдущее сообщение, если оно есть
            if (_lastMessageId != 0)
            {
                try
                {
                    var oldMessage = await Context.Channel.GetMessageAsync(_lastMessageId);
                    if (oldMessage != null)
                    {
                        await oldMessage.DeleteAsync();
                    }
                }
                catch { /* Игнорируем ошибки при удалении */ }
            }

            bool isModerator = _roleService.IsModerator(user);

            var embed = new EmbedBuilder()
                .WithTitle("Управление ролями")
                .WithDescription("Выберите действие:")
                .WithColor(isModerator ? Color.Blue : Color.Green)
                .Build();

            var components = new ComponentBuilder();

            if (isModerator)
            {
                components
                    .WithButton("Создать роль", "role_create", ButtonStyle.Primary, row: 0)
                    .WithButton("Удалить роль", "role_delete", ButtonStyle.Danger, row: 0)
                    .WithButton("Переименовать", "role_rename", ButtonStyle.Secondary, row: 0)
                    .WithButton("Изменить цвет", "role_color", ButtonStyle.Secondary, row: 0)
                    .WithButton("Выдать роль", "role_assign", ButtonStyle.Success, row: 1)
                    .WithButton("Забрать роль", "role_remove", ButtonStyle.Danger, row: 1)
                    .WithButton("Список ролей", "role_list", ButtonStyle.Secondary, row: 1);
            }
            else
            {
                components
                    .WithButton("Список ролей", "role_list", ButtonStyle.Secondary, row: 0);
            }

            var message = await Context.Channel.SendMessageAsync(embed: embed, components: components.Build());
            _lastMessageId = message.Id;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при показе интерфейса");
        }
    }
}

public class RoleCreateModal : IModal
{
    public string Title => "Создание роли";
    
    [InputLabel("Название роли")]
    [ModalTextInput("role_name", placeholder: "Введите название роли", maxLength: 100)]
    public string RoleName { get; set; } = string.Empty;
}

public class RenameModal : IModal
{
    public string Title => "Переименование роли";
    
    [InputLabel("Новое название")]
    [ModalTextInput("new_name", placeholder: "Введите новое название", maxLength: 100)]
    public string NewName { get; set; } = string.Empty;
}

public class AssignModal : IModal
{
    public string Title => "Выдача роли";
    
    [InputLabel("ID пользователя")]
    [ModalTextInput("user_id", placeholder: "Введите ID пользователя", maxLength: 20)]
    public string UserId { get; set; } = string.Empty;
}

public class RemoveModal : IModal
{
    public string Title => "Забор роли";
    
    [InputLabel("ID пользователя")]
    [ModalTextInput("user_id", placeholder: "Введите ID пользователя", maxLength: 20)]
    public string UserId { get; set; } = string.Empty;
}