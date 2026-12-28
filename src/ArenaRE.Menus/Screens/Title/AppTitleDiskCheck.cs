namespace ArenaRE;

/// <summary>Checks whether the user save drive has enough free disk space for classic Arena saves.</summary>
[App]
public class AppTitleDiskCheck(GameUserPaths userPaths)
{
    private const long MinFreeDiskSpaceBytes = 0x0050_0000L;

    /// <summary>Returns whether the save drive has at least the classic minimum free space threshold.</summary>
    public bool HasSufficientDiskSpace()
    {
        var root = Path.GetPathRoot(userPaths.SavesDirectory);

        if (string.IsNullOrEmpty(root))
            return true;

        var drives = DriveInfo.GetDrives();

        for (var i = 0; i < drives.Length; i++)
        {
            var drive = drives[i];

            if (!string.Equals(drive.Name, root, StringComparison.OrdinalIgnoreCase))
                continue;

            return !drive.IsReady || drive.AvailableFreeSpace >= MinFreeDiskSpaceBytes;
        }

        return true;
    }
}
