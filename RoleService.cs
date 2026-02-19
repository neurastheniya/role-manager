using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Discord;
using Discord.WebSocket;
using Microsoft.Extensions.Logging;
using RoleManagerBot.Config;

namespace RoleManagerBot.Services;

public class RoleService
{
    private readonly ILogger<RoleService> _logger;
    private readonly BotConfig _config;

    public RoleService(ILogger<RoleService> logger, BotConfig config)
    {
        _logger = logger;
        _config = config;
    }

    // ПУБЛИЧНЫЙ МЕТОД: Проверка, есть ли у пользователя права модератора
    public bool IsModerator(SocketGuildUser user)
    {
        // Проверка по ID пользователя (вы)
        if (_config.PrivilegedUserIds.Contains(user.Id))
        {
            return true;
        }

        // Проверка по ролям модераторов
        foreach (var role in user.Roles)
        {
            if (_config.ModeratorRoleIds.Contains(role.Id))
            {
                return true;
            }
        }

        // Администраторы сервера тоже считаются модераторами
        if (user.GuildPermissions.Administrator)
        {
            return true;
        }

        return false;
    }

    // Проверка, является ли пользователь обычным участником
    private bool IsRegularUser(SocketGuildUser user)
    {
        // Если у пользователя есть права модератора - он не обычный
        if (IsModerator(user))
        {
            return false;
        }

        // Все остальные - обычные пользователи
        return true;
    }

    // Проверка, является ли роль ролью модератора
    private bool IsModeratorRole(ulong roleId)
    {
        return _config.ModeratorRoleIds.Contains(roleId);
    }

    // Проверка, может ли пользователь управлять целевым пользователем
    public bool CanUserManageTargetUser(SocketGuildUser currentUser, SocketGuildUser targetUser)
    {
        // Если это один и тот же пользователь - может (сам собой)
        if (currentUser.Id == targetUser.Id)
        {
            return true;
        }

        bool currentIsModerator = IsModerator(currentUser);
        bool targetIsModerator = IsModerator(targetUser);

        // Если текущий пользователь - модератор
        if (currentIsModerator)
        {
            // Модераторы могут управлять обычными пользователями
            if (!targetIsModerator)
            {
                return true;
            }
            
            // Модераторы НЕ могут управлять другими модераторами
            return false;
        }

        // Если текущий пользователь - обычный
        if (!currentIsModerator)
        {
            // Обычные пользователи НЕ могут управлять модераторами
            if (targetIsModerator)
            {
                return false;
            }
            
            // Обычные пользователи НЕ могут управлять другими обычными
            if (!targetIsModerator && currentUser.Id != targetUser.Id)
            {
                return false;
            }
        }

        // Проверка иерархии ролей для остальных случаев
        var currentUserHighestRole = currentUser.Roles
            .Where(r => r.Name != "@everyone")
            .OrderByDescending(r => r.Position)
            .FirstOrDefault();
            
        var targetUserHighestRole = targetUser.Roles
            .Where(r => r.Name != "@everyone")
            .OrderByDescending(r => r.Position)
            .FirstOrDefault();

        if (currentUserHighestRole == null || targetUserHighestRole == null)
        {
            return false;
        }

        return currentUserHighestRole.Position > targetUserHighestRole.Position;
    }

    // Проверка, может ли пользователь управлять ролью
    public bool CanUserManageRole(SocketGuildUser user, SocketRole role)
    {
        bool userIsModerator = IsModerator(user);
        bool roleIsModerator = IsModeratorRole(role.Id);

        // Если роль принадлежит модераторам
        if (roleIsModerator)
        {
            // Управлять ролями модераторов могут только модераторы
            return userIsModerator;
        }

        // Если роль обычная (не модераторская)
        if (!roleIsModerator)
        {
            // Модераторы могут управлять любыми обычными ролями
            if (userIsModerator)
            {
                return true;
            }

            // Обычные пользователи могут управлять только ролями, которые ниже их
            var highestUserRole = user.Roles
                .Where(r => r.Name != "@everyone")
                .OrderByDescending(r => r.Position)
                .FirstOrDefault();

            return highestUserRole != null && highestUserRole.Position > role.Position;
        }

        return false;
    }

