using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;

namespace IoTLab.Editor
{
    /// <summary>
    /// Prepares the project for the Meta Quest 3 and builds the app. Everything that is normally clicked in Project Settings is set
    /// here, so the setup is the same on every machine:
    ///   - Android (the app on the headset): IL2CPP and 64 bits, Vulkan, the OpenXR loader with the Meta Quest feature and the Touch
    ///     controller profiles, and the mobile render pipeline settings that suit a headset.
    ///   - Windows, in the Editor: the OpenXR loader and the Touch profiles, so that Play works with the Quest connected by Quest Link.
    /// Menu "IoT Lab > Meta Quest 3". From the command line:
    /// Unity -batchmode -quit -projectPath [project] -executeMethod IoTLab.Editor.QuestSetup.Build
    /// Building needs the Android Build Support module of the Unity Editor (with OpenJDK and the Android SDK and NDK). Without that module
    /// the Android part of the XR setup is skipped with a warning, and the rest is applied.
    /// </summary>
    public static class QuestSetup
    {
        public const string OutputFile = "Build/Quest/iot-lab-quest3.apk";

        private const string ApplicationId = "com.iotlab.quebracabecaiot";
        private const string OpenXrLoader = "UnityEngine.XR.OpenXR.OpenXRLoader";
        private const string TouchProfileId = "com.unity.openxr.feature.input.oculustouch";
        private const string TouchPlusProfileId = "com.unity.openxr.feature.input.metaquestplus";
        private const string MetaQuestFeatureId = "com.unity.openxr.feature.metaquest";
        private const string MobilePipelineAsset = "Assets/Settings/Mobile_RPAsset.asset";

        /// <summary>The name Meta uses for the Quest 3 in the Android manifest.</summary>
        private const string Quest3ManifestName = "eureka";
        private const string Quest3SManifestName = "quest3s";

        [MenuItem("IoT Lab/Meta Quest 3/Configure Project")]
        public static void Configure()
        {
            ConfigurePlayer();

            // The Editor on Windows, for Play with Quest Link. The Meta Quest feature only exists for Android.
            ConfigureXr(BuildTargetGroup.Standalone, includeQuestFeature: false, required: true);

            // The headset app. The OpenXR settings of Android can only be created when the Android module is installed.
            bool androidModule = BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android);
            ConfigureXr(BuildTargetGroup.Android, includeQuestFeature: true, required: androidModule);

            ConfigureRenderPipeline();
            AssetDatabase.SaveAssets();
            Debug.Log("Meta Quest 3 setup done.\n" + Describe());
        }

        [MenuItem("IoT Lab/Meta Quest 3/Build APK")]
        public static void Build()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
            {
                throw new InvalidOperationException(
                    "The Android Build Support module is not installed for this Unity version. Add it (with OpenJDK and Android SDK & NDK) in Unity Hub > Installs > Add modules.");
            }

