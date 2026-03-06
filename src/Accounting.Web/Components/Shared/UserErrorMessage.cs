namespace Accounting.Web.Components.Shared;

public static class UserErrorMessage
{
    public static string ForSave(Exception ex, string objectName)
    {
        if (ex is KeyNotFoundException)
            return $"{objectName} references missing data. Refresh the page and reselect related records.";

        if (ex is InvalidOperationException)
            return ex.Message;

        return $"Could not save {objectName.ToLowerInvariant()}. Please try again. If this keeps happening, contact support.";
    }

    public static string ForLoad(Exception ex, string objectName)
    {
        if (ex is KeyNotFoundException)
            return $"{objectName} was not found or is no longer available.";

        return $"Could not load {objectName.ToLowerInvariant()}. Please refresh and try again.";
    }

    public static string ForAction(Exception ex, string actionName)
    {
        if (ex is InvalidOperationException or KeyNotFoundException)
            return ex.Message;

        return $"{actionName} failed due to an unexpected error. Please retry.";
    }
}
