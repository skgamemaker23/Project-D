using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// Bulk editor for <see cref="ResourceType"/> assets — the full set: name, icon, colour,
    /// effects, sounds, hit shake and aging. Open via: Tools ▶ BuilderSystem ▶ Tables ▶ Resource Types.
    /// </summary>
    public class ResourceTypeTableWindow : AssetTableWindow<ResourceType>
    {
        [MenuItem("Tools/NorthKit/Tables/Resource Types")]
        static void Open() => GetWindow<ResourceTypeTableWindow>("Resource Types");

        protected override bool CanCreateAssets => true;
        protected override string NewAssetName => "NewResourceType";

        // No Validate() override here on purpose: ResourceType is matched everywhere by direct
        // object reference (Hittable.resourceType, ItemData.canHarvest, BuildingPiece aging) —
        // there is no string id and no save-file lookup by name, so an empty icon has nowhere
        // near the impact it has on Items. Adding the warning would just be noise.

        protected override List<Column> BuildColumns() => new List<Column>
        {
            new Column("Name", 120f, a => TextCell(a, 120f, x => x.displayName, (x, v) => x.displayName = v)),
            new Column("Icon", 42f, a => ObjectCell<Sprite>(a, 42f, x => x.icon, (x, v) => x.icon = v)),
            new Column("Color", 58f, a => ColorCell(a, 58f, x => x.color, (x, v) => x.color = v)),
            new Column("Destroy FX", 120f, a => ObjectCell<GameObject>(a, 120f, x => x.destroyEffect, (x, v) => x.destroyEffect = v)),
            new Column("Place FX", 120f, a => ObjectCell<GameObject>(a, 120f, x => x.placeEffect, (x, v) => x.placeEffect = v)),
            new Column("FX Life", 55f, a => FloatCell(a, 55f, x => x.effectLifetime, (x, v) => x.effectLifetime = v)),
            new Column("Hit Snd", 120f, a => ObjectCell<AudioClip>(a, 120f, x => x.hitSound, (x, v) => x.hitSound = v)),
            new Column("Destroy Snd", 120f, a => ObjectCell<AudioClip>(a, 120f, x => x.destroySound, (x, v) => x.destroySound = v)),
            new Column("Vol", 45f, a => FloatCell(a, 45f, x => x.soundVolume, (x, v) => x.soundVolume = v)),
            new Column("Pitch±", 48f, a => FloatCell(a, 48f, x => x.pitchVariation, (x, v) => x.pitchVariation = v)),
            new Column("Shake Dur", 62f, a => FloatCell(a, 62f, x => x.shakeDuration, (x, v) => x.shakeDuration = v)),
            new Column("Shake Str", 62f, a => FloatCell(a, 62f, x => x.shakeStrength, (x, v) => x.shakeStrength = v)),
            new Column("X", 22f, a => BoolCell(a, 22f, x => x.shakeX, (x, v) => x.shakeX = v)),
            new Column("Y", 22f, a => BoolCell(a, 22f, x => x.shakeY, (x, v) => x.shakeY = v)),
            new Column("Z", 22f, a => BoolCell(a, 22f, x => x.shakeZ, (x, v) => x.shakeZ = v)),
            new Column("Aging(s)", 72f, a => FloatCell(a, 72f, x => x.agingLifetimeGameSeconds, (x, v) => x.agingLifetimeGameSeconds = v)),
            new Column("Max Aging", 66f, a => FloatCell(a, 66f, x => x.maxAging, (x, v) => x.maxAging = v)),
        };
    }
}
