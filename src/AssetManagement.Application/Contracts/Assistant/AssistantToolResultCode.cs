namespace AssetManagement.Application.Contracts.Assistant
{
    public enum AssistantToolResultCode
    {
        Ok = 0,
        Forbidden = 1,
        NotFound = 2,
        Invalid = 3,
        Conflict = 4,
        ConfirmRequired = 5,
        NeedsClarification = 6
    }
}