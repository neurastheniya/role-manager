using System.Collections.Generic;
using Microsoft.Extensions.Logging;

namespace RoleManagerBot.Config;

public class BotConfig
{
    public string Token { get; set; } = string.Empty;
    public ulong GuildId { get; set; }
    
    // ID канала для команд бота
    public ulong CommandsChannelId { get; set; } = 1473780085373927434;
    
    // ID роли shmabrothers (есть у всех обычных пользователей)
    public ulong ShmaBrothersRoleId { get; set; } = 1473712606588965018;
    
    // Роли модераторов (могут управлять обычными пользователями)
    public List<ulong> ModeratorRoleIds { get; set; } = new()
    {
        1473723238193434800 // moderation
    };
    
    // Привилегированные пользователи (вы)
    public List<ulong> PrivilegedUserIds { get; set; } = new()
    {
        1412942862051704904 // Ваш ID
    };
    
    public LogLevel MinimumLogLevel { get; set; } = LogLevel.Information;
}