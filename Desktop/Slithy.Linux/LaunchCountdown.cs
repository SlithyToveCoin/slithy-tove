using System.Globalization;

namespace Slithy.Linux;

internal static class LaunchCountdown
{
    internal static readonly DateTimeOffset LaunchAt = new(2027, 1, 1, 17, 0, 0, TimeSpan.Zero);
    internal const string LaunchDate = "January 1, 2027 at 17:00 UTC";
    internal const string ReachedText = "Launch time reached. Check slithy.io for the live-network announcement.";

    internal static string TextAt(DateTimeOffset now)
    {
        long ticks = (LaunchAt - now).Ticks;
        if (ticks <= 0) return ReachedText;

        // Round up so the last partial second never looks like an early launch.
        long seconds = (ticks + TimeSpan.TicksPerSecond - 1) / TimeSpan.TicksPerSecond;
        long days = seconds / 86400;
        long hours = seconds / 3600 % 24;
        long minutes = seconds / 60 % 60;
        return string.Create(CultureInfo.InvariantCulture,
            $"Launch countdown: {days}d {hours:00}h {minutes:00}m {seconds % 60:00}s");
    }

    internal static string TimingHint(TimeZoneInfo timeZone)
    {
        DateTimeOffset local = TimeZoneInfo.ConvertTime(LaunchAt, timeZone);
        return LaunchDate + ".\nYour local time: " +
            local.ToString("MMMM d, yyyy 'at' HH:mm '(UTC'zzz')'", CultureInfo.CurrentCulture) +
            ".\nThe launch ceremony starts then. The live network follows after the final checks. " +
            "Watch slithy.io for the announcement. This countdown does not change your network.";
    }
}
