using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// One material entry in a BuildingPiece cost list.
    /// Add a BuildingCost[] to BuildingPiece.buildingCosts in the inspector.
    /// </summary>
    [System.Serializable]
    public class BuildingCost
    {
        [Tooltip("The required material (ItemData ScriptableObject).")]
        public ItemData material;
        [Min(1), Tooltip("How many units are consumed on placement.")]
        public int amount = 1;
    }
}