            string[] scenes = Array.ConvertAll(Array.FindAll(EditorBuildSettings.scenes, s => s.enabled), s => s.path);
            if (scenes.Length == 0) throw new InvalidOperationException("No enabled scene in the Build Settings.");

            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            Configure();
            ShaderAnchors.Ensure();
            Directory.CreateDirectory(Path.GetDirectoryName(OutputFile));

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = OutputFile,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            Debug.Log($"Quest build {summary.result}: {summary.totalErrors} errors, {summary.totalWarnings} warnings, " +
                      $"{summary.totalSize / (1024f * 1024f):F1} MB -> {Path.GetFullPath(OutputFile)}");
            if (summary.result != BuildResult.Succeeded) throw new Exception("Quest build failed: " + summary.result);
        }

        // ---------- Player ----------

        private static void ConfigurePlayer()
        {
            NamedBuildTarget android = NamedBuildTarget.Android;

            PlayerSettings.SetApplicationIdentifier(android, ApplicationId);
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            // The Quest 3 runs Android 12L (API 32). Older headsets are not a goal of this project.
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
            // A fixed number, not "automatic": the GitHub build reads it from the settings file to install the right Android platform.
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel34;

            // Vulkan is the graphics API Meta recommends for URP on the Quest.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            PlayerSettings.colorSpace = ColorSpace.Linear;

            // The lab never uses the network or the storage card, so the app asks for neither.
            PlayerSettings.Android.forceInternetPermission = false;
            PlayerSettings.Android.forceSDCardPermission = false;
        }

        // ---------- XR ----------

        /// <summary>
        /// Turns on the OpenXR loader and the Touch controller profiles for a platform.
        /// </summary>
        /// <param name="includeQuestFeature">Also turns on the Meta Quest feature and picks the Quest 3 as the target device (Android only).</param>
        /// <param name="required">When false, a platform whose OpenXR settings cannot be created (its build module is missing) is skipped with a warning.</param>
        private static void ConfigureXr(BuildTargetGroup group, bool includeQuestFeature, bool required)
        {
            // The container of the XR settings of every platform. Project Settings creates it the first time its page is opened.
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget container) || container == null)
            {
                Directory.CreateDirectory("Assets/XR");
                container = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(container, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, container, true);
            }
            if (!container.HasManagerSettingsForBuildTarget(group)) container.CreateDefaultManagerSettingsForBuildTarget(group);

            XRGeneralSettings general = container.SettingsForBuildTarget(group);
            general.InitManagerOnStart = true;
            XRManagerSettings manager = container.ManagerSettingsForBuildTarget(group);
            if (!XRPackageMetadataStore.AssignLoader(manager, OpenXrLoader, group))
                throw new InvalidOperationException("Could not turn on the OpenXR loader for " + group + ".");
            EditorUtility.SetDirty(general);
            EditorUtility.SetDirty(manager);

            // OpenXR itself: single pass instanced rendering draws both eyes in one go, which a headset needs to keep its frame rate.
            EnsureOpenXrPackageSettings(group);
            OpenXRSettings openXr = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            if (openXr == null)
            {
                if (required) throw new InvalidOperationException("The OpenXR settings for " + group + " could not be created.");
                Debug.LogWarning($"QuestSetup: the OpenXR settings for {group} were skipped because its build module is not installed. " +
                                 "The GitHub Actions build applies them.");
                return;
            }
            openXr.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            EditorUtility.SetDirty(openXr);

            FeatureHelpers.RefreshFeatures(group);
            if (includeQuestFeature) EnableFeature(group, MetaQuestFeatureId, required: true);
            EnableFeature(group, TouchProfileId, required: includeQuestFeature);
            EnableFeature(group, TouchPlusProfileId, required: false); // the controllers of the Quest 3
            if (includeQuestFeature) SelectQuest3AsTarget(group);
        }

        /// <summary>
        /// The OpenXR settings asset is normally created when the OpenXR page of Project Settings is opened for the first time.
        /// Nothing in the public API creates it, and without it the settings of the platform are not found, so the package's own
        /// method is called. That class is internal to the package, which is why it is reached by name.
        /// </summary>
        private static void EnsureOpenXrPackageSettings(BuildTargetGroup group)
        {
            if (OpenXRSettings.GetSettingsForBuildTargetGroup(group) != null) return;

            Type type = Type.GetType("UnityEditor.XR.OpenXR.OpenXRPackageSettings, Unity.XR.OpenXR.Editor");
            MethodInfo create = type?.GetMethod("GetOrCreateInstance", BindingFlags.Public | BindingFlags.Static);
            if (create == null)
                throw new InvalidOperationException("OpenXRPackageSettings.GetOrCreateInstance was not found. The OpenXR package changed: update QuestSetup.");
            create.Invoke(null, null);
        }

        private static OpenXRFeature EnableFeature(BuildTargetGroup group, string featureId, bool required)
        {
            OpenXRFeature feature = FeatureHelpers.GetFeatureWithIdForBuildTarget(group, featureId);
            if (feature == null)
            {
                if (required) throw new InvalidOperationException($"OpenXR feature not found for {group}: {featureId}");
                Debug.LogWarning($"QuestSetup: the OpenXR feature {featureId} does not exist for {group} and was skipped.");
                return null;
            }
            feature.enabled = true;
            EditorUtility.SetDirty(feature);
            return feature;
        }

        /// <summary>Marks the Quest 3 and Quest 3S as target devices of the app, in the Meta Quest feature.</summary>
        private static void SelectQuest3AsTarget(BuildTargetGroup group)
        {
            OpenXRFeature feature = FeatureHelpers.GetFeatureWithIdForBuildTarget(group, MetaQuestFeatureId);
            var serialized = new SerializedObject(feature);
            SerializedProperty devices = serialized.FindProperty("targetDevices");
            if (devices == null || !devices.isArray) return;

            bool found = false;
            for (int i = 0; i < devices.arraySize; i++)
            {
                SerializedProperty device = devices.GetArrayElementAtIndex(i);
                string name = device.FindPropertyRelative("manifestName").stringValue;
                if (name == Quest3ManifestName || name == Quest3SManifestName)
                {
                    device.FindPropertyRelative("enabled").boolValue = true;
                    found = true;
                }
            }
            if (!found) Debug.LogWarning("QuestSetup: the Quest 3 is not in the target device list of the Meta Quest feature.");

            // The lab never uses the network, so the Android manifest must not ask for the internet permission.
            SerializedProperty internet = serialized.FindProperty("forceRemoveInternetPermission");
            if (internet != null) internet.boolValue = true;
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(feature);
        }

        // ---------- Render pipeline ----------

        /// <summary>
        /// The URP asset used on Android (quality level "Mobile"). A headset draws the scene twice and needs 4x anti-aliasing to keep
        /// edges clean, so MSAA is turned on and the render scale is left at 1. HDR is not needed and costs memory bandwidth.
        /// </summary>
        private static void ConfigureRenderPipeline()
        {
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(MobilePipelineAsset);
            if (asset == null)
            {
                Debug.LogWarning("QuestSetup: " + MobilePipelineAsset + " was not found, the render pipeline was not adjusted.");
                return;
            }
            asset.msaaSampleCount = 4;
            asset.renderScale = 1f;
            asset.supportsHDR = false;
            EditorUtility.SetDirty(asset);
        }

        // ---------- Report ----------

        /// <summary>True when the OpenXR loader is on for the Editor on Windows, which is what Play needs to use Quest Link.</summary>
        public static bool IsPcXrConfigured() => HasOpenXrLoader(BuildTargetGroup.Standalone);

        private static bool HasOpenXrLoader(BuildTargetGroup group)
        {
            XRGeneralSettings general = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(group);
            if (general == null || general.Manager == null) return false;
            foreach (XRLoader loader in general.Manager.activeLoaders)
                if (loader != null && loader.GetType().Name == "OpenXRLoader") return true;
            return false;
        }

        private static bool IsEnabled(BuildTargetGroup group, string featureId)
        {
            OpenXRFeature feature = FeatureHelpers.GetFeatureWithIdForBuildTarget(group, featureId);
            return feature != null && feature.enabled;
        }

        /// <summary>A short text with the settings that matter, used by the log and to check the setup.</summary>
        public static string Describe()
        {
            return $"applicationId={PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android)}\n" +
                   $"scriptingBackend={PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android)}\n" +
                   $"architectures={PlayerSettings.Android.targetArchitectures}\n" +
                   $"minSdk={PlayerSettings.Android.minSdkVersion}\n" +
                   $"graphicsApis={string.Join(",", PlayerSettings.GetGraphicsAPIs(BuildTarget.Android))}\n" +
                   $"pc.openXrLoader={HasOpenXrLoader(BuildTargetGroup.Standalone)}\n" +
                   $"pc.touchProfile={IsEnabled(BuildTargetGroup.Standalone, TouchProfileId)}\n" +
                   $"pc.touchPlusProfile={IsEnabled(BuildTargetGroup.Standalone, TouchPlusProfileId)}\n" +
                   $"android.openXrLoader={HasOpenXrLoader(BuildTargetGroup.Android)}\n" +
                   $"android.metaQuestFeature={IsEnabled(BuildTargetGroup.Android, MetaQuestFeatureId)}\n" +
                   $"android.touchProfile={IsEnabled(BuildTargetGroup.Android, TouchProfileId)}\n" +
                   $"android.touchPlusProfile={IsEnabled(BuildTargetGroup.Android, TouchPlusProfileId)}\n" +
                   $"msaa={AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(MobilePipelineAsset)?.msaaSampleCount}";
        }
    }
}
