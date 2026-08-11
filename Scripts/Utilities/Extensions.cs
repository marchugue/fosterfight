using Godot;

namespace FosterFight.Utilities
{
    /// <summary>
    /// Small, generic extension methods shared across the project.
    /// Keep this file free of gameplay-specific logic.
    /// </summary>
    public static class Extensions
    {
        /// <summary>Clamps a value between 0 and a max, common for health/energy bars.</summary>
        public static float ClampPositive(this float value, float max)
        {
            return Mathf.Clamp(value, 0f, max);
        }

        /// <summary>Returns true if the value is within an inclusive range.</summary>
        public static bool IsBetween(this float value, float min, float max)
        {
            return value >= min && value <= max;
        }

        /// <summary>Maps -1/0/1 style horizontal input to a facing direction, keeping the previous facing on 0.</summary>
        public static int ToFacingDirection(this float horizontal, int currentFacing)
        {
            if (horizontal > 0.1f) return 1;
            if (horizontal < -0.1f) return -1;
            return currentFacing;
        }

        /// <summary>Converts seconds into a "SS" or "MM:SS" style label for round timers.</summary>
        public static string ToTimerLabel(this float seconds)
        {
            int whole = Mathf.CeilToInt(Mathf.Max(seconds, 0f));
            return whole.ToString();
        }

        /// <summary>Safely gets a node and logs a clear error instead of throwing a null-ref later.</summary>
        public static T? GetNodeOrWarn<T>(this Node parent, string path) where T : class
        {
            var node = parent.GetNodeOrNull<T>(path);
            if (node is null)
            {
                GD.PushWarning($"[{parent.Name}] Expected node at '{path}' of type {typeof(T).Name} but found none.");
            }
            return node;
        }
    }
}
