namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Distinguishes an output that appeared during commit from unrelated operating-system IO failures.</summary>
public static class ModelCommitClassifier
{
    /// <summary>Recognizes only the current platform's file-exists errors after a no-overwrite commit.</summary>
    /// <param name="error">The original commit exception.</param>
    /// <param name="overwrite">The commit's overwrite policy; failed replacements are never skips.</param>
    /// <returns>True only for Windows 80/183 or Unix 17 with overwrite disabled.</returns>
    /// <remarks>File.Exists is not evidence that the failure was a collision. Preserve every other OS error.</remarks>
    public static bool IsAppearedDuringCommit(IOException error, bool overwrite)
    {
        ArgumentNullException.ThrowIfNull(error);
        if (overwrite)
        {
            return false;
        }

        var code = error.HResult & 0xFFFF;
        return OperatingSystem.IsWindows() ? code is 80 or 183 : code == 17;
    }
}
