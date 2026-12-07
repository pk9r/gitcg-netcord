using NetCord.Services.ApplicationCommands;

namespace GitcgNetCord.MainApp.Enums;

public enum CardStatsOutputFormat
{
    [SlashCommandChoice(Name = "img-dashboard")]
    ImageDashboard,

    [SlashCommandChoice(Name = "img-charts")]
    ImageCharts,

    [SlashCommandChoice(Name = "embed")]
    Embed
}
