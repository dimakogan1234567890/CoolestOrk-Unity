using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CoolestOrc.Editor
{
    [InitializeOnLoad]
    public static class OrcsProjectTools
    {
        private const string Scene = "Assets/Scenes/Main.unity";
        private const string SetupMarker = "ProjectSettings/OrcsSetupVersion.txt";

        static OrcsProjectTools() { EditorApplication.delayCall += FirstOpen; }
        private static void FirstOpen()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            { EditorApplication.delayCall += FirstOpen; return; }
            if (File.Exists(SetupMarker) && File.ReadAllText(SetupMarker).Trim() == "3") return;
            ConfigureAndroid();
            File.WriteAllText(SetupMarker, "3\n");
            Debug.Log("Orcs project configured. Open Assets/Scenes/Main.unity and press Play.");
        }

        [MenuItem("Orcs/1. Open game scene")]
        public static void OpenGame()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(Scene);
        }

        [MenuItem("Orcs/2. Configure Android")]
        public static void ConfigureAndroid()
        {
            PlayerSettings.companyName = "DmitryKogan";
            PlayerSettings.productName = "Самый крутой орк";
            PlayerSettings.bundleVersion = "0.3.0";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.dmitrykogan.coolestorc");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.bundleVersionCode = 3;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.runInBackground = false;
            // UI Toolkit uses the built-in input path in this project. Do not require an Input System package.
            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            var input = settings.FindProperty("activeInputHandler");
            if (input != null) { input.intValue = 0; settings.ApplyModifiedPropertiesWithoutUndo(); }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) };
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Orcs/3. Build development APK")]
        public static void BuildAndroid()
        {
            // Windows Android tooling can reject non-ASCII project paths before compilation.
            string projectPath = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            foreach (char character in projectPath)
                if (character > 127) throw new InvalidOperationException("For an Android build, copy the complete project to an ASCII path such as C:/UnityProjects/CoolestOrc and open that copy in Unity Hub. See Docs/Unity-Android-Guide.md.");
            ConfigureAndroid();
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
                throw new InvalidOperationException("Install Android Build Support, Android SDK & NDK Tools and OpenJDK for this Unity Editor in Unity Hub.");
            // Batch builds must receive -buildTarget Android at startup.
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                if (Application.isBatchMode) throw new InvalidOperationException("Restart Unity with -buildTarget Android before invoking BuildAndroid.");
                if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android))
                    throw new InvalidOperationException("Could not switch the project to Android.");
            }
            Directory.CreateDirectory("Builds/Android");
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { Scene }, locationPathName = "Builds/Android/CoolestOrc-dev.apk",
                target = BuildTarget.Android, options = BuildOptions.Development
            });
            if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Android build failed: " + report.summary.result);
            Debug.Log("Android APK created: " + report.summary.outputPath);
        }

        [MenuItem("Orcs/4. Open save folder")]
        public static void OpenSaveFolder()
        {
            Directory.CreateDirectory(Application.persistentDataPath);
            EditorUtility.RevealInFinder(Application.persistentDataPath);
        }
    }
}
