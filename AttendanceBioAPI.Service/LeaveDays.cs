namespace AttendanceBioAPI.Service;

public static class LeaveDays
{
    /// <summary>Days from the first to the last date inclusive, optionally leaving out Saturdays and Sundays.</summary>
    public static int Count(DateTime from, DateTime to, bool excludeWeekends)
    {
        var days = 0;
        for (var day = from.Date; day <= to.Date; day = day.AddDays(1))
        {
            if (!excludeWeekends || (day.DayOfWeek != DayOfWeek.Saturday && day.DayOfWeek != DayOfWeek.Sunday))
                days++;
        }

        return days;
    }
}
