namespace EasyDownload.Services;

public static class AnnouncementPolicy
{
    public static int NextMilestone(double progress, int step)
    {
        if (step <= 0) throw new ArgumentOutOfRangeException(nameof(step));
        var milestone = ((int)Math.Floor(Math.Max(0, progress) / step) * step) + step;
        return Math.Min(100, milestone);
    }
}
