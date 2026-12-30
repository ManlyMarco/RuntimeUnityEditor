using System;
using System.Collections.Generic;
using System.Linq;
using RuntimeUnityEditor.Core.UI;
using RuntimeUnityEditor.Core.Utils;
using RuntimeUnityEditor.Core.Utils.Abstractions;
using UnityEngine;

namespace RuntimeUnityEditor.Core
{
    // Positions persisted by RUE are in logical GUI units. Game raycasts and
    // screen-space overlays must continue to use the original pixel coordinates.
    internal static class EditorScreen
    {
        internal static float Scale { get; set; } = 1f;
        internal static int Width => (int)(Screen.width / Scale);
        internal static int Height => (int)(Screen.height / Scale);
        internal static Vector2 MousePosition
        {
            get
            {
                var pixel = UnityInput.Current.mousePosition;
                return new Vector2(pixel.x / Scale, (Screen.height - pixel.y) / Scale);
            }
        }

        internal static Vector2 FromGUI(Vector2 point) => GUIUtility.GUIToScreenPoint(point) / Scale;
        internal static Vector2 ToGUI(Vector2 point) => GUIUtility.ScreenToGUIPoint(point * Scale);
    }

    /// <summary>
    /// Main class of RUE. It initializes and manages all of the features, and propagates events to them.
    /// To access individual features, reference them directly by using <see cref="FeatureBase{T}.Initialized"/> and <see cref="FeatureBase{T}.Instance"/>.
    /// </summary>
    public class RuntimeUnityEditorCore
    {
        /// <summary>
        /// Version constant for use in version checks.
        /// Beware that this is a const and it will be burned as a string into your assembly at build time.
        /// To see the version that is currently installed use <see cref="InstalledVersion"/>.
        /// </summary>
        public const string Version = Constants.Version;

        /// <summary>
        /// Get the currently installed version at runtime.
        /// For use whenever the running instance version number is needed, instead of the version of the RUE assembly your plugin was compiled against.
        /// </summary>
        public static string InstalledVersion => Version;

        /// <summary>
        /// GUID for use in version and dependency checks.
        /// Beware that this is a const and it will be burned as a string into your assembly. This shouldn't be an issue since this should never change.
        /// </summary>
        public const string GUID = "RuntimeUnityEditor";

        #region Public API

        /// <summary>
        /// Current instance of RuntimeUnityEditor.
        /// Use <see cref="IsInitialized"/> to check if initialization has been finished.
        /// </summary>
        public static RuntimeUnityEditorCore Instance { get; private set; }

        /// <summary>
        /// Check if RuntimeUnityEditor has finished initializing.
        /// If this method is called from a background thread and the initialization is currently
        /// in progress, it will block until initialization finishes (or fails).
        /// </summary>
        public static bool IsInitialized()
        {
            lock (GUID)
            {
                return Instance != null;
            }
        }

        /// <summary>
        /// Hotkey used to show/hide RuntimeUnityEditor. Changing this at runtime also updates the config file, so the value will be set on the next start.
        /// </summary>
        /// <remarks>
        /// Avoid changing the hotkey through code since it will overwrite user setting. Set the <see cref="Show"/> property instead if you need to show/hide RUE at specific times.
        /// </remarks>
        public KeyCode ShowHotkey
        {
            get => _showHotkey?.Value ?? KeyCode.F12;
            set => _showHotkey.Value = value;
        }

        /// <summary>
        /// Show RuntimeUnityEditor interface (global toggle controlled by the hotkey).
        /// When hidden, most of the features are disabled/paused to minimize performance penalty.
        /// </summary>
        public bool Show
        {
            get => Taskbar.Instance.Enabled;
            set
            {
                if (Taskbar.Instance.Enabled == value) return;
                Taskbar.Instance.Enabled = value;

                for (var index = 0; index < _initializedFeatures.Count; index++)
                    _initializedFeatures[index].OnEditorShownChanged(value);
            }
        }

        /// <summary>
        /// Features that have been successfully initialized so far and are available to the user.
        /// </summary>
        public IEnumerable<IFeature> InitializedFeatures => _initializedFeatures;

        /// <summary>
        /// Add a new feature to RuntimeUnityEditor.
        /// Will throw if the feature fails to initialize.
        /// </summary>
        public void AddFeature(IFeature feature)
        {
            AddFeatureInt(feature);
            Taskbar.Instance.SetFeatures(_initializedFeatures);
        }

        /// <summary>
        /// Remove a feature from RuntimeUnityEditor.
        /// Any added config settings will not be removed, but the feature will no longer be shown in the taskbar or receive events.
        /// </summary>
        /// <returns>True if the feature existed and was removed, false if nothing was done.</returns>
        public bool RemoveFeature(IFeature feature)
        {
            if (_initializedFeatures.Remove(feature))
            {
                Taskbar.Instance.SetFeatures(_initializedFeatures);
                return true;
            }
            return false;
        }

        #endregion

        internal static MonoBehaviour PluginObject => _initSettings.PluginMonoBehaviour;
        internal static ILoggerWrapper Logger => _initSettings.LoggerWrapper;

