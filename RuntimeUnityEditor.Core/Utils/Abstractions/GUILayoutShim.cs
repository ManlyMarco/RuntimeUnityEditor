using UnityEngine;
#if IL2CPP
using WindowCallback = System.Action<int>;
#else
using WindowCallback = UnityEngine.GUI.WindowFunction;
#endif

namespace RuntimeUnityEditor.Core
{
    /// <summary>
    /// Provides a shim for GUILayout methods that are often missing in IL2CPP.
    /// </summary>
    public static class GUILayoutShim
    {
        internal static void FlexibleSpace()
        {
#if IL2CPP
            var group = GUILayoutUtility.current.topLevel;
            var stretch = group.isVertical ? GUILayoutOption.Type.stretchHeight : GUILayoutOption.Type.stretchWidth;
            GUILayoutUtility.GetRect(0f, 0f, GUILayoutUtility.spaceStyle, new GUILayoutOption(stretch, 10000));
            if (Event.current.type == EventType.Layout)
                group.entries[group.entries.Count - 1].consideredForMargin = false;
#else
            GUILayout.FlexibleSpace();
#endif
        }

        internal static Rect Window(int id, Rect rect, WindowCallback draw, string title, params GUILayoutOption[] options)
        {
            return Window(id, rect, draw, title, GUI.skin.window, options);
        }

        internal static Rect Window(int id, Rect rect, WindowCallback draw, string title, GUIStyle style, params GUILayoutOption[] options)
        {
#if IL2CPP
            // Interop can restore GUILayout.Window without restoring its nested
            // LayoutedWindow constructor. Keep the layout state in the callback
            // itself, since Unity can invoke it after GUI.Window has returned.
            WindowCallback drawWindow = windowId =>
            {
                var group = GUILayoutUtility.current.topLevel;
                if (Event.current.type == EventType.Layout)
                {
                    group.resetCoords = true;
                    group.rect = rect;
                    if (options != null && options.Length != 0)
                        group.ApplyOptions(options);
                    group.isWindow = true;
                    group.windowID = windowId;
                    group.style = style;
                }
                else
                {
                    group.ResetCursor();
                }

                draw(windowId);
            };
            return GUI.Window(id, rect, drawWindow, GUIContent.Temp(title), style);
#else
            return GUILayout.Window(id, rect, draw, title, style, options);
#endif
        }

        /// <inheritdoc cref="GUILayout.MaxWidth"/>
        public static GUILayoutOption MaxWidth(float width)
        {
#if IL2CPP
            var entity = new UnityEngine.GUILayoutOption(GUILayoutOption.Type.maxWidth, width);
            return entity;
#else
            return GUILayout.MaxWidth(width);
#endif
        }

        /// <inheritdoc cref="GUILayout.ExpandWidth"/>
        public static GUILayoutOption ExpandWidth(bool expand)
        {
#if IL2CPP
            var entity = new UnityEngine.GUILayoutOption(GUILayoutOption.Type.stretchWidth, !expand ? 0 : 1);
            return entity;
#else
            return GUILayout.ExpandWidth(expand);
#endif
        }

        /// <inheritdoc cref="GUILayout.ExpandHeight"/>
        public static GUILayoutOption ExpandHeight(bool expand)
        {
#if IL2CPP
            var entity = new UnityEngine.GUILayoutOption(GUILayoutOption.Type.stretchHeight, !expand ? 0 : 1);
            return entity;
#else
            return GUILayout.ExpandHeight(expand);
#endif
        }


        /// <inheritdoc cref="GUILayout.MinWidth"/>
        public static GUILayoutOption MinWidth(float width)
        {
#if IL2CPP
            var entity = new UnityEngine.GUILayoutOption(GUILayoutOption.Type.minWidth, width);
            return entity;
#else
            return GUILayout.MinWidth(width);
#endif
        }
    }
}