    // Получение списка пользователей, которыми текущий пользователь может управлять
    public List<SocketGuildUser> GetManageableUsers(SocketGuildUser currentUser, SocketGuild guild)
    {
        var allUsers = guild.Users.Where(u => !u.IsBot).ToList();
        var manageableUsers = new List<SocketGuildUser>();

        foreach (var user in allUsers)
        {
            if (CanUserManageTargetUser(currentUser, user))
            {
                manageableUsers.Add(user);
            }
        }

        return manageableUsers;
    }

    // Получение списка ролей, которыми пользователь может управлять
    public List<SocketRole> GetManageableRoles(SocketGuildUser user, SocketGuild guild)
    {
        var allRoles = guild.Roles
            .Where(r => r.Name != "@everyone")
            .OrderBy(r => r.Position)
            .ToList();
            
        var manageableRoles = new List<SocketRole>();

        foreach (var role in allRoles)
        {
            if (CanUserManageRole(user, role))
            {
                manageableRoles.Add(role);
            }
        }

        return manageableRoles;
    }

    // Создание роли
    public async Task<IRole?> CreateRoleAsync(SocketGuild guild, string name, Color? color = null)
    {
        try
        {
            var role = await guild.CreateRoleAsync(name, null, color, false, false);
            _logger.LogInformation($"Роль '{name}' создана");
            return role;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Ошибка при создании роли '{name}'");
            return null;
        }
    }

    // Удаление роли
    public async Task<bool> DeleteRoleAsync(SocketRole role)
    {
        try
        {
            await role.DeleteAsync();
            _logger.LogInformation($"Роль '{role.Name}' удалена");
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Ошибка при удалении роли '{role.Name}'");
            return false;
        }
    }

    // Переименование роли
    public async Task<bool> RenameRoleAsync(SocketRole role, string newName)
    {
        try
        {
            await role.ModifyAsync(r => r.Name = newName);
            _logger.LogInformation($"Роль переименована в '{newName}'");
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Ошибка при переименовании роли");
            return false;
        }
    }

    // Изменение цвета роли
    public async Task<bool> ChangeRoleColorAsync(SocketRole role, Color color)
    {
        try
        {
            await role.ModifyAsync(r => r.Color = color);
            _logger.LogInformation($"Цвет роли '{role.Name}' изменен");
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Ошибка при изменении цвета роли");
            return false;
        }
    }

    // Выдача роли пользователю
    public async Task<bool> AssignRoleToUserAsync(SocketGuildUser user, SocketRole role)
    {
        try
        {
            if (user.Roles.Contains(role))
                return false;

            await user.AddRoleAsync(role);
            _logger.LogInformation($"Роль '{role.Name}' выдана {user.Username}");
            return true;
        }
        catch (Discord.Net.HttpException ex)
        {
            _logger.LogError(ex, $"Ошибка Discord API при выдаче роли: {ex.Message}");
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Ошибка при выдаче роли");
            return false;
        }
    }

    // Забор роли у пользователя
    public async Task<bool> RemoveRoleFromUserAsync(SocketGuildUser user, SocketRole role)
    {
        try
        {
            if (!user.Roles.Contains(role))
                return false;

            await user.RemoveRoleAsync(role);
            _logger.LogInformation($"Роль '{role.Name}' забрана у {user.Username}");
            return true;
        }
        catch (Discord.Net.HttpException ex)
        {
            _logger.LogError(ex, $"Ошибка Discord API при заборе роли: {ex.Message}");
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Ошибка при заборе роли");
            return false;
        }
    }
}