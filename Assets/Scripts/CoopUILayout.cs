using System;
using UnityEngine;

namespace PriorityVolumes
{
    [Serializable]
    public sealed class CoopUILayoutSettings
    {
        [Tooltip("Design coordinates use a 1920 x 1080 canvas.")]
        public Vector2 inventorySize = new Vector2(1880, 160);
        [Tooltip("Offset from bottom center; Y is the distance above the bottom edge.")]
        public Vector2 inventoryOffset = new Vector2(0, 66);
        [Range(4, 32)] public float padding = 12;
        [Range(0, 1)] public float backgroundAlpha = .4f;
    }

    public enum CoopPopover
    {
        None,
        Blocks,
        Position,
        Priority
    }

    // Drawing, hit testing and marker occlusion consume exactly the same rectangles.
    public sealed class CoopUILayout
    {
        public Rect toolbar = new Rect(16, 16, 1450, 58), status = new Rect(16, 82, 1450, 44);
        public Rect photo = new Rect(1490, 16, 414, 272), footer = new Rect(16, 1026, 1888, 40);
        public Rect explorer = new Rect(16, 140, 390, 290), login = new Rect(490, 300, 900, 430);
        public Rect inventory, popover;
        public bool host, started, hasPopover;

        public CoopUILayout(CoopUILayoutSettings settings, bool isHost, bool isStarted, CoopPopover open)
        {
            settings = settings ?? new CoopUILayoutSettings();
            host = isHost;
            started = isStarted;
            hasPopover = open != CoopPopover.None;
            float w = Mathf.Clamp(settings.inventorySize.x, 480, 1888), h = Mathf.Clamp(settings.inventorySize.y, Mathf.Clamp(settings.padding, 4, 32) + 140, 360);
            inventory = new Rect(Mathf.Clamp((1920 - w) * .5f + settings.inventoryOffset.x, 16, 1904 - w),
                Mathf.Clamp(1080 - settings.inventoryOffset.y - h, 560, 1010 - h), w, h);
            popover = new Rect(16, 136, 430, Mathf.Min(480, inventory.y - 148));
        }

        public static Vector2 FromScreen(Vector2 bottomLeftPixels, float width, float height) => new Vector2(bottomLeftPixels.x * 1920 / Mathf.Max(1, width), (height - bottomLeftPixels.y) * 1080 / Mathf.Max(1, height));

        public bool Blocks(Vector2 p)
        {
            if (!started)
                return true;
            return toolbar.Contains(p) || status.Contains(p) || photo.Contains(p) || footer.Contains(p) ||
                (host ? (inventory.Contains(p) || (hasPopover && popover.Contains(p))) : explorer.Contains(p));
        }

        public bool Occludes(Rect r) => toolbar.Overlaps(r) || status.Overlaps(r) || photo.Overlaps(r) || footer.Overlaps(r) ||
            (host ? (inventory.Overlaps(r) || (hasPopover && popover.Overlaps(r))) : explorer.Overlaps(r));
    }

    // A press beginning on UI remains captured through its release frame.
    public sealed class CoopPointerCapture
    {
        readonly bool[] captured = new bool[3];
        bool previousOverUI;

        public void BeginFrame(bool overUI)
        {
            previousOverUI = overUI;
        }

        public void CaptureUIEvent(int button)
        {
            if (button >= 0 && button < captured.Length)
                captured[button] = true;
        }

        public void Observe(int button, bool down, bool held, bool up, bool overUI)
        {
            if (!held && !up)
                captured[button] = false;
            if (down)
                captured[button] |= overUI || previousOverUI;
        }

        public bool Blocked(int button) => captured[button];

        public void Clear()
        {
            Array.Clear(captured, 0, captured.Length);
            previousOverUI = false;
        }
    }
}
