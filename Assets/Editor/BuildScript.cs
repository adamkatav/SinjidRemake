using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Command line builds. Run from batch mode:
///   Unity -batchmode -nographics -quit -projectPath . -buildTarget Android -executeMethod BuildScript.Android
/// Environment variables:
///   SINJID_PACKAGE_ID     package name (default com.adamkatav.sinjidremake)
///   SINJID_VERSION_CODE   Android versionCode (build-android.sh: number of git commits)
///   SINJID_ANDROID_ARCHS  optional, e.g. "ARM64,X86_64" for an emulator test build; the APK name gets a suffix
///   SINJID_KEYSTORE, SINJID_KEYSTORE_PASS, SINJID_KEY_ALIAS, SINJID_KEY_PASS
///                         release signing; if any is missing the build uses the debug key
/// </summary>
public static class BuildScript
{
    const string DefaultPackageId = "com.adamkatav.sinjidremake";
    const string OutputDir = "Builds/Android";

    public static void Android()
    {
        try
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android &&
                !EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android))
            {
                Fail("Could not switch the active build target to Android.");
                return;
            }

            string packageId = Env("SINJID_PACKAGE_ID") ?? DefaultPackageId;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, packageId);
            EditorUserBuildSettings.buildAppBundle = false;
            if (int.TryParse(Env("SINJID_VERSION_CODE"), out int versionCode))
                PlayerSettings.Android.bundleVersionCode = versionCode; // must grow for every update (F-Droid, Play)
            ConfigureSigning();

            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                Fail("No scenes are enabled in EditorBuildSettings.");
                return;
            }

            Directory.CreateDirectory(OutputDir);
            string archs = Env("SINJID_ANDROID_ARCHS");
            AndroidArchitecture originalArchs = PlayerSettings.Android.targetArchitectures;
            string suffix = "";
            if (archs != null)
            {
                PlayerSettings.Android.targetArchitectures = archs.Split(',')
                    .Select(a => (AndroidArchitecture)Enum.Parse(typeof(AndroidArchitecture), a.Trim(), true))
                    .Aggregate(AndroidArchitecture.None, (all, a) => all | a);
                suffix = "-" + archs.Replace(",", "-").Replace(" ", "").ToLowerInvariant();
                Debug.Log($"[BuildScript] Target architectures: {PlayerSettings.Android.targetArchitectures}");
            }
            string apk = Path.Combine(OutputDir, $"SinjidRemake-{PlayerSettings.bundleVersion}{suffix}.apk");

            Debug.Log($"[BuildScript] Building {apk}\n  package: {packageId}\n  version: {PlayerSettings.bundleVersion} " +
                      $"(code {PlayerSettings.Android.bundleVersionCode})\n  scenes: {string.Join(", ", scenes)}");

            BuildReport report;
            try
            {
                report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = apk,
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                    options = BuildOptions.None,
                });
            }
            finally
            {
                // A test build must not change the saved player settings (release stays ARM64 only).
                PlayerSettings.Android.targetArchitectures = originalArchs;
            }

            BuildSummary summary = report.summary;
            Debug.Log($"[BuildScript] Result: {summary.result}\n  output: {summary.outputPath}\n" +
                      $"  size: {summary.totalSize} bytes\n  time: {summary.totalTime}\n" +
                      $"  errors: {summary.totalErrors}, warnings: {summary.totalWarnings}");

            if (summary.result != BuildResult.Succeeded)
            {
                foreach (var message in report.steps.SelectMany(s => s.messages).Where(m => m.type == LogType.Error || m.type == LogType.Exception))
                    Debug.LogError("[BuildScript] " + message.content);
                Fail($"Build {summary.result}.");
                return;
            }

            Debug.Log("[BuildScript] APK: " + Path.GetFullPath(apk));
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            Fail("Build threw an exception.");
        }
    }

    static void ConfigureSigning()
    {
        string keystore = Env("SINJID_KEYSTORE");
        string keystorePass = Env("SINJID_KEYSTORE_PASS");
        string alias = Env("SINJID_KEY_ALIAS");
        string keyPass = Env("SINJID_KEY_PASS");

        if (keystore != null && keystorePass != null && alias != null && keyPass != null)
        {
            if (!File.Exists(keystore))
                throw new FileNotFoundException("SINJID_KEYSTORE does not exist", keystore);
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = keystore;
            PlayerSettings.Android.keystorePass = keystorePass;
            PlayerSettings.Android.keyaliasName = alias;
            PlayerSettings.Android.keyaliasPass = keyPass;
            Debug.Log($"[BuildScript] Signing with keystore {keystore}, alias {alias}.");
            return;
        }

        PlayerSettings.Android.useCustomKeystore = false;
        const string banner = "################################################################";
        Debug.LogWarning($"{banner}\n[BuildScript] WARNING: SINJID_KEYSTORE / SINJID_KEYSTORE_PASS / SINJID_KEY_ALIAS / " +
                         $"SINJID_KEY_PASS are not all set.\n[BuildScript] The APK is signed with the DEBUG key. " +
                         $"Do not publish it: release builds cannot be installed over it.\n{banner}");
    }

    static string Env(string name)
    {
        string value = Environment.GetEnvironmentVariable(name);
        return string.IsNullOrEmpty(value) ? null : value;
    }

    static void Fail(string message)
    {
        Debug.LogError("[BuildScript] FAILED: " + message);
        EditorApplication.Exit(1);
    }
}
