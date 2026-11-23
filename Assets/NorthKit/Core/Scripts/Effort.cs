namespace BuilderSystem
{
    /// <summary>
    /// An "effort" (stamina) sink. Implemented in Survival, registered with <see cref="Effort"/>.
    /// Exists so Builder can spend stamina on actions WITHOUT referencing Survival.
    /// </summary>
    public interface IEffortSink
    {
        /// <summary>Is there enough effort for an action costing [cost]?</summary>
        bool CanAfford(float cost);

        /// <summary>Deduct [cost] effort.</summary>
        void Spend(float cost);
    }

    /// <summary>
    /// A Core seam for spending effort (stamina) on actions — building, etc. An inversion, like
    /// <see cref="SprintGate"/> and <see cref="InventoryProvider"/>: Survival registers an
    /// <see cref="IEffortSink"/> that spends stamina; without it the action is free
    /// (CanAfford = true, Spend = no-op). Builder only calls this class and knows nothing
    /// about Survival — Peer-DAG stays intact.
    /// </summary>
    public static class Effort
    {
        /// <summary>The active effort sink (Survival), or null.</summary>
        public static IEffortSink Sink { get; private set; }

        /// <summary>Register a sink (Survival does this itself on the rig).</summary>
        public static void Register(IEffortSink sink) => Sink = sink;

        /// <summary>Unregister (no-op if it isn't the current sink).</summary>
        public static void Unregister(IEffortSink sink) { if (Sink == sink) Sink = null; }

        /// <summary>true if the cost is ≤ 0, there's no sink, or the sink allows the action.</summary>
        public static bool CanAfford(float cost) => cost <= 0f || Sink == null || Sink.CanAfford(cost);

        /// <summary>Deduct effort. No-op if there's no sink or the cost is ≤ 0.</summary>
        public static void Spend(float cost) { if (cost > 0f) Sink?.Spend(cost); }
    }
}