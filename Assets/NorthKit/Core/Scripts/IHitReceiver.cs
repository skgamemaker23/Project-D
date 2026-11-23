namespace BuilderSystem
{
    /// <summary>
    /// The contract a companion component implements to TAKE OVER what happens to a
    /// <see cref="Hittable"/> as it is damaged and destroyed.
    ///
    /// This exists to invert the one dependency that used to point the wrong way. Hittable is
    /// the project's single damage model — HP, tool vulnerabilities, drops, death — and it must
    /// live in Core so Survival can hang it on a carcass or a fishing spot without ever touching
    /// the paid Builder. But Hittable also needed to defer to BuildingPiece (refund, support
    /// graph, cascade) when the thing being destroyed happens to be a building. A direct
    /// reference would be a Core → Builder edge; a second, parallel damage system in Survival
    /// would be even worse (one axe, two behaviours). So Hittable talks to whatever answers this
    /// interface, and knows nothing about buildings.
    ///
    /// Derived from the ACTUAL calls Hittable made, nothing more:
    ///   • SetDamageVisual  — drive the aged mesh / shader as HP drops.
    ///   • HandleDestroyed  — own the destruction outcome entirely.
    ///
    /// If a receiver is present it OWNS destruction: Hittable will not spawn its own
    /// <c>drops</c> and will not destroy the GameObject — the receiver does both (BuildingPiece
    /// refunds the build cost instead of dropping resources). With no receiver (a tree, a rock,
    /// a boar), Hittable spawns its drops and destroys itself as before.
    /// </summary>
    public interface IHitReceiver
    {
        /// <summary>
        /// Visual-only wear, 0..1 (0 = pristine, 1 = about to break). Called as HP drops.
        /// Must not change anything the refund depends on.
        /// </summary>
        void SetDamageVisual(float wear01);

        /// <summary>
        /// HP-based aging: how beaten the object currently is, from current/max HP. Called
        /// after HP changes from tool damage. Unlike SetDamageVisual, the receiver combines
        /// this with its other aging sources (e.g. time) via max, so it DOES feed the same
        /// aging value SetDamageVisual is explicitly kept out of.
        /// </summary>
        void SetDamageAging(float currentHp, float maxHp);

        /// <summary>
        /// The object died. The receiver owns the outcome from here: refund, unregister from
        /// any structural graph, cascade to dependents, and destroy the GameObject.
        /// </summary>
        void HandleDestroyed(Hittable.DestroyReason reason);
    }
}
