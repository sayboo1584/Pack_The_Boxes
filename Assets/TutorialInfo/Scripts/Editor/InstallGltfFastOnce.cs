using System.IO;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

[InitializeOnLoad]
internal static class InstallGltfFastOnce
{
    private const string PackageId = "com.unity.cloud.gltfast";
    private const string StatusPath = "Temp/CodexGltfFastInstall.status";
    private static AddRequest request;

    static InstallGltfFastOnce()
    {
        EditorApplication.delayCall += Install;
    }

    private static void Install()
    {
        if (SessionState.GetBool("Codex.InstallGltfFastOnce", false) ||
            UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/" + PackageId) != null)
        {
            return;
        }

        SessionState.SetBool("Codex.InstallGltfFastOnce", true);
        File.WriteAllText(StatusPath, "Resolving " + PackageId);
        request = Client.Add(PackageId);
        EditorApplication.update += CheckResult;
    }

    private static void CheckResult()
    {
        if (!request.IsCompleted)
        {
            return;
        }

        EditorApplication.update -= CheckResult;
        if (request.Status == StatusCode.Success)
        {
            File.WriteAllText(StatusPath, "Installed " + request.Result.packageId);
        }
        else
        {
            File.WriteAllText(StatusPath, "Failed: " + request.Error.message);
            Debug.LogError(request.Error.message);
        }
    }
}
