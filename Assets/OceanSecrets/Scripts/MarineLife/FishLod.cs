using UnityEngine;
using UnityEngine.Rendering;

namespace OceanSecrets.MarineLife
{
    /// <summary>
    /// The three looks of one kind of fish: full mesh near the camera, half mesh further out, flat silhouette far away.
    /// Switched by distance in metres (not by screen size like a LODGroup), which also works for instanced schools.
    /// </summary>
    public class FishLook
    {
        public readonly Mesh[] meshes;
        public readonly Material near, flat;

        public FishLook(Mesh[] meshes, Material near, Material flat) { this.meshes = meshes; this.near = near; this.flat = flat; }

        public Material MaterialFor(int level) => level == CreatureMeshes.Billboard ? flat : near;

        /// <summary>Level for a distance; a metre of slack stops a fish on the border from flickering between two.</summary>
        public static int Level(int current, float distance, float half, float billboard)
        {
            const float slack = 0.5f;
            int level = distance > billboard + (current == CreatureMeshes.Billboard ? -slack : slack) ? CreatureMeshes.Billboard
                      : distance > half + (current >= CreatureMeshes.Half ? -slack : slack) ? CreatureMeshes.Half
                      : CreatureMeshes.Full;
            return level;
        }
    }

    /// <summary>Level of detail of one fish that has its own GameObject.</summary>
    public class FishLod
    {
        readonly FishLook look;
        readonly MeshFilter filter;
        readonly MeshRenderer renderer;
        public int Level { get; private set; }

        public FishLod(Transform body, FishLook look)
        {
            this.look = look;
            filter = body.GetComponent<MeshFilter>();
            renderer = body.GetComponent<MeshRenderer>();
        }

        public void Set(float distance, float half, float billboard)
        {
            int level = FishLook.Level(Level, distance, half, billboard);
            if (level == Level) return;
            Level = level;
            filter.sharedMesh = look.meshes[level];
            renderer.sharedMaterial = look.MaterialFor(level);
            renderer.shadowCastingMode = level == CreatureMeshes.Full ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }
    }
}
