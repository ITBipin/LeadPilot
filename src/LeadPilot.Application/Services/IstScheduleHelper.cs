namespace LeadPilot.Application.Services;

/// <summary>
/// Resolves Indian Standard Time (IST / UTC+05:30) cleanly across Windows and Linux
/// and calculates next scheduled runs for 08:00, 13:30, and 18:00 IST.
/// </summary>
public static class IstScheduleHelper
{
    public static readonly (TimeSpan Time, string Label)[] DailySlots =
    [
        (new TimeSpan(8, 0, 0), "08:00 IST"),
        (new TimeSpan(13, 30, 0), "13:30 IST"),
        (new TimeSpan(18, 0, 0), "18:00 IST")
    ];

    public static TimeZoneInfo GetIstTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("India Standard Time");
        }
        catch (TimeZoneNotFoundException)
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");
            }
            catch (TimeZoneNotFoundException)
            {
                return TimeZoneInfo.CreateCustomTimeZone("IST", TimeSpan.FromHours(5.5), "India Standard Time", "IST");
            }
        }
    }

    public static (DateTimeOffset NextRunUtc, string SlotLabel) GetNextSlot(DateTimeOffset utcNow)
    {
        var ist = GetIstTimeZone();
        var nowIst = TimeZoneInfo.ConvertTime(utcNow, ist);
        var todayIst = nowIst.Date;

        foreach (var (slotTime, label) in DailySlots)
        {
            var candidateLocal = todayIst + slotTime;
            var candidateIst = new DateTimeOffset(candidateLocal, ist.GetUtcOffset(candidateLocal));
            if (candidateIst > nowIst.AddSeconds(1))
            {
                return (candidateIst.ToUniversalTime(), label);
            }
        }

        // Next day's first slot (08:00 IST)
        var tomorrowLocal = todayIst.AddDays(1) + DailySlots[0].Time;
        var tomorrowIst = new DateTimeOffset(tomorrowLocal, ist.GetUtcOffset(tomorrowLocal));
        return (tomorrowIst.ToUniversalTime(), DailySlots[0].Label);
    }

    public static (DateTimeOffset StartUtc, DateTimeOffset EndUtc) GetTodayIstBoundsUtc(DateTimeOffset utcNow)
    {
        var ist = GetIstTimeZone();
        var nowIst = TimeZoneInfo.ConvertTime(utcNow, ist);
        var startLocal = nowIst.Date;
        var startIst = new DateTimeOffset(startLocal, ist.GetUtcOffset(startLocal));
        var endIst = startIst.AddDays(1);
        return (startIst.ToUniversalTime(), endIst.ToUniversalTime());
    }
}