        private static InitSettings _initSettings;
        private readonly List<IFeature> _initializedFeatures = new List<IFeature>();
        private readonly InitSettings.Setting<KeyCode> _showHotkey;
        private readonly InitSettings.Setting<float> _uiScale;

        /// <summary>
        /// Initialize RuntimeUnityEditor. Can only be ran once. Must run on the main Unity thread.
        /// Must complete before accessing any of RuntimeUnityEditor's features or they may not be initialized.
        /// </summary>
        internal RuntimeUnityEditorCore(InitSettings initSettings)
        {
            lock (GUID)
            {
                if (Instance != null)
                    throw new InvalidOperationException("Can create only one instance of the Core object");

                _initSettings = initSettings;

                Instance = this;

                try
                {
                    _showHotkey = initSettings.RegisterSetting("General", "Open/close runtime editor", KeyCode.F12, "");
                    _uiScale = initSettings.RegisterSetting("General", "UI Scale", 1f,
                        "Editor UI scale (0.5 to 3). 1 = 100%, 1.5 = 150%. Does not change the game UI.");
                    UpdateScale();

                    var iFeatureType = typeof(IFeature);
                    // Create all instances first so they are accessible in Initialize methods in case there's crosslinking spaghetti
                    List<IFeature> allFeatures = new List<IFeature>();
                    var featureTotal = 0;
                    foreach (var type in typeof(RuntimeUnityEditorCore).Assembly.GetTypesSafe())
                    {
                        try
                        {
                            if (!type.IsAbstract && iFeatureType.IsAssignableFrom(type))
                            {
                                featureTotal++;
                                try
                                {
                                    allFeatures.Add((IFeature)Activator.CreateInstance(type));
                                }
                                catch (Exception e)
                                {
                                    Logger.Log(LogLevel.Warning, $"Failed to create instance of {type.Name} - {e}");
                                }
                            }
                        }
                        catch (TypeLoadException e)
                        {
                            Logger.Log(LogLevel.Warning, $"Failed to load type information of {type.Name}, some dll is likly missing - {e}");
                        }
                    }

                    foreach (var feature in allFeatures)
                    {
                        try
                        {
                            AddFeatureInt(feature);
                        }
                        catch (Exception e)
                        {
                            if (feature is Taskbar)
                                throw new InvalidOperationException("WindowManager somehow failed to initialize! I am die, thank you forever.", e);

                            Logger.Log(LogLevel.Warning, $"Failed to initialize {feature.GetType().Name} - {(e is NotSupportedException ? e.Message : e.ToString())}");
                        }
                    }

                    Taskbar.Instance.SetFeatures(_initializedFeatures);

                    Logger.Log(LogLevel.Info, $"Successfully initialized {_initializedFeatures.Count}/{featureTotal} features: {string.Join(", ", _initializedFeatures.Select(x => x.GetType().Name).ToArray())}");
                }
                catch
                {
                    Instance = null;
                    throw;
                }
            }
        }

        private void AddFeatureInt(IFeature feature)
        {
            feature.OnInitialize(_initSettings);

            _initializedFeatures.Add(feature);
        }

        #region Unity callbacks (called by the modloader-specific part of this plugin)

        internal void SetUiScale(float scale)
        {
            // Apply on the next Update, not halfway through an IMGUI event.
            _uiScale.Value = Mathf.Clamp(Mathf.Round(scale * 100f) / 100f, 0.5f, 3f);
        }

        private void UpdateScale()
        {
            var value = _uiScale.Value;
            EditorScreen.Scale = float.IsNaN(value) || float.IsInfinity(value) || value <= 0
                ? 1f : Mathf.Clamp(value, 0.5f, 3f);
        }

        internal void OnGUI()
        {
            if (Show)
            {
                var originalSkin = GUI.skin;
                var scale = EditorScreen.Scale;
                var originalMatrix = scale == 1f ? default(Matrix4x4) : GUI.matrix;
                try
                {
                    if (scale != 1f)
                        GUI.matrix = originalMatrix * Matrix4x4.Scale(new Vector3(scale, scale, 1f));
                    GUI.skin = InterfaceMaker.CustomSkin;
                    for (var index = 0; index < _initializedFeatures.Count; index++)
                        _initializedFeatures[index].OnOnGUI();
                }
                finally
                {
                    GUI.skin = originalSkin;
                    if (scale != 1f) GUI.matrix = originalMatrix;
                }
            }
        }

        internal void Update()
        {
            UpdateScale();
            if (UnityInput.Current.GetKeyDown(ShowHotkey))
                Show = !Show;

            if (Show)
            {
                for (var index = 0; index < _initializedFeatures.Count; index++)
                    _initializedFeatures[index].OnUpdate();
            }
        }

        internal void LateUpdate()
        {
            if (Show)
            {
                for (var index = 0; index < _initializedFeatures.Count; index++)
                    _initializedFeatures[index].OnLateUpdate();
            }
        }

        #endregion
    }
}
