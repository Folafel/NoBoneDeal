using System.Collections.Generic;

namespace NoBoneDeal.Rounds;

public enum RoundPhase
{
    Intermission,
    Negotiation,
    Day,
    Ending,
    MatchOver,
}

public sealed class RoundSnapshot
{
    public RoundPhase Phase { get; set; } = RoundPhase.Intermission;
    public int RoundNumber { get; set; }                 // 1-5, Monday-Friday
    public int TotalRounds { get; set; }
    public float SecondsRemaining { get; set; }
    public bool TimerAccelerated { get; set; }
    public string WinnerTeam { get; set; }               // Team.TeamName, null for draw
    public Dictionary<string, int> RoundWins { get; set; } = new();
    public string Mission { get; set; } = "";
    public bool IsDeadDrop { get; set; }
}

public static class RoundKeys
{
    public const string State = "NoBoneDeal.Round.State";
    public const string TeamRequest = "NoBoneDeal.Team.Request";
}

public static class RoundInfo
{
    public const int TotalRounds = 5;

    private static readonly string[] DayNames =
    {
        "Monday",
        "Tuesday",
        "Wednesday",
        "Thursday",
        "Friday",
    };

    public static string GetDayName(int roundNumber)
    {
        int index = roundNumber - 1;

        if (index < 0)
            return DayNames[0];

        if (index >= DayNames.Length)
            return DayNames[DayNames.Length - 1];

        return DayNames[index];
    }

    public static bool IsFriday(int roundNumber) => roundNumber >= TotalRounds;

    public static string GetMission(int roundNumber)
    {
        if (IsFriday(roundNumber))
            return "Dead Drop: recover the project from the drop point.";

        return "Secure the Project: recover the project drop before the other companies.";
    }
}
