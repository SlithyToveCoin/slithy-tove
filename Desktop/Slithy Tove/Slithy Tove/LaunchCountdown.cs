using System.Globalization;

namespace Slithy_Tove;

internal static class LaunchCountdown
{
    // This is the start of the launch ceremony, not a command to switch networks.
    internal static readonly DateTimeOffset LaunchUtc = new(2027, 1, 1, 17, 0, 0, TimeSpan.Zero);
    internal const string DateText = "January 1, 2027 at 17:00 UTC";
    internal const string ReachedText = "Launch time reached. Check slithy.io for the live-network announcement.";

    internal static string TextAt(DateTimeOffset now)
    {
        if (now >= LaunchUtc) return ReachedText;

        // Round up so the display does not reach zero before the scheduled time.
        long seconds = (long)Math.Ceiling((LaunchUtc - now).TotalSeconds);
        long days = seconds / 86400;
        long hours = seconds % 86400 / 3600;
        long minutes = seconds % 3600 / 60;
        long remainder = seconds % 60;
        return string.Create(CultureInfo.InvariantCulture,
            $"Launch countdown: {days}d {hours:00}h {minutes:00}m {remainder:00}s");
    }

    internal static string LocalDateText(TimeZoneInfo timeZone)
    {
        DateTimeOffset local = TimeZoneInfo.ConvertTime(LaunchUtc, timeZone);
        return local.ToString("MMMM d, yyyy 'at' h:mm tt 'UTC'zzz", CultureInfo.InvariantCulture);
    }
}
