using GitcgSkia.ImageCreators.CardStats.Charts;
using GitcgSkia.ImageCreators.CardStats.Dashboard;

namespace GitcgNetCord.MainApp.Models;

public class CardStatsImageCreatorCollection(
    DashboardCardStatsImageCreator dashboard,
    ChartsCardStatsImageCreator charts
)
{
    public DashboardCardStatsImageCreator Dashboard { get; } = dashboard;
    public ChartsCardStatsImageCreator Charts { get; } = charts;
}
