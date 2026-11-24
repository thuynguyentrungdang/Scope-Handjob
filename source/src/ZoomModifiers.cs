using System;
using System.Collections.Generic;
using EFT.InputSystem;
using HarmonyLib;
using UnityEngine;

namespace ScopeHandjob
{
    /// <summary>
    /// Wheel zoom with a modifier held that the zoom binding does not use (Alt + wheel is Stance Overhaul's stance change,
    /// for example). The game still zooms then, because a held key that is not in a binding blocks nothing. Here that
    /// scroll is not a zoom at all: no hand, no zoom.
    /// </summary>
    internal static partial class HandDriver
    {
        private static readonly AccessTools.FieldRef<ScopeZoomHandler, KeyGroup> ZoomInKeys = ZoomKeys("_zoomInControl");
        private static readonly AccessTools.FieldRef<ScopeZoomHandler, KeyGroup> ZoomOutKeys = ZoomKeys("_zoomOutControl");

        private static readonly KeyCode[] Modifiers =
        {
            KeyCode.LeftAlt, KeyCode.RightAlt, KeyCode.LeftControl, KeyCode.RightControl, KeyCode.LeftShift, KeyCode.RightShift
        };

        private static AccessTools.FieldRef<ScopeZoomHandler, KeyGroup> ZoomKeys(string field)
        {
            try
            {
                return AccessTools.FieldRefAccess<ScopeZoomHandler, KeyGroup>(field);
            }
            catch (Exception)
            {
                return null; // field renamed: no modifier check, zoom works as before
            }
        }

        /// <summary>A modifier key is held that neither zoom-in nor zoom-out is bound with. Scroll frames only.</summary>
        private static bool StrayModifierHeld(ScopeZoomHandler handler)
        {
            if (ZoomInKeys == null || ZoomOutKeys == null) return false;
            for (int i = 0; i < Modifiers.Length; i++)
            {
                KeyCode key = Modifiers[i];
                if (!Input.GetKey(key)) continue;
                if (!BoundTo(ZoomInKeys(handler), key) && !BoundTo(ZoomOutKeys(handler), key)) return true;
            }
            return false;
        }

        private static bool BoundTo(KeyGroup group, KeyCode key)
        {
            List<InputSource> variants = group != null ? group.variants : null;
            if (variants == null) return false;
            for (int i = 0; i < variants.Count; i++)
            {
                List<KeyCode> keys = variants[i] != null ? variants[i].keyCode : null;
                if (keys != null && keys.Contains(key)) return true;
            }
            return false;
        }
    }
}
