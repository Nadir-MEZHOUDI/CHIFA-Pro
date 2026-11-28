using System.Security.AccessControl;
using System.Security.Principal;

namespace CHIFA.Agent;

/// <summary>The agent's own files under ProgramData, shared by the Windows service and SmartCHIFA.</summary>
public static class SharedFile
{
    public static string Folder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "SmartCHIFA");

    /// <summary>
    /// What the LocalSystem service creates is read-only for the pharmacist's Windows account, and SmartCHIFA
    /// could then no longer write it when it answers the phones itself. A folder passes the right to what is
    /// created in it later. Best effort: only the owner or an administrator may change it.
    /// </summary>
    public static void AllowUsers(FileSystemInfo item, ILogger logger)
    {
        if (!OperatingSystem.IsWindows())
            return;
        try
        {
            var Users = new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null);
            switch (item)
            {
                case DirectoryInfo folder:
                    var folderSecurity = folder.GetAccessControl();
                    folderSecurity.AddAccessRule(new FileSystemAccessRule(Users, FileSystemRights.Modify,
                        InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
                    folder.SetAccessControl(folderSecurity);
                    break;
                case FileInfo file:
                    var fileSecurity = file.GetAccessControl();
                    fileSecurity.AddAccessRule(new FileSystemAccessRule(Users, FileSystemRights.Modify, AccessControlType.Allow));
                    file.SetAccessControl(fileSecurity);
                    break;
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or InvalidOperationException or PrivilegeNotHeldException)
        {
            logger.LogDebug(ex, "Could not open {Path} to the Users group", item.FullName);
        }
    }
}
