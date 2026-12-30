namespace TNTTBD.Services.Application.Dashboard;

/// <summary>
/// Resolves yearly recurring dates (birthdays, patron saint feast days) into a date window.
/// </summary>
public static class CelebrationCalendar
{
    /// <summary>
    /// Number of days after today included in the upcoming celebrations window.
    /// </summary>
    public const int WindowDays = 7;

    /// <summary>
    /// Returns the occurrence of the given month/day within [from, from + windowDays], or null.
    /// Feb 29 is celebrated on Feb 28 in non-leap years.
    /// </summary>
    public static DateOnly? OccurrenceWithin(int month, int day, DateOnly from, int windowDays = WindowDays)
    {
        if (month is < 1 or > 12 || day < 1)
        {
            return null;
        }

        DateOnly to = from.AddDays(windowDays);
        for (int year = from.Year; year <= to.Year; year++)
        {
            DateOnly? date = Resolve(year, month, day);
            if (date.HasValue && date.Value >= from && date.Value <= to)
            {
                return date;
            }
        }

        return null;
    }

    private static DateOnly? Resolve(int year, int month, int day)
    {
        int daysInMonth = DateTime.DaysInMonth(year, month);
        if (day > daysInMonth)
        {
            if (month == 2 && day == 29)
            {
                day = 28;
            }
            else
            {
                return null;
            }
        }

        return new DateOnly(year, month, day);
    }
}
