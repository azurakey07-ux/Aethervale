using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Aethervale.Core
{
    /// <summary>
    /// Helper terpusat untuk memeriksa apakah posisi pointer layar (mouse/touch)
    /// mengenai elemen UI (UGUI Canvas via EventSystem maupun rect overlay debug IMGUI).
    /// </summary>
    public static class UIInputGuard
    {
        private static readonly List<RaycastResult> UiRaycastResults = new List<RaycastResult>(8);
        private static readonly Dictionary<int, Rect> RegisteredGuiRects = new Dictionary<int, Rect>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            UiRaycastResults.Clear();
            RegisteredGuiRects.Clear();
        }

        /// <summary>
        /// Mendaftarkan area Rect berbasis koordinat IMGUI (origin kiri-atas) agar klik tidak tembus ke dunia 3D.
        /// </summary>
        public static void RegisterBlockingGuiRect(int key, Rect guiRect)
        {
            RegisteredGuiRects[key] = guiRect;
        }

        public static void UnregisterBlockingGuiRect(int key)
        {
            RegisteredGuiRects.Remove(key);
        }

        public static bool IsPointerOverUI(Vector2 screenPosition)
        {
            // 1. Cek overlay IMGUI (konversi koordinat layar kiri-bawah -> IMGUI kiri-atas).
            if (RegisteredGuiRects.Count > 0)
            {
                Vector2 guiPoint = new Vector2(screenPosition.x, Screen.height - screenPosition.y);
                foreach (KeyValuePair<int, Rect> pair in RegisteredGuiRects)
                {
                    if (pair.Value.Contains(guiPoint))
                    {
                        return true;
                    }
                }
            }

            // 2. Cek UGUI Canvas (kompatibel penuh dengan InputSystemUIInputModule).
            if (EventSystem.current == null)
            {
                return false;
            }

            PointerEventData eventData = new PointerEventData(EventSystem.current)
            {
                position = screenPosition
            };

            UiRaycastResults.Clear();
            EventSystem.current.RaycastAll(eventData, UiRaycastResults);
            return UiRaycastResults.Count > 0;
        }
    }
}
