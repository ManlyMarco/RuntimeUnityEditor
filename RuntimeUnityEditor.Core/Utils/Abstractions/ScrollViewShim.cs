using UnityEngine;

namespace RuntimeUnityEditor.Core
{
    internal static class ScrollViewShim
    {
        internal static Vector2 Begin(Vector2 position, params GUILayoutOption[] options)
        {
            return Begin(position, false, false, options);
        }

        internal static Vector2 Begin(Vector2 position, GUIStyle background)
        {
            return Begin(position, false, false, GUI.skin.horizontalScrollbar, GUI.skin.verticalScrollbar, background);
        }

        internal static Vector2 Begin(Vector2 position, bool horizontal, bool vertical, params GUILayoutOption[] options)
        {
            return Begin(position, horizontal, vertical, GUI.skin.horizontalScrollbar, GUI.skin.verticalScrollbar,
                GUI.skin.scrollView, options);
        }

        internal static Vector2 Begin(Vector2 position, bool horizontal, bool vertical, GUIStyle hBar, GUIStyle vBar,
            GUIStyle background, params GUILayoutOption[] options)
        {
#if IL2CPP
            var group = GUILayoutUtility.BeginLayoutGroup(background, null,
                Il2CppInterop.Runtime.Il2CppType.Of<GUIScrollGroup>()).Cast<GUIScrollGroup>();
            if (Event.current.type == EventType.Layout)
            {
                group.resetCoords = group.isVertical = true;
                group.stretchWidth = group.stretchHeight = 1;
                group.horizontalScrollbar = hBar;
                group.verticalScrollbar = vBar;
                group.needsHorizontalScrollbar = horizontal;
                group.needsVerticalScrollbar = vertical;
                group.ApplyOptions(options);
            }

            return BeginClip(group.rect, position, new Rect(0, 0, group.clientWidth, group.clientHeight),
                horizontal, vertical, hBar, vBar, background);
#else
            return GUILayout.BeginScrollView(position, horizontal, vertical, hBar, vBar, background, options);
#endif
        }

        internal static void End()
        {
#if IL2CPP
            GUILayoutUtility.EndLayoutGroup();
            EndClip();
#else
            GUILayout.EndScrollView();
#endif
        }

        internal static Vector2 BeginClip(Rect bounds, Vector2 position, Rect content)
        {
            return BeginClip(bounds, position, content, false, false, GUI.skin.horizontalScrollbar,
                GUI.skin.verticalScrollbar, GUI.skin.scrollView);
        }

        internal static void EndClip()
        {
#if IL2CPP
            if (_useClip)
            {
                GUIClip.Pop();
                return;
            }
#endif
            GUI.EndScrollView(true);
        }

#if IL2CPP
        private static bool _useClip;
#endif
        private static Vector2 BeginClip(Rect bounds, Vector2 position, Rect content, bool horizontal, bool vertical,
            GUIStyle hBar, GUIStyle vBar, GUIStyle background)
        {
#if IL2CPP
            // Some interop builds expose BeginScrollView but generate only a throwing stub.
            if (!_useClip)
            {
                try { return GUI.BeginScrollView(bounds, position, content, horizontal, vertical, hBar, vBar, background); }
                catch (System.NotSupportedException) { _useClip = true; }
            }

            var e = Event.current;
            var viewport = bounds;
            var h = hBar.fixedHeight + hBar.margin.top;
            var w = vBar.fixedWidth + vBar.margin.left;
            horizontal |= content.width > bounds.width;
            vertical |= content.height > bounds.height - (horizontal ? h : 0);
            if (vertical) viewport.width -= w;
            horizontal |= content.width > viewport.width;
            if (horizontal) viewport.height -= h;

            var xMax = Mathf.Max(0, content.width - viewport.width);
            var yMax = Mathf.Max(0, content.height - viewport.height);
            if (e.type == EventType.ScrollWheel && viewport.Contains(e.mousePosition))
            {
                position.x += 20 * (yMax == 0 ? e.delta.y : e.delta.x);
                position.y += 20 * e.delta.y;
                e.Use();
            }
            if (e.type != EventType.Layout && e.type != EventType.Used)
            {
                position.x = Mathf.Clamp(position.x, 0, xMax);
                position.y = Mathf.Clamp(position.y, 0, yMax);
            }

            if (e.type == EventType.Repaint)
                background.Draw(bounds, GUIContent.none, false, false, false, false);

            // Reserve the same IDs on every event, even if no scrollbars are visible.
            var xId = GUIUtility.GetControlID(FocusType.Passive);
            var yId = GUIUtility.GetControlID(FocusType.Passive);
            if (horizontal && hBar.fixedHeight > 0)
                position.x = Track(xId, new Rect(bounds.x, bounds.yMax - hBar.fixedHeight, viewport.width, hBar.fixedHeight),
                    position.x, xMax, false, hBar, GUI.skin.horizontalScrollbarThumb);
            if (vertical && vBar.fixedWidth > 0)
                position.y = Track(yId, new Rect(bounds.xMax - vBar.fixedWidth, bounds.y, vBar.fixedWidth, viewport.height),
                    position.y, yMax, true, vBar, GUI.skin.verticalScrollbarThumb);

            GUIClip.Push(viewport, new Vector2(-Mathf.Round(position.x + content.x), -Mathf.Round(position.y + content.y)),
                Vector2.zero, false);
            return position;
#else
            return GUI.BeginScrollView(bounds, position, content, horizontal, vertical);
#endif
        }

