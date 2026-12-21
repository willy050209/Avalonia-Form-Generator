namespace AFG.Generators.Tests;

internal static class TestTempPathHelper
{
    /// <summary>
    /// 取得已正規化的暫存根目錄路徑。
    /// 在 macOS 上 /var 與 /tmp 為指向 /private/var、/private/tmp 的符號連結，
    /// 統一轉換為實體路徑可避免 MSBuild / NuGet 在 ProjectReference 還原時因路徑字串不一致而漏掉遞移套件。
    /// </summary>
    public static string GetTempPath()
    {
        var tempPath = Path.GetTempPath();
        if (OperatingSystem.IsMacOS())
        {
            var normalized = Path.TrimEndingDirectorySeparator(tempPath);
            if (normalized.StartsWith("/var/", StringComparison.Ordinal) ||
                normalized.StartsWith("/tmp/", StringComparison.Ordinal))
            {
                var privatePath = "/private" + normalized;
                if (Directory.Exists(privatePath))
                {
                    return privatePath + Path.DirectorySeparatorChar;
                }
            }
        }

        return tempPath;
    }
}
