using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// A Core seam for "harvest router presence". An inversion point, like <see cref="SprintGate"/> /
    /// <see cref="Effort"/> / InventoryProvider: reports whether the scene already has a system
    /// routing hits into <see cref="Hittable"/> (Builder's HarvestSystem).
    ///
    /// WHY. Both Builder's HarvestSystem and the Survival meat-harvest bridge could otherwise catch
    /// the same click and deal damage TWICE in a scene where both packages are present. To prevent
    /// that without a direct reference between peers (Peer-DAG): the Builder router REGISTERS here,
    /// and the Survival bridge only routes a hit if NOBODY is registered. Both only see Core, never
    /// each other.
    ///
    /// A COUNTER, not a bool flag: two routers in the scene, or OnDisable ordering, shouldn't clear
    /// presence too early. Active as long as at least one is registered.
    /// </summary>
    public static class HarvestRouter
    {
        static int _count;

        /// <summary>Whether the scene has an active harvest router (Builder). The Survival bridge stays silent while true.</summary>
        public static bool Active => _count > 0;

        /// <summary>Register a router (Builder's HarvestSystem, in OnEnable).</summary>
        public static void Register() => _count++;

        /// <summary>Unregister (in OnDisable). Never drops below zero.</summary>
        public static void Unregister() { if (_count > 0) _count--; }

        // A safety net in case OnDisable is skipped without a domain reload (Reload Domain: off).
        // Doesn't change the paired Register/Unregister logic.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() => _count = 0;
    }
}
