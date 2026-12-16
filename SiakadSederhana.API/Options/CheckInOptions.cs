namespace SiakadSederhana.API.Options
{
    public class CheckInOptions
    {
        public const string SectionName = "CheckIn";

        public bool EnforceSameDay { get; set; } = true;
        public bool EnforceTimeWindow { get; set; } = true;
        public int MinutesBefore { get; set; } = 30;
        public int MinutesAfter { get; set; } = 60;
        public int MaxFutureSkewMinutes { get; set; } = 5;
        public string TimeZoneId { get; set; } = "Asia/Jakarta";

        public TimeZoneInfo ResolveTimeZone()
        {
            var kandidat = new[] { TimeZoneId, "Asia/Jakarta", "SE Asia Standard Time" };
            foreach (var id in kandidat)
            {
                if (!string.IsNullOrWhiteSpace(id) &&
                    TimeZoneInfo.TryFindSystemTimeZoneById(id, out var tz))
                {
                    return tz;
                }
            }

            // Fallback bila host tidak memiliki tabel ICU/Windows untuk WIB.
            return TimeZoneInfo.CreateCustomTimeZone(
                "WIB", TimeSpan.FromHours(7), "Western Indonesia Time", "WIB");
        }
    }
}