        internal static float HorizontalSlider(float value, float min, float max, params GUILayoutOption[] options)
        {
#if IL2CPP
            var style = GUI.skin.horizontalSlider;
            var thumb = GUI.skin.horizontalSliderThumb;
            var rect = GUILayoutUtility.GetRect(GUIContent.Temp("mmmm"), style, options);
            if (!_useSliderFallback)
            {
                try { return GUI.HorizontalSlider(rect, value, min, max, style, thumb); }
                catch (System.NotSupportedException) { _useSliderFallback = true; }
            }

            var id = GUIUtility.GetControlID(FocusType.Passive);
            var result = Track(id, rect, value - min, max - min, false, style, thumb, Mathf.Max(1, thumb.fixedWidth));
            // Only constrain the thumb while drawing. A transform can legitimately
            // be outside the slider range and must not change without user input.
            if (result == value - min) return value;
            GUI.changed = true;
            return min + result;
#else
            return GUILayout.HorizontalSlider(value, min, max, options);
#endif
        }

#if IL2CPP
        private static bool _useSliderFallback;
        private static float _grabOffset;

        private static float Track(int id, Rect rect, float value, float max, bool vertical, GUIStyle track, GUIStyle thumb,
            float thumbSize = 0)
        {
            var e = Event.current;
            var length = vertical ? rect.height : rect.width;
            if (length <= 0) return value;
            var size = Mathf.Min(length, thumbSize > 0 ? thumbSize : Mathf.Max(12, length * length / (length + max)));
            var travel = length - size;
            var offset = max > 0 ? travel * Mathf.Clamp01(value / max) : 0;
            var handle = vertical ? new Rect(rect.x, rect.y + offset, rect.width, size)
                                  : new Rect(rect.x + offset, rect.y, size, rect.height);
            var mouse = vertical ? e.mousePosition.y - rect.y : e.mousePosition.x - rect.x;
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                    if (!GUI.enabled || e.button != 0 || !rect.Contains(e.mousePosition)) break;
                    GUIUtility.hotControl = id;
                    _grabOffset = handle.Contains(e.mousePosition) ? mouse - offset : size / 2;
                    goto case EventType.MouseDrag;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl != id) break;
                    if (travel > 0) value = max * Mathf.Clamp01((mouse - _grabOffset) / travel);
                    e.Use();
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl != id) break;
                    GUIUtility.hotControl = 0;
                    e.Use();
                    break;
                case EventType.Repaint:
                    track.Draw(rect, GUIContent.none, false, false, false, false);
                    thumb.Draw(handle, GUIContent.none, handle.Contains(e.mousePosition), GUIUtility.hotControl == id, false, false);
                    break;
            }
            return value;
        }
#endif
    }
}
