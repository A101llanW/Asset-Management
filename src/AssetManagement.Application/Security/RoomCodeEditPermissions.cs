using System;

namespace AssetManagement.Application.Security
{
    /// <summary>
    /// Own right for changing a room or class tag initials (Department.AssetTagPrefix).
    /// Not Departments.Edit and not Settings.Manage; assignable to any role on the Roles page.
    /// </summary>
    public static class RoomCodeEditPermissions
    {
        public const string Edit = "Departments.EditRoomCode";
    }
}
