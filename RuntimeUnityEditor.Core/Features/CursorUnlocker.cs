using System;
using System.Reflection;
using RuntimeUnityEditor.Core.Utils.Abstractions;
using UnityEngine;

#pragma warning disable CS1591

namespace RuntimeUnityEditor.Core
{
    /// <summary>
    /// Feature that forces the mouse cursor to stay unlocked/visible. Might cause issues with some games, especially FPSes.
    /// </summary>
    public sealed class CursorUnlocker : FeatureBase<CursorUnlocker>
    {
        private bool _obsoleteCursor;

        private PropertyInfo _curLockState;
        private PropertyInfo _curVisible;

        private int _previousCursorLockState;
        private bool _previousCursorVisible = true;
        private bool _hasPreviousCursorState;

        private bool _hasSceneSnapshot;
        private int _openedSceneCount;
        private int _openedSceneHash;
        private string _openedSceneName;

        protected override void Initialize(InitSettings initSettings)
        {
            // Reflection for compatibility with Unity 4.x
            var tCursor = typeof(Cursor);

            _curLockState = tCursor.GetProperty("lockState", BindingFlags.Static | BindingFlags.Public);
            _curVisible = tCursor.GetProperty("visible", BindingFlags.Static | BindingFlags.Public);

            if (_curLockState == null || _curVisible == null)
            {
                _obsoleteCursor = true;

                _curLockState = typeof(Screen).GetProperty("lockCursor", BindingFlags.Static | BindingFlags.Public);
                _curVisible = typeof(Screen).GetProperty("showCursor", BindingFlags.Static | BindingFlags.Public);

                if (_curLockState == null || _curVisible == null)
                    throw new InvalidOperationException("Unsupported Cursor class");
            }

            DisplayName = "Unlock cursor";
            Enabled = true;
            DisplayType = FeatureDisplayType.Hidden;
        }

        protected override void Update()
        {
            if (_obsoleteCursor)
                _curLockState.SetValue(null, false, null);
            else
                _curLockState.SetValue(null, 0, null);

            _curVisible.SetValue(null, true, null);
        }

        protected override void LateUpdate()
        {
            if (_obsoleteCursor)
                _curLockState.SetValue(null, false, null);
            else
                _curLockState.SetValue(null, 0, null);

            _curVisible.SetValue(null, true, null);
        }

        protected override void OnGUI()
        {
            if (_obsoleteCursor)
                _curLockState.SetValue(null, false, null);
            else
                _curLockState.SetValue(null, 0, null);

            _curVisible.SetValue(null, true, null);
        }

        protected override void VisibleChanged(bool visible)
        {
            if (visible)
            {
                _previousCursorLockState = _obsoleteCursor ? Convert.ToInt32((bool)_curLockState.GetValue(null, null)) : (int)_curLockState.GetValue(null, null);
                _previousCursorVisible = (bool)_curVisible.GetValue(null, null);
                _hasPreviousCursorState = true;
                CaptureSceneSnapshot();
            }
            else
            {
                if (_hasPreviousCursorState && (!_previousCursorVisible || _previousCursorLockState != 0))
                {
                    if (HasSceneChangedSinceOpen())
                        ApplyCursorState(0, true);
                    else
                        ApplyCursorState(_previousCursorLockState, _previousCursorVisible);
                }

                _hasPreviousCursorState = false;
                _previousCursorLockState = 0;
                _previousCursorVisible = true;
                _hasSceneSnapshot = false;
            }
        }

        private void ApplyCursorState(int lockState, bool visible)
        {
            if (_obsoleteCursor)
                _curLockState.SetValue(null, Convert.ToBoolean(lockState), null);
            else
                _curLockState.SetValue(null, lockState, null);

            _curVisible.SetValue(null, visible, null);
        }

        private void CaptureSceneSnapshot()
        {
            _hasSceneSnapshot = false;

            try
            {
                if (UnityFeatureHelper.TryGetSceneState(out var sceneCount, out var activeSceneHash, out var activeSceneName))
                {
                    _openedSceneCount = sceneCount;
                    _openedSceneHash = activeSceneHash;
                    _openedSceneName = activeSceneName;
                    _hasSceneSnapshot = true;
                }
            }
            catch
            {
                _hasSceneSnapshot = false;
            }
        }

        private bool HasSceneChangedSinceOpen()
        {
            if (!_hasSceneSnapshot)
                return false;

            try
            {
                if (!UnityFeatureHelper.TryGetSceneState(out var sceneCount, out var activeSceneHash, out var activeSceneName))
                    return false;

                return sceneCount != _openedSceneCount
                       || activeSceneHash != _openedSceneHash
                       || !string.Equals(activeSceneName, _openedSceneName, StringComparison.Ordinal);
            }
            catch
            {
                return false;
            }
        }
    }
}
